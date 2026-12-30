namespace Mc3000Recharged.App.Presets;

/// <summary>What a file with presets contains.</summary>
/// <param name="Presets">All presets that can be read and that the charger allows. Their names can occur more than once.</param>
/// <param name="Rejected">All others.</param>
internal sealed record PresetContent(IReadOnlyList<Preset> Presets, IReadOnlyList<RejectedPreset> Rejected)
{
    #region Properties

    /// <summary>True if a newer version of the app has written the file. Then, nothing of it is used.</summary>
    internal bool IsFromNewerApp { get; init; }

    /// <summary>False if the version or the list of the presets is missing or wrong.</summary>
    internal bool IsKnownFormat { get; init; } = true;

    #endregion
}
