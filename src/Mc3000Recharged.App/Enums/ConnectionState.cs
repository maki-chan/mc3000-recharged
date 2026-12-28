namespace Mc3000Recharged.App.Enums;

internal enum ConnectionState
{
    /// <summary>No charger was found since the start of the app.</summary>
    NotConnected,
    Connected,

    /// <summary>The charger was connected before. The last values are still shown.</summary>
    Lost,
}
