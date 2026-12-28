namespace Mc3000Recharged.Core.Enums;

/// <summary>Which commands a transport passes on to the charger.</summary>
public enum TransportAccess
{
    /// <summary>Only the three commands that read data.</summary>
    ReadOnly,

    /// <summary>Reading, and writing settings. Starting and stopping the slots is refused.</summary>
    WriteSettings,

    /// <summary>All known commands, including writing settings and starting or stopping the slots.</summary>
    ReadWrite,
}
