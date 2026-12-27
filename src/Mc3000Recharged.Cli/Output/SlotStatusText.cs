using Mc3000Recharged.Core.Enums;

namespace Mc3000Recharged.Cli.Output;

internal static class SlotStatusText
{
    #region Internal Methods

    internal static string For(SlotStatus status)
    {
        var name = Enum.IsDefined(status) ? status.ToString() : $"Unknown ({(byte)status})";

        return status.IsError ? $"Error: {name}" : name;
    }

    #endregion
}
