using Mc3000Recharged.Core.Enums;
using Mc3000Recharged.Core.Protocol;

namespace Mc3000Recharged.Core.Simulation;

/// <summary>
/// Runs the program of one slot. The order of the steps and all timing are approximations for testing and do not
/// claim to match the firmware.
/// </summary>
internal sealed class SimulatedSlot(int index, SlotSettings settings)
{
    #region Constants

    internal const double DefaultAmbientTemperatureC = 23;
    private const double LongestPartSeconds = 1;

    /// <summary>Ends a step even if no end current is set, because the current never falls to exactly 0.</summary>
    private const double LowestEndCurrentMa = 10;

    /// <summary>
    /// How long an error is reported until the slot is in standby again. Measured once with firmware 1.27, and only for
    /// <see cref="SlotStatus.CheckVoltage"/>.
    /// </summary>
    private const double ErrorSeconds = 16;

    #endregion

    #region Fields

    private readonly Queue<SimulatedStep> _steps = new();
    private SimulatedStep? _step;
    private double _restSeconds;
    private double _stepSeconds;
    private double _peakMv;
    private double _remainingErrorSeconds;

    #endregion

    #region Properties

    internal int Index { get; } = index;

    internal SlotSettings Settings { get; set; } = settings;

    internal SimulatedBattery? Battery { get; set; }

    internal double AmbientTemperatureC { get; set; } = DefaultAmbientTemperatureC;

    /// <summary>The temperature of the battery, or of the empty slot.</summary>
    internal double TemperatureC => AmbientTemperatureC + (Battery?.WarmingC ?? 0);

    internal SlotStatus Status { get; private set; }

    internal int Cycle { get; private set; }

    internal double ElapsedSeconds { get; private set; }

    internal double VoltageMv { get; private set; }

    internal double CurrentMa { get; private set; }

    internal double CapacityMah { get; private set; }

    internal double EnergyMwh { get; private set; }

    #endregion

    #region Internal Methods

    internal void Start()
    {
        if (Battery is null || Status.IsWorking)
        {
            return;
        }

        _steps.Clear();
        AddSteps(Battery);
        ElapsedSeconds = 0;
        NextStep();
    }

    internal void Stop()
    {
        if (Status.IsWorking)
        {
            End(SlotStatus.Standby);
        }
    }

    internal void Fail(SlotStatus error)
    {
        End(error);
        _remainingErrorSeconds = ErrorSeconds;
    }

    internal void ClearError()
    {
        if (Status.IsError)
        {
            Status = SlotStatus.Standby;
        }
    }

    internal void Advance(double seconds)
    {
        while (seconds > 0)
        {
            var part = Math.Min(LongestPartSeconds, seconds);
            seconds -= part;
            AdvancePart(part);
        }
    }

    #endregion

    #region Private Methods

    private void AdvancePart(double seconds)
    {
        _remainingErrorSeconds -= seconds;

        if (_remainingErrorSeconds <= 0)
        {
            ClearError();
        }

        if (Battery is not { } battery)
        {
            VoltageMv = 0;

            return;
        }

        if (!Status.IsWorking || _step is not { } step)
        {
            battery.Apply(0, seconds);
            VoltageMv = battery.OpenCircuitMv;

            return;
        }

        ElapsedSeconds += seconds;

        if (Status == SlotStatus.Rest)
        {
            battery.Apply(0, seconds);
            VoltageMv = battery.OpenCircuitMv;
            _restSeconds -= seconds;

            if (_restSeconds <= 0)
            {
                NextStep();
            }

            return;
        }

        // Constant current first. Once the cutoff voltage is reached, the current falls (constant voltage).
        var openCircuit = battery.OpenCircuitMv;
        var limit = (double)(step.Charging ? Settings.ChargeCurrentMa : Settings.DischargeCurrentMa);
        var endCurrent = (double)(step.Charging ? Settings.ChargeEndCurrentMa : Settings.DischargeEndCurrentMa);
        var available = (step.Charging ? step.CutoffMv - openCircuit : openCircuit - step.CutoffMv)
            * SimulationUnits.MilliPerUnit / battery.ResistanceMilliohm;
        var current = Math.Clamp(available, 0, limit);
        var sign = step.Charging ? 1.0 : -1.0;

        battery.Apply(sign * current, seconds);
        VoltageMv = battery.OpenCircuitMv + (sign * current * battery.ResistanceMilliohm / SimulationUnits.MilliPerUnit);
        CurrentMa = current;
        CapacityMah += current * seconds / SimulationUnits.SecondsPerHour;
        EnergyMwh += current * VoltageMv / SimulationUnits.MilliPerUnit * seconds / SimulationUnits.SecondsPerHour;
        _stepSeconds += seconds;
        _peakMv = Math.Max(_peakMv, VoltageMv);

        var deltaPeak = step.Charging && battery.HasDeltaPeak && _peakMv - VoltageMv >= Settings.DeltaPeakMv;

        if (deltaPeak || (current < limit && current <= Math.Max(endCurrent, LowestEndCurrentMa)))
        {
            FinishStep(step);
        }
        else if (Settings.CutTimeMinutes > 0 && _stepSeconds >= Settings.CutTimeMinutes * SimulationUnits.SecondsPerMinute)
        {
            Fail(SlotStatus.TimeLimit);
        }
        else if (TemperatureC >= (double)Settings.TemperatureUnit.ToCelsius(Settings.CutTemperature))
        {
            Fail(SlotStatus.BatteryTooHot);
        }
    }

    private void AddSteps(SimulatedBattery battery)
    {
        var isStorage = Settings.Mode == ChargeMode.StorageOrBreakIn && Settings.BatteryType.IsLithium;
        bool[] sequence = Settings.Mode switch
        {
            ChargeMode.Charge => [true],
            ChargeMode.Discharge => [false],
            ChargeMode.StorageOrBreakIn when isStorage => [battery.OpenCircuitMv < Settings.ChargeCutoffMv],
            ChargeMode.Cycle => Settings.CycleMode switch
            {
                CycleMode.ChargeDischarge => [true, false],
                CycleMode.ChargeDischargeCharge => [true, false, true],
                CycleMode.DischargeCharge => [false, true],
                _ => [false, true, false],
            },
            _ => [true, false, true],
        };

        var cycles = Settings.Mode == ChargeMode.Cycle ? Settings.Cycles : 1;

        for (var cycle = 1; cycle <= cycles; cycle++)
        {
            foreach (var charging in sequence)
            {
                _steps.Enqueue(new SimulatedStep(
                    charging,
                    charging || isStorage ? Settings.ChargeCutoffMv : Settings.DischargeCutoffMv,
                    cycle,
                    charging ? Settings.ChargeRestMinutes : Settings.DischargeRestMinutes));
            }
        }
    }

    private void NextStep()
    {
        if (!_steps.TryDequeue(out var step))
        {
            End(SlotStatus.Finished);

            return;
        }

        _step = step;
        _stepSeconds = 0;
        _peakMv = 0;
        CapacityMah = 0;
        EnergyMwh = 0;
        Cycle = step.Cycle;
        Status = step.Charging ? SlotStatus.Charge : SlotStatus.Discharge;
    }

    private void FinishStep(SimulatedStep step)
    {
        if (_steps.Count == 0)
        {
            End(SlotStatus.Finished);

            return;
        }

        CurrentMa = 0;
        _restSeconds = step.RestMinutes * SimulationUnits.SecondsPerMinute;
        Status = SlotStatus.Rest;
    }

    private void End(SlotStatus status)
    {
        _steps.Clear();
        _step = null;
        CurrentMa = 0;
        Status = status;
    }

    #endregion
}
