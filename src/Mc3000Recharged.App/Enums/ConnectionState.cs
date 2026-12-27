namespace Mc3000Recharged.App.Enums;

internal enum ConnectionState
{
    NotConnected,
    Connected,

    /// <summary>The charger was connected before. The last values are still shown.</summary>
    Lost,
}
