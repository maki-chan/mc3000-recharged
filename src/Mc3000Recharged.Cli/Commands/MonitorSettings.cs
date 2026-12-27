using System.ComponentModel;
using Mc3000Recharged.Core.Enums;
using Spectre.Console;
using Spectre.Console.Cli;

namespace Mc3000Recharged.Cli.Commands;

internal sealed class MonitorSettings : ConnectionSettings
{
    #region Properties

    [CommandOption("--duration <SECONDS>")]
    [Description("Stop monitoring after this many seconds")]
    public string? DurationText { get; init; }

    [CommandOption("-r|--high-res")]
    [Description("Poll every 100 ms instead of every 250 ms. Each poll reads one slot")]
    public bool HighResolution { get; init; }

    [CommandOption("-R|--highest-res")]
    [Description("Poll every 50 ms. Not recommended: the charger averages its values over about 1.3 seconds anyway")]
    public bool HighestResolution { get; init; }

    internal TimeSpan? Duration => PositiveNumber.Parse(DurationText) is { } seconds ? TimeSpan.FromSeconds(seconds) : null;

    internal override PollingRate PollingRate
    {
        get
        {
            if (HighestResolution)
            {
                return PollingRate.HighestResolution;
            }

            return HighResolution ? PollingRate.HighResolution : PollingRate.Standard;
        }
    }

    #endregion

    #region Public Methods

    public override ValidationResult Validate()
    {
        if (HighResolution && HighestResolution)
        {
            return ValidationResult.Error("--high-res and --highest-res cannot be used together.");
        }

        return DurationText is not null && Duration is null
            ? ValidationResult.Error($"--duration needs a positive number up to {PositiveNumber.Maximum}.")
            : base.Validate();
    }

    #endregion
}
