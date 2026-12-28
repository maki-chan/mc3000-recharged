using Mc3000Recharged.Core.Protocol;

namespace Mc3000Recharged.Cli.Output;

internal static class ResistanceText
{
    #region Constants

    private const string NoValue = "-";

    #endregion

    #region Internal Methods

    /// <summary>Returns the number without its unit, or a dash if the charger has not measured the resistance.</summary>
    internal static string For(LiveData data) => data.InternalResistanceMilliohm is { } resistance ? $"{resistance}" : NoValue;

    #endregion
}
