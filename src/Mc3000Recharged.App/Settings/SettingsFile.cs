namespace Mc3000Recharged.App.Settings;

/// <summary>
/// The content of the settings file. Everything is text, so that a value from a newer version only resets this one
/// setting instead of making the whole file unreadable.
/// </summary>
internal sealed record SettingsFile(
    string? Language,
    string? Theme,
    string? PollingRate,
    string? TimeRange,
    string? Quantities,
    string? Layout,
    string? OverviewQuantities,
    string? OverviewLayout,
    string? RecordingQuantities,
    string? RecordingLayout,
    string? ComparisonQuantities,
    string? ComparisonLayout,
    string? ChartMemory);
