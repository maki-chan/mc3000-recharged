using Spectre.Console;
using Spectre.Console.Cli;
using Spectre.Console.Cli.Help;
using Spectre.Console.Rendering;

namespace Mc3000Recharged.Cli;

/// <summary>The standard help, followed by the promise that this program only reads.</summary>
internal sealed class ReadOnlyHelpProvider(ICommandAppSettings settings) : HelpProvider(settings)
{
    #region Public Methods

    public override IEnumerable<IRenderable> GetFooter(ICommandModel model, ICommandInfo? command)
    {
        return [Text.NewLine, new Text("None of the commands changes anything on the charger."), Text.NewLine];
    }

    #endregion
}
