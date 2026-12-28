using System.Text;
using Mc3000Recharged.Core.Enums;
using Mc3000Recharged.Core.Exceptions;
using Mc3000Recharged.Core.Extensions;
using Mc3000Recharged.Core.Protocol.Layouts;

namespace Mc3000Recharged.Core.Protocol;

/// <summary>Decodes the 64-byte frames. The HID report ID has already been removed by the transport.</summary>
internal static class PacketParser
{
    #region Constants

    private const decimal TenthsPerUnit = 10m;

    #endregion

    #region Internal Methods

    /// <param name="frame">The response.</param>
    /// <param name="unit">The unit that the charger is set to, because this response does not name it.</param>
    /// <exception cref="ProtocolException">The response is malformed.</exception>
    internal static LiveData ParseLive(ReadOnlySpan<byte> frame, TemperatureUnit unit)
    {
        EnsureResponse(frame, ChargerCommand.ReadLive);
        EnsureChecksum(frame, "live data");

        return new LiveData
        {
            Slot = ReadSlot(frame),
            BatteryType = (BatteryType)frame[LiveLayout.BatteryType],
            Mode = (ChargeMode)frame[LiveLayout.Mode],
            Cycle = frame[LiveLayout.Cycle],
            Status = (SlotStatus)frame[LiveLayout.Status],
            Elapsed = TimeSpan.FromSeconds(frame.ReadUInt16(LiveLayout.Elapsed)),
            VoltageMv = frame.ReadUInt16(LiveLayout.Voltage),
            CurrentMa = frame.ReadUInt16(LiveLayout.Current),
            CapacityMah = frame.ReadUInt16(LiveLayout.Capacity) + (frame[LiveLayout.CapacityTenths] / TenthsPerUnit),
            TemperatureUnit = unit,
            BatteryTemperatureC = ParseTemperature(frame.ReadUInt16(LiveLayout.BatteryTemperature), unit),
            InternalResistanceMilliohm = ParseResistance(frame.ReadUInt16(LiveLayout.InternalResistance)),
            ChargerTemperatureC = ParseTemperature(frame.ReadUInt16(LiveLayout.ChargerTemperature), unit),
            EnergyMwh = frame.ReadUInt16(LiveLayout.Energy),
            PowerMw = frame.ReadUInt16(LiveLayout.Power),
            IsLedOn = IsLedOn(frame[LiveLayout.Leds], frame[ResponseLayout.Slot]),
        };
    }

    /// <exception cref="ProtocolException">The response is malformed.</exception>
    internal static SlotSettingsReport ParseSettings(ReadOnlySpan<byte> frame)
    {
        EnsureResponse(frame, ChargerCommand.ReadSettings);
        EnsureChecksum(frame, "settings");

        var settings = new SlotSettings
        {
            BatteryType = (BatteryType)frame[SettingsLayout.BatteryType],
            Mode = (ChargeMode)frame[SettingsLayout.Mode],
            CapacityMah = frame.ReadUInt16(SettingsLayout.Capacity),
            ChargeCurrentMa = frame.ReadUInt16(SettingsLayout.ChargeCurrent),
            DischargeCurrentMa = frame.ReadUInt16(SettingsLayout.DischargeCurrent),
            DischargeCutoffMv = frame.ReadUInt16(SettingsLayout.DischargeCutoff),
            ChargeCutoffMv = frame.ReadUInt16(SettingsLayout.ChargeCutoff),
            ChargeEndCurrentMa = frame.ReadUInt16(SettingsLayout.ChargeEndCurrent),
            DischargeEndCurrentMa = frame.ReadUInt16(SettingsLayout.DischargeEndCurrent),
            Cycles = frame[SettingsLayout.Cycles],
            ChargeRestMinutes = frame[SettingsLayout.ChargeRest],
            CycleMode = (CycleMode)frame[SettingsLayout.CycleMode],
            DeltaPeakMv = frame[SettingsLayout.DeltaPeak],
            TrickleCurrentMa = frame[SettingsLayout.TrickleCurrent] * BatteryLimits.TrickleCurrentStepMa,
            RestartVoltageMv = frame.ReadUInt16(SettingsLayout.RestartVoltage),
            CutTemperature = frame[SettingsLayout.CutTemperature],
            TemperatureUnit = (TemperatureUnit)frame[SettingsLayout.TemperatureUnit],
            CutTimeMinutes = frame.ReadUInt16(SettingsLayout.CutTime),
            TrickleTime = (TrickleTime)frame[SettingsLayout.TrickleTime],
            DischargeRestMinutes = frame[SettingsLayout.DischargeRest],
        };

        return new SlotSettingsReport(ReadSlot(frame), frame[SettingsLayout.IsBusy] != 0, settings);
    }

