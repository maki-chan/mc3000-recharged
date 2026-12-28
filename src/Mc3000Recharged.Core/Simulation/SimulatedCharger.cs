using System.Text;
using Mc3000Recharged.Core.Enums;
using Mc3000Recharged.Core.Exceptions;
using Mc3000Recharged.Core.Extensions;
using Mc3000Recharged.Core.Protocol;
using Mc3000Recharged.Core.Protocol.Layouts;
using Mc3000Recharged.Core.Transport;

namespace Mc3000Recharged.Core.Simulation;

/// <summary>
/// A charger without hardware. It answers with the same bytes as the documented protocol, so the client cannot
/// tell the difference.
/// </summary>
public sealed class SimulatedCharger : ChargerTransport
{
    #region Constants

    private const int DefaultCapacityMah = 2000;
    private const int DefaultChargeCurrentMa = 1000;
    private const int DefaultDischargeCurrentMa = 500;
    private const int DefaultChargeEndCurrentMa = 100;
    private const int DefaultDischargeEndCurrentMa = 250;
    private const int DefaultRestMinutes = 10;
    private const int DefaultCutTimeMinutes = 360;

    private const int TenthsPerUnit = 10;

    /// <summary>According to an analysis of firmware 1.27, the charger never reports less than this.</summary>
    private const double LowestTemperatureC = -10;

    /// <summary>How much current warms the charger up by one degree.</summary>
    private const double MilliamperesPerDegree = 200;

    /// <summary>Any byte that is covered by the checksum.</summary>
    private const int CorruptedByte = 20;

    #endregion

    #region Fields

    private readonly Lock _sync = new();
    private readonly SimulatedChargerOptions _options;
    private readonly SimulatedSlot[] _slots;
    private readonly Queue<byte[]> _injected = new();
    private long _lastTimestamp;
    private int _responsesToDrop;
    private bool _corruptNext;

    #endregion

    #region Properties

    /// <summary>
    /// The unit that the charger is set to. Setting it converts the settings, so that a test can begin with any unit. Use
    /// <see cref="ChooseUnitInMenu"/> to behave like the real charger.
    /// </summary>
    internal TemperatureUnit TemperatureUnit { get; set; }

    /// <summary>The temperature around the charger. The slots get warmer than that when they are running.</summary>
    internal double AmbientTemperatureC
    {
        get;
        set
        {
            field = value;
            Array.ForEach(_slots, slot => slot.AmbientTemperatureC = value);
        }
    } = SimulatedSlot.DefaultAmbientTemperatureC;

    /// <summary>Number of write requests received so far.</summary>
    internal int WriteCount { get; private set; }

    /// <summary>If set, write requests are acknowledged but not stored.</summary>
    internal bool IgnoresWrites { get; set; }

    /// <summary>If set, requests to start and stop have no effect.</summary>
    internal bool IgnoresStartAndStop { get; set; }

    /// <summary>How many of the next requests to start and stop are not accepted in time. They have no effect.</summary>
    internal int StartsAndStopsToRefuse { get; set; }

    /// <summary>How many requests go unanswered after each start and stop. The real charger hardly answers after a start.</summary>
    internal int UnansweredAfterStartAndStop { get; set; }

    /// <summary>True after a request to stop although no slot was running. The real charger opens its setup menu then.</summary>
    internal bool IsSetupMenuOpen { get; private set; }

    #endregion

    #region Constructors

