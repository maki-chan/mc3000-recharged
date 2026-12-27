using System.ComponentModel;
using Spectre.Console;
using Spectre.Console.Cli;

namespace Mc3000Recharged.Cli.Commands;

internal sealed class MonitorSettings : ConnectionSettings
{
    #region Properties

    [CommandOption("--duration <SECONDS>")]
    [Description("Stop monitoring after this many seconds")]
    public string? DurationText { get; init; }

    internal TimeSpan? Duration => PositiveNumber.Parse(DurationText) is { } seconds ? TimeSpan.FromSeconds(seconds) : null;

    #endregion

    #region Public Methods

    public override ValidationResult Validate()
    {
        return DurationText is not null && Duration is null
            ? ValidationResult.Error($"--duration needs a positive number up to {PositiveNumber.Maximum}.")
            : base.Validate();
    }

    #endregion
}
