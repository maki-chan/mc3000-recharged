using System.ComponentModel;
using Mc3000Recharged.Core.Enums;
using Spectre.Console;
using Spectre.Console.Cli;

namespace Mc3000Recharged.Cli.Commands;

/// <summary>Options that all commands have in common.</summary>
internal class ConnectionSettings : CommandSettings
{
    #region Properties

    [CommandOption("--simulate")]
    [Description("Use a simulated charger instead of USB")]
    public bool Simulate { get; init; }

    // Numbers are read as text, because the conversion errors of Spectre are hard to understand.
    [CommandOption("--speed <FACTOR>")]
    [Description("Time lapse for the simulated charger, for example 60")]
    public string? SpeedText { get; init; }

    internal double Speed => PositiveNumber.Parse(SpeedText) ?? 1;

    /// <summary>Only matters to the command that monitors.</summary>
    internal virtual PollingRate PollingRate => PollingRate.Standard;

    #endregion

    #region Public Methods

    public override ValidationResult Validate()
    {
        if (SpeedText is null)
        {
            return ValidationResult.Success();
        }

        if (PositiveNumber.Parse(SpeedText) is null)
        {
            return ValidationResult.Error($"--speed needs a positive number up to {PositiveNumber.Maximum}.");
        }

        return Simulate ? ValidationResult.Success() : ValidationResult.Error("--speed needs --simulate.");
    }

    #endregion
}