    internal SimulatedCharger(SimulatedChargerOptions? options = null)
        : base((options ??= new SimulatedChargerOptions()).Access)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(options.Speed);
        _options = options;
        _slots = [.. Enumerable.Range(0, Frame.SlotCount).Select(slot => new SimulatedSlot(slot, CreateSettings(BatteryType.LiIon)))];
        _lastTimestamp = options.TimeProvider.GetTimestamp();
    }

    #endregion

    #region Public Methods

    /// <summary>Creates a charger with a different battery and program running in every slot.</summary>
    public static SimulatedCharger CreateDemo(SimulatedChargerOptions? options = null)
    {
        var slots = new (SimulatedBattery Battery, SlotSettings Settings)[]
        {
            (
                new SimulatedBattery(BatteryType.LiIon, capacityMah: 3000, charge: 0.25, resistanceMilliohm: 45),
                CreateSettings(BatteryType.LiIon)
            ),
            (
                new SimulatedBattery(BatteryType.LiIon, capacityMah: 2600, charge: 0.95, resistanceMilliohm: 70),
                CreateSettings(BatteryType.LiIon) with { Mode = ChargeMode.Discharge }
            ),
            (
                new SimulatedBattery(BatteryType.Eneloop, capacityMah: 1900, charge: 0.3, resistanceMilliohm: 30),
                CreateSettings(BatteryType.Eneloop) with
                {
                    Mode = ChargeMode.Cycle,
                    CycleMode = CycleMode.ChargeDischargeCharge,
                    Cycles = 2,
                }
            ),
            (
                new SimulatedBattery(BatteryType.LiFe, capacityMah: 1500, charge: 0.9, resistanceMilliohm: 40),
                CreateSettings(BatteryType.LiFe) with
                {
                    Mode = ChargeMode.StorageOrBreakIn,
                    ChargeCutoffMv = BatteryLimits.For(BatteryType.LiFe).ChargeCutoffFor(ChargeMode.StorageOrBreakIn).Default,
                }
            ),
        };
        var charger = new SimulatedCharger(options);

        for (var slot = 0; slot < slots.Length; slot++)
        {
            charger.Insert(slot, slots[slot].Battery, slots[slot].Settings);
        }

        charger.StartAll();

        return charger;
    }

    #endregion

    #region Internal Methods

    /// <summary>Valid settings for a battery type, with default voltages and moderate currents.</summary>
    internal static SlotSettings CreateSettings(BatteryType type)
    {
        var limits = BatteryLimits.For(type);

        return new SlotSettings
        {
            BatteryType = type,
            Mode = ChargeMode.Charge,
            CapacityMah = DefaultCapacityMah,
            ChargeCurrentMa = DefaultChargeCurrentMa,
            DischargeCurrentMa = DefaultDischargeCurrentMa,
            DischargeCutoffMv = limits.DischargeCutoff.Default,
            ChargeCutoffMv = limits.ChargeCutoff.Default,
            ChargeEndCurrentMa = DefaultChargeEndCurrentMa,
            DischargeEndCurrentMa = DefaultDischargeEndCurrentMa,
            Cycles = 1,
            ChargeRestMinutes = DefaultRestMinutes,
            DischargeRestMinutes = DefaultRestMinutes,
            CycleMode = CycleMode.ChargeDischarge,
            DeltaPeakMv = BatteryLimits.MinimumDeltaPeakMv,
            CutTemperature = BatteryLimits.CutTemperatureFor(TemperatureUnit.Celsius).Default,
            CutTimeMinutes = DefaultCutTimeMinutes,
            RestartVoltageMv = limits.Restart.Default,
        };
    }

    /// <summary>Puts a battery into a slot, or removes it if <paramref name="battery"/> is null.</summary>
    internal void Insert(int slot, SimulatedBattery? battery, SlotSettings? settings = null)
    {
        Frame.EnsureSlot(slot);

        lock (_sync)
        {
            CatchUp();
            _slots[slot].Stop();
            _slots[slot].Battery = battery;
            _slots[slot].Settings = settings ?? _slots[slot].Settings;
        }
    }

    /// <summary>
    /// Changes the unit like a person at the real charger. The stored numbers stay the same at first, and only
    /// <see cref="LeaveMenu"/> resets the settings.
    /// </summary>
    internal void ChooseUnitInMenu(TemperatureUnit unit)
    {
        lock (_sync)
        {
            TemperatureUnit = unit;
            Array.ForEach(_slots, slot => slot.Settings = slot.Settings with { TemperatureUnit = unit });
        }
    }

    /// <summary>Resets the settings of all slots, as the real charger does after its unit was changed.</summary>
    internal void LeaveMenu()
    {
        lock (_sync)
        {
            Array.ForEach(_slots, slot => slot.Settings = CreateSettings(BatteryType.LiIon));
        }
    }

    /// <summary>Lets simulated time pass at once, in addition to the time that passes by itself.</summary>
    internal void Advance(TimeSpan time)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(time, TimeSpan.Zero);

        lock (_sync)
        {
            CatchUp();
            Array.ForEach(_slots, slot => slot.Advance(time.TotalSeconds));
        }
    }

    /// <summary>Stops a slot with an error, which goes away after a while, with <see cref="ClearError"/>, or if a start is requested.</summary>
    internal void SetError(int slot, SlotStatus error)
    {
        Frame.EnsureSlot(slot);

        if (!error.IsError)
        {
            throw new ArgumentOutOfRangeException(nameof(error), error, "Not an error status.");
        }

        lock (_sync)
        {
            CatchUp();
            _slots[slot].Fail(error);
        }
    }

    internal void ClearError(int slot)
    {
        Frame.EnsureSlot(slot);

        lock (_sync)
        {
            _slots[slot].ClearError();
        }
    }

    /// <summary>Simulates pulling the USB cable.</summary>
    internal void Disconnect() => ReportDisconnected(new IOException("The simulated charger was unplugged."));

    /// <summary>Lets the next requests go unanswered.</summary>
    internal void DropNextResponses(int count)
    {
        lock (_sync)
        {
            _responsesToDrop = count;
        }
    }

    /// <summary>Flips a bit in the next response.</summary>
    internal void CorruptNextResponse()
    {
        lock (_sync)
        {
            _corruptNext = true;
        }
    }

    /// <summary>Sends an additional report directly before the next response, for example an outdated answer.</summary>
    internal void InjectBeforeNextResponse(byte[] report)
    {
        lock (_sync)
        {
            _injected.Enqueue(report);
        }
    }

    #endregion

    #region Protected Methods

    private protected override ValueTask SendCoreAsync(ReadOnlyMemory<byte> frame, CancellationToken cancellationToken)
    {
        lock (_sync)
        {
            CatchUp();

            if (StartsAndStopsToRefuse > 0 && (ChargerCommand)frame.Span[RequestLayout.Command] is ChargerCommand.StartAll or ChargerCommand.StopAll)
            {
                StartsAndStopsToRefuse--;

                throw new ChargerTimeoutException("The charger did not accept the request in time.");
            }

            var response = Handle(frame.Span);

            if (response is null)
            {
                return ValueTask.CompletedTask;
            }

            while (_injected.TryDequeue(out var report))
            {
                Deliver(report);
            }

            if (_responsesToDrop > 0)
            {
                _responsesToDrop--;

                return ValueTask.CompletedTask;
            }

            if (_corruptNext)
            {
                _corruptNext = false;
                response[CorruptedByte] ^= 1;
            }

            Deliver(response);
        }

        return ValueTask.CompletedTask;
    }

    #endregion

    #region Private Methods

    private void StartAll()
    {
        lock (_sync)
        {
            CatchUp();
            Array.ForEach(_slots, slot => slot.Start());
        }
    }

    private byte[] CreateLive(SimulatedSlot slot)
    {
        var chargerTemperature = AmbientTemperatureC + (slot.CurrentMa / MilliamperesPerDegree);

        var frame = new byte[Frame.Length];
        frame[ResponseLayout.Command] = (byte)ChargerCommand.ReadLive;
        frame[ResponseLayout.Slot] = (byte)slot.Index;
        frame[LiveLayout.BatteryType] = (byte)slot.Settings.BatteryType;
        frame[LiveLayout.Mode] = (byte)slot.Settings.Mode;
        frame[LiveLayout.Cycle] = (byte)slot.Cycle;
        frame[LiveLayout.Status] = (byte)slot.Status;
        Put(frame, LiveLayout.Elapsed, slot.ElapsedSeconds);
        Put(frame, LiveLayout.Voltage, slot.VoltageMv);
        Put(frame, LiveLayout.Current, slot.CurrentMa);
        Put(frame, LiveLayout.Capacity, Math.Floor(slot.CapacityMah));
        PutTemperature(frame, LiveLayout.BatteryTemperature, slot.TemperatureC);
        Put(frame, LiveLayout.InternalResistance, slot.Battery?.ResistanceMilliohm ?? 0);
        PutTemperature(frame, LiveLayout.ChargerTemperature, chargerTemperature);
        Put(frame, LiveLayout.Energy, slot.EnergyMwh);
        Put(frame, LiveLayout.Power, slot.CurrentMa * slot.VoltageMv / SimulationUnits.MilliPerUnit);
        frame[LiveLayout.Leds] = CreateLeds();
        frame[LiveLayout.CapacityTenths] = (byte)(slot.CapacityMah * TenthsPerUnit % TenthsPerUnit);
        frame[ResponseLayout.Checksum] = frame.AsSpan(..ResponseLayout.Checksum).SumModulo256();

        return frame;
    }

    /// <summary>Red while a program is running, and green otherwise. The LEDs do not alternate in standby, unlike the real ones.</summary>
    private byte CreateLeds()
    {
        var leds = _slots
            .Where(slot => slot.Battery is not null)
            .Sum(slot => 1 << (slot.Status.IsWorking ? slot.Index : slot.Index + LiveLayout.GreenLedShift));

        return (byte)leds;
    }

    private byte[] CreateSettingsResponse(SimulatedSlot slot)
    {
        var settings = ConvertToUnit(slot.Settings);
        var frame = new byte[Frame.Length];
        frame[ResponseLayout.Command] = (byte)ChargerCommand.ReadSettings;
        frame[ResponseLayout.Slot] = (byte)slot.Index;
        frame[SettingsLayout.IsBusy] = (byte)(slot.Status.IsWorking ? 1 : 0);
        frame[SettingsLayout.BatteryType] = (byte)settings.BatteryType;
        frame[SettingsLayout.Mode] = (byte)settings.Mode;
        Put(frame, SettingsLayout.Capacity, settings.CapacityMah);
        Put(frame, SettingsLayout.ChargeCurrent, settings.ChargeCurrentMa);
        Put(frame, SettingsLayout.DischargeCurrent, settings.DischargeCurrentMa);
        Put(frame, SettingsLayout.DischargeCutoff, settings.DischargeCutoffMv);
        Put(frame, SettingsLayout.ChargeCutoff, settings.ChargeCutoffMv);
        Put(frame, SettingsLayout.ChargeEndCurrent, settings.ChargeEndCurrentMa);
        Put(frame, SettingsLayout.DischargeEndCurrent, settings.DischargeEndCurrentMa);
        frame[SettingsLayout.Cycles] = (byte)settings.Cycles;
        frame[SettingsLayout.ChargeRest] = (byte)settings.ChargeRestMinutes;
        frame[SettingsLayout.CycleMode] = (byte)settings.CycleMode;
        frame[SettingsLayout.DeltaPeak] = (byte)settings.DeltaPeakMv;
        frame[SettingsLayout.TrickleCurrent] = (byte)(settings.TrickleCurrentMa / BatteryLimits.TrickleCurrentStepMa);
        Put(frame, SettingsLayout.RestartVoltage, settings.RestartVoltageMv);
        frame[SettingsLayout.CutTemperature] = (byte)settings.CutTemperature;
        Put(frame, SettingsLayout.CutTime, settings.CutTimeMinutes);
        frame[SettingsLayout.TemperatureUnit] = (byte)settings.TemperatureUnit;
        frame[SettingsLayout.TrickleTime] = (byte)settings.TrickleTime;
        frame[SettingsLayout.DischargeRest] = (byte)settings.DischargeRestMinutes;
        frame[ResponseLayout.Checksum] = frame.AsSpan(..ResponseLayout.Checksum).SumModulo256();

        return frame;
    }

    private static void Put(byte[] frame, int offset, double value)
    {
        frame.WriteUInt16(offset, (ushort)Math.Clamp(value, 0, ushort.MaxValue));
    }

    private void PutTemperature(byte[] frame, int offset, double celsius)
    {
        // The charger measures in tenths of a °C. Without rounding, -4.6 would become -4.5, because a double only comes close to it.
        var measured = (int)Math.Round(Math.Max(celsius, LowestTemperatureC) * TenthsPerUnit);
        var temperature = TemperatureUnit.FromCelsius(measured / (decimal)TenthsPerUnit);
        var amount = (int)(Math.Abs(temperature) * TenthsPerUnit);
        frame.WriteUInt16(offset, temperature < 0 ? amount | LiveLayout.TemperatureSign : amount);
    }

    private SlotSettings ConvertToUnit(SlotSettings settings)
    {
        if (settings.TemperatureUnit == TemperatureUnit)
        {
            return settings;
        }

        var celsius = settings.TemperatureUnit.ToCelsius(settings.CutTemperature);

        return settings with { CutTemperature = (int)TemperatureUnit.FromCelsius(celsius), TemperatureUnit = TemperatureUnit };
    }

    private byte[]? Handle(ReadOnlySpan<byte> request)
    {
        switch ((ChargerCommand)request[RequestLayout.Command])
        {
            case ChargerCommand.StartAll or ChargerCommand.StopAll when IgnoresStartAndStop:
                return null;
            case ChargerCommand.ReadLive when request[RequestLayout.Slot] < Frame.SlotCount:
                return CreateLive(_slots[request[RequestLayout.Slot]]);
            case ChargerCommand.ReadSettings when request[RequestLayout.Slot] < Frame.SlotCount:
                return CreateSettingsResponse(_slots[request[RequestLayout.Slot]]);
            case ChargerCommand.ReadSystem:
                return CreateSystem();
            case ChargerCommand.WriteSettings when request[RequestLayout.Slot] < Frame.SlotCount:
                return Write(_slots[request[RequestLayout.Slot]], request);
            case ChargerCommand.StartAll:
                StartOrClearErrors();
                _responsesToDrop += UnansweredAfterStartAndStop;

                return null;
            case ChargerCommand.StopAll:
                IsSetupMenuOpen |= !_slots.Any(slot => slot.Status.IsWorking);
                Array.ForEach(_slots, slot => slot.Stop());
                _responsesToDrop += UnansweredAfterStartAndStop;

                return null;
            default:
                return null;
        }
    }

    /// <summary>Like the real charger, which uses the first request only to clear the errors.</summary>
    private void StartOrClearErrors()
    {
        var hasError = _slots.Any(slot => slot.Status.IsError);
        Array.ForEach(_slots, slot =>
        {
            if (hasError)
            {
                slot.ClearError();
            }
            else
            {
                slot.Start();
            }
        });
    }

    private byte[]? Write(SimulatedSlot slot, ReadOnlySpan<byte> request)
    {
        WriteCount++;

        // How the real charger reacts is unknown. No answer is the least helpful case for the client.
        if (slot.Status.IsWorking)
        {
            return null;
        }

        if (!IgnoresWrites)
        {
            // Like the real charger, this takes the cut temperature in its own unit, no matter what the sender means.
            slot.Settings = PacketParser.ParseWriteRequest(request, TemperatureUnit).Settings;
        }

        var response = new byte[Frame.Length];
        response[ResponseLayout.Command] = Frame.WriteAcknowledge;

        return response;
    }

    private byte[] CreateSystem()
    {
        var deviceType = _options.DeviceType.PadRight(SystemLayout.DeviceTypeLength).AsSpan(..SystemLayout.DeviceTypeLength);

        var frame = new byte[Frame.Length];
        frame[ResponseLayout.Command] = (byte)ChargerCommand.ReadSystem;
        frame[SystemLayout.TemperatureUnit] = (byte)TemperatureUnit;
        frame[SystemLayout.Beep] = 1;
        Encoding.ASCII.GetBytes(deviceType, frame.AsSpan(SystemLayout.DeviceType));
        frame[SystemLayout.FirmwareMajor] = (byte)_options.Firmware.Major;
        frame[SystemLayout.FirmwareMinor] = (byte)_options.Firmware.Minor;
        frame[SystemLayout.Hardware] = 1;
        frame[SystemLayout.Checksum] = unchecked((byte)-frame.AsSpan(SystemLayout.DeviceType..SystemLayout.Checksum).SumModulo256());

        return frame;
    }

    private void CatchUp()
    {
        var now = _options.TimeProvider.GetTimestamp();
        var seconds = _options.TimeProvider.GetElapsedTime(_lastTimestamp, now).TotalSeconds * _options.Speed;
        _lastTimestamp = now;
        Array.ForEach(_slots, slot => slot.Advance(seconds));
    }

    #endregion
}
