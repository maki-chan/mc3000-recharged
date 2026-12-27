using Mc3000Recharged.Core.Enums;
using Mc3000Recharged.Core.Protocol;

namespace Mc3000Recharged.Core.Simulation;

/// <summary>Properties of a simulated charger.</summary>
public sealed record SimulatedChargerOptions
{
    #region Fields

    private static readonly Version DefaultFirmware = new(1, 25);

    #endregion

    #region Properties

    /// <summary>How many simulated seconds pass per real second.</summary>
    public double Speed { get; init; } = 1;

    public TransportAccess Access { get; init; } = TransportAccess.ReadWrite;

    internal string DeviceType { get; init; } = SystemInfo.ExpectedDeviceType;

    internal Version Firmware { get; init; } = DefaultFirmware;

    internal TimeProvider TimeProvider { get; init; } = TimeProvider.System;

    #endregion
}
