namespace Mc3000Recharged.Cli;

internal static class ExitCode
{
    #region Constants

    internal const int Success = 0;

    /// <summary>The charger was not found, did not answer, or answered with invalid data.</summary>
    internal const int ChargerError = 1;

    /// <summary>The command line is wrong. Nothing was sent to a charger.</summary>
    internal const int InvalidArguments = 2;

    #endregion
}
