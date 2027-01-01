using System.Text.Json;
using Mc3000Recharged.App.Enums;

namespace Mc3000Recharged.App.Settings;

/// <summary>Reads and writes the settings file. A missing or unreadable file never keeps the app from starting.</summary>
internal sealed class SettingsStore(string file)
{
    #region Constants

    private const string FileName = "settings.json";

    #endregion

    #region Properties

    /// <summary>For example %APPDATA%\MC3000 Recharged on Windows, and ~/.config/mc3000-recharged on Linux.</summary>
    internal static string DefaultFolder => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData, Environment.SpecialFolderOption.DoNotVerify),
        OperatingSystem.IsLinux() ? "mc3000-recharged" : "MC3000 Recharged");

    internal static string DefaultFile => Path.Combine(DefaultFolder, FileName);

    #endregion

    #region Internal Methods

    internal AppSettings Load()
    {
        try
        {
            return Read();
        }
        catch (JsonException)
        {
            // The next change would overwrite the file, which the user may want to repair.
            SafeFile.TryKeepDamaged(file);

            return new AppSettings();
        }
    }

    /// <summary>Like <see cref="Load"/>, but never writes anything, because the files belong to another instance of the app.</summary>
    internal AppSettings Peek()
    {
        try
        {
            return Read();
        }
        catch (JsonException)
        {
            return new AppSettings();
        }
    }

    /// <summary>Returns false if the file cannot be written.</summary>
    internal bool TrySave(AppSettings settings)
    {
        var content = new SettingsFile(
            settings.Language.ToString(),
            settings.Theme.ToString(),
            settings.PollingRate.ToString(),
            settings.TimeRange.ToString(),
            settings.SlotChart.Quantities.ToString(),
            settings.SlotChart.Layout.ToString(),
            settings.OverviewChart.Quantities.ToString(),
            settings.OverviewChart.Layout.ToString(),
            settings.RecordingChart.Quantities.ToString(),
            settings.RecordingChart.Layout.ToString(),
            settings.ComparisonChart.Quantities.ToString(),
            settings.ComparisonChart.Layout.ToString(),
            settings.ChartMemory.ToString());

        return SafeFile.TryWrite(file, JsonSerializer.Serialize(content, SettingsFileContext.Default.SettingsFile));
    }

    #endregion

    #region Private Methods

    /// <exception cref="JsonException">The file is damaged.</exception>
    private AppSettings Read()
    {
        try
        {
            using var stream = File.OpenRead(file);

            return Convert(JsonSerializer.Deserialize(stream, SettingsFileContext.Default.SettingsFile));
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            // There is no file before the first change.
            return new AppSettings();
        }
    }

    private static AppSettings Convert(SettingsFile? content)
    {
        var defaults = new AppSettings();

        return new AppSettings
        {
            Language = Parse(content?.Language, defaults.Language),
            Theme = Parse(content?.Theme, defaults.Theme),
            PollingRate = Parse(content?.PollingRate, defaults.PollingRate),
            TimeRange = Parse(content?.TimeRange, defaults.TimeRange),
            SlotChart = ParseOptions(content?.Quantities, content?.Layout, defaults.SlotChart),
            OverviewChart = ParseOptions(content?.OverviewQuantities, content?.OverviewLayout, defaults.OverviewChart),
            RecordingChart = ParseOptions(content?.RecordingQuantities, content?.RecordingLayout, defaults.RecordingChart),
            ComparisonChart = ParseOptions(content?.ComparisonQuantities, content?.ComparisonLayout, defaults.ComparisonChart),
            ChartMemory = Parse(content?.ChartMemory, defaults.ChartMemory),
        };
    }

    private static T Parse<T>(string? text, T fallback)
        where T : struct, Enum
    {
        return Enum.TryParse<T>(text, out var value) && Enum.IsDefined(value) ? value : fallback;
    }

    private static ChartOptions ParseOptions(string? quantities, string? layout, ChartOptions fallback)
    {
        return new ChartOptions(ParseQuantities(quantities, fallback.Quantities), Parse(layout, fallback.Layout));
    }

    /// <summary>Several quantities are a combination, which is not defined by itself.</summary>
    private static Quantity ParseQuantities(string? text, Quantity fallback)
    {
        return Enum.TryParse<Quantity>(text, out var value) && (value & ~Quantity.All) == Quantity.None ? value : fallback;
    }

    #endregion
}
