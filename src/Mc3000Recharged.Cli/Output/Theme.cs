using Mc3000Recharged.Core.Enums;
using Spectre.Console;

namespace Mc3000Recharged.Cli.Output;

/// <summary>All colors of the program. Colors only support the text, they never carry information alone.</summary>
internal static class Theme
{
    #region Properties

    internal static Style Error { get; } = new(Color.Red);

    internal static Style Warning { get; } = new(Color.Yellow);

    internal static Style Success { get; } = new(Color.Green);

    internal static Style Muted { get; } = new(Color.Grey);

    internal static Style Heading { get; } = new(decoration: Decoration.Bold);

    #endregion

    #region Internal Methods

    internal static Style For(SlotStatus status)
    {
        return status switch
        {
            { IsError: true } => Error,
            SlotStatus.Finished => Success,
            _ => Enum.IsDefined(status) ? Style.Plain : Warning,
        };
    }

    #endregion
}