    /// <exception cref="ProtocolException">The response is malformed.</exception>
    internal static SystemInfo ParseSystem(ReadOnlySpan<byte> frame)
    {
        EnsureResponse(frame, ChargerCommand.ReadSystem);

        // The checksum is the two's complement of the sum, so both together must be zero.
        if (frame[SystemLayout.DeviceType..(SystemLayout.Checksum + 1)].SumModulo256() != 0)
        {
            throw new ProtocolException("The system response has a wrong checksum.");
        }

        return new SystemInfo
        {
            SlotPrograms = frame.Slice(SystemLayout.SlotPrograms, Frame.SlotCount).ToArray(),
            UserInterfaceMode = frame[SystemLayout.UserInterfaceMode],
            TemperatureUnit = (TemperatureUnit)frame[SystemLayout.TemperatureUnit],
            Beep = frame[SystemLayout.Beep],
            HidesLiFe = frame[SystemLayout.HidesLiFe] != 0,
            HidesLiHv = frame[SystemLayout.HidesLiHv] != 0,
            HidesEneloop = frame[SystemLayout.HidesEneloop] != 0,
            HidesNiZn = frame[SystemLayout.HidesNiZn] != 0,
            Display = frame[SystemLayout.Display],
            MinimumInput = frame[SystemLayout.MinimumInput],
            DeviceType = Encoding.ASCII.GetString(frame.Slice(SystemLayout.DeviceType, SystemLayout.DeviceTypeLength)),
            Firmware = new Version(frame[SystemLayout.FirmwareMajor], frame[SystemLayout.FirmwareMinor]),
            Hardware = frame[SystemLayout.Hardware],
        };
    }

