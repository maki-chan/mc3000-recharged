using Mc3000Recharged.Core.Enums;

namespace Mc3000Recharged.Core.Simulation;

/// <summary>A simple battery: an open-circuit voltage that depends on the charge, and an internal resistance.</summary>
internal sealed class SimulatedBattery(
    BatteryType type, int capacityMah, double charge, int resistanceMilliohm = SimulatedBattery.DefaultResistanceMilliohm)
{
    #region Constants

    internal const double AmbientTemperatureC = 23;
    private const int DefaultResistanceMilliohm = 50;

    /// <summary>Below this charge the voltage falls steeply, above it the voltage is rather flat.</summary>
    private const double KneeCharge = 0.1;

    /// <summary>The voltage at the knee as a part of the way from empty to full.</summary>
    private const double KneeLevel = 0.5;

    /// <summary>How steeply the voltage falls off a cliff when the battery is empty.</summary>
    private const double DeepDischargeSlope = 20;

    /// <summary>How far the voltage of nickel batteries drops when they are overcharged by their whole capacity.</summary>
    private const double PeakDropMv = 600;

    private const double HeatingPerMilliohm = 0.08;
    private const double OverchargeHeatingPerAmpere = 8;
    private const double ThermalTimeConstantSeconds = 600;

    #endregion

    #region Fields

    /// <summary>Open-circuit voltages in mV.</summary>
    private static readonly Dictionary<BatteryType, (int Empty, int Full)> Voltages = new()
    {
        [BatteryType.LiIon] = (2900, 4200),
        [BatteryType.LiFe] = (2800, 3600),
        [BatteryType.LiHv] = (3000, 4350),
        [BatteryType.Lto] = (1700, 2850),
        [BatteryType.NiZn] = (1200, 1900),
        [BatteryType.Ram] = (900, 1550),
    };

    /// <summary>Used for all types that are not in <see cref="Voltages"/>.</summary>
    private static readonly (int Empty, int Full) NickelVoltages = (900, 1450);

    #endregion

    #region Properties

    internal BatteryType Type { get; } = type;

    internal int ResistanceMilliohm { get; } = resistanceMilliohm;

    internal double TemperatureC { get; private set; } = AmbientTemperatureC;

    /// <summary>True for types whose voltage drops again when they are full.</summary>
    internal bool HasDeltaPeak => Type is BatteryType.NiMh or BatteryType.NiCd or BatteryType.Eneloop;

    internal double OpenCircuitMv
    {
        get
        {
            var (empty, full) = Voltages.GetValueOrDefault(Type, NickelVoltages);

            if (Charge > 1 && HasDeltaPeak)
            {
                return full - ((Charge - 1) * PeakDropMv);
            }

            var relative = Charge switch
            {
                < 0 => Charge * DeepDischargeSlope,
                < KneeCharge => Charge * (KneeLevel / KneeCharge),
                _ => KneeLevel + ((Charge - KneeCharge) / (1 - KneeCharge) * (1 - KneeLevel)),
            };

            return Math.Max(0, empty + ((full - empty) * relative));
        }
    }

    private int CapacityMah { get; } = capacityMah;

    /// <summary>State of charge. 0 is empty, 1 is full; slight over- and undercharging is possible.</summary>
    private double Charge { get; set; } = charge;

    #endregion

    #region Internal Methods

    /// <summary>Applies a current for some time. Positive values charge, negative values discharge.</summary>
    internal void Apply(double currentMa, double seconds)
    {
        Charge += currentMa * seconds / SimulationUnits.SecondsPerHour / CapacityMah;

        var amperes = currentMa / SimulationUnits.MilliPerUnit;
        var heating = amperes * amperes * ResistanceMilliohm * HeatingPerMilliohm;

        if (Charge > 1 && currentMa > 0)
        {
            heating += OverchargeHeatingPerAmpere * amperes;
        }

        var target = AmbientTemperatureC + heating;
        TemperatureC += (target - TemperatureC) * (1 - Math.Exp(-seconds / ThermalTimeConstantSeconds));
    }

    #endregion
}
