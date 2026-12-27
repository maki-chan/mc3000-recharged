using Spectre.Console;
using Spectre.Console.Cli;
using Spectre.Console.Cli.Help;
using Spectre.Console.Rendering;

namespace Mc3000Recharged.Cli;

/// <summary>The standard help with the version option, followed by the promise that this program only reads.</summary>
internal sealed class ReadOnlyHelpProvider(ICommandAppSettings settings) : HelpProvider(settings)
{
    #region Public Methods

    public override IEnumerable<IRenderable> GetOptions(ICommandModel model, ICommandInfo? command)
    {
        var options = base.GetOptions(model, command).ToList();

        // Commands have no version option, only the program itself.
        if (command is null)
        {
            foreach (var grid in options.OfType<Grid>())
            {
                grid.AddRow(
                    new Text($"{CliApplication.ShortVersionOption}, {CliApplication.VersionOption}"),
                    new Text("Prints version information"));
            }
        }

        return options;
    }

    public override IEnumerable<IRenderable> GetFooter(ICommandModel model, ICommandInfo? command)
    {
        return [Text.NewLine, new Text("None of the commands changes anything on the charger."), Text.NewLine];
    }

    #endregion
}