    /// <summary>
    /// Decodes a write request whose length and checksum have already been checked. The raw bytes are checked
    /// before they become enum values.
    /// </summary>
    /// <param name="frame">The request.</param>
    /// <param name="unit">The unit that the charger is set to, because it takes the cut temperature in this unit.</param>
    /// <exception cref="SettingsRejectedException">The slot does not exist or a code is unknown.</exception>
    internal static (int Slot, SlotSettings Settings) ParseWriteRequest(ReadOnlySpan<byte> frame, TemperatureUnit unit)
    {
        if (frame[RequestLayout.Slot] >= Frame.SlotCount)
        {
            throw new SettingsRejectedException([$"Slot index {frame[RequestLayout.Slot]} does not exist."]);
        }

        var errors = SettingsValidator.ValidateCodes(
            batteryType: frame[WriteLayout.BatteryType],
            mode: frame[WriteLayout.Mode],
            cycleMode: frame[WriteLayout.CycleMode],
            trickleTime: frame[WriteLayout.TrickleTime],
            temperatureUnit: (byte)unit);

        if (errors.Count > 0)
        {
            throw new SettingsRejectedException(errors);
        }

        var settings = new SlotSettings
        {
            BatteryType = (BatteryType)frame[WriteLayout.BatteryType],
            CapacityMah = frame.ReadUInt16(WriteLayout.Capacity),
            Mode = (ChargeMode)frame[WriteLayout.Mode],
            ChargeCurrentMa = frame.ReadUInt16(WriteLayout.ChargeCurrent),
            DischargeCurrentMa = frame.ReadUInt16(WriteLayout.DischargeCurrent),
            DischargeCutoffMv = frame.ReadUInt16(WriteLayout.DischargeCutoff),
            ChargeCutoffMv = frame.ReadUInt16(WriteLayout.ChargeCutoff),
            ChargeEndCurrentMa = frame.ReadUInt16(WriteLayout.ChargeEndCurrent),
            DischargeEndCurrentMa = frame.ReadUInt16(WriteLayout.DischargeEndCurrent),
            Cycles = frame[WriteLayout.Cycles],
            ChargeRestMinutes = frame[WriteLayout.ChargeRest],
            DischargeRestMinutes = frame[WriteLayout.DischargeRest],
            CycleMode = (CycleMode)frame[WriteLayout.CycleMode],
            DeltaPeakMv = frame[WriteLayout.DeltaPeak],
            TrickleCurrentMa = frame[WriteLayout.TrickleCurrent] * BatteryLimits.TrickleCurrentStepMa,
            TrickleTime = (TrickleTime)frame[WriteLayout.TrickleTime],
            CutTemperature = frame[WriteLayout.CutTemperature],
            TemperatureUnit = unit,
            CutTimeMinutes = frame.ReadUInt16(WriteLayout.CutTime),
            RestartVoltageMv = frame.ReadUInt16(WriteLayout.RestartVoltage),
        };

        return (frame[RequestLayout.Slot], settings);
    }

    /// <summary>Finds the temperature unit in any report. Null if it is damaged or belongs to a response without a unit.</summary>
    internal static TemperatureUnit? FindTemperatureUnit(ReadOnlySpan<byte> report)
    {
        try
        {
            return report.IsEmpty ? null : (ChargerCommand)report[ResponseLayout.Command] switch
            {
                ChargerCommand.ReadSystem => ParseSystem(report).TemperatureUnit,
                ChargerCommand.ReadSettings => ParseSettings(report).Settings.TemperatureUnit,
                _ => null,
            };
        }
        catch (ProtocolException)
        {
            return null;
        }
    }

    #endregion

    #region Private Methods

    private static decimal ParseTemperature(int value, TemperatureUnit unit)
    {
        var amount = (value & ~LiveLayout.TemperatureSign) / TenthsPerUnit;
        var isNegative = (value & LiveLayout.TemperatureSign) != 0;

        return unit.ToCelsius(isNegative ? -amount : amount);
    }

    /// <summary>No battery can have 0, which an empty slot reports, and sometimes also a slot that has just been started.</summary>
    private static int? ParseResistance(int milliohm) => milliohm is 0 or LiveLayout.ResistanceNotMeasured ? null : milliohm;

    private static bool IsLedOn(byte leds, int slot) => ((leds | (leds >> LiveLayout.GreenLedShift)) & (1 << slot)) != 0;

    private static void EnsureResponse(ReadOnlySpan<byte> frame, ChargerCommand command)
    {
        if (frame.Length != Frame.Length || frame[ResponseLayout.Command] != (byte)command)
        {
            throw new ProtocolException($"The response is not a valid answer to {command}.");
        }
    }

    /// <summary>Checks the last byte, which is the sum of all other bytes in live data and settings responses.</summary>
    private static void EnsureChecksum(ReadOnlySpan<byte> frame, string name)
    {
        if (frame[..ResponseLayout.Checksum].SumModulo256() != frame[ResponseLayout.Checksum])
        {
            throw new ProtocolException($"The {name} response has a wrong checksum.");
        }
    }

    private static int ReadSlot(ReadOnlySpan<byte> frame)
    {
        var slot = frame[ResponseLayout.Slot];

        return slot < Frame.SlotCount ? slot : throw new ProtocolException($"The response contains the invalid slot {slot}.");
    }

    #endregion
}
