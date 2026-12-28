using System.Reflection;

namespace Mc3000Recharged.Core;

/// <summary>The version of MC3000 Recharged. It is the same for the library, the app and the command line program.</summary>
public static class ProductVersion
{
    #region Constants

    /// <summary>Separates the version from the commit it was built from.</summary>
    private const char CommitSeparator = '+';

    #endregion

    #region Properties

    /// <summary>The full version from the Git tag, for example 0.2.0-beta.1, but without the commit.</summary>
    public static string Current { get; } = typeof(ProductVersion).Assembly
        .GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion.Split(CommitSeparator)[0] ?? "unknown";

    #endregion
}
