using Mc3000Recharged.App.Enums;
using Mc3000Recharged.App.Extensions;
using Mc3000Recharged.App.Localization;
using Mc3000Recharged.App.Settings;
using Mc3000Recharged.Core;
using Mc3000Recharged.Core.Client;
using Mc3000Recharged.Core.Enums;

namespace Mc3000Recharged.App.ViewModels;

/// <summary>The settings dialog. Every change applies at once.</summary>
internal sealed class SettingsViewModel : ObservableObject
{
    #region Fields

    private readonly SettingsService _settings;
    private readonly Localizer _localizer;

    #endregion

    #region Properties

    public IReadOnlyList<Choice> Themes { get; }

    public IReadOnlyList<Choice> Languages { get; }

    public IReadOnlyList<Choice> PollingRates { get; }

    public IReadOnlyList<Choice> ChartMemories { get; }

    public Choice? SelectedLanguage
    {
        get => Languages.FirstOrDefault(choice => choice.IsSelected);
        set => value?.IsSelected = true;
    }

    public bool HasSaveFailed => _settings.HasSaveFailed;

    public string SaveText => _localizer[HasSaveFailed ? TextKey.SettingsNotSaved : TextKey.SettingsSaved];

    public string VersionText => _localizer.Format(TextKey.AppVersion, ProductVersion.Current);

    public Command CloseCommand { get; }

    #endregion

    #region Constructors

    internal SettingsViewModel(SettingsService settings, Localizer localizer, Action close)
    {
        _settings = settings;
        _localizer = localizer;
        CloseCommand = new Command(close);
        Themes =
        [
            CreateTheme(AppTheme.System, TextKey.ThemeSystem, TextKey.ThemeSystemHint),
            CreateTheme(AppTheme.Light, TextKey.ThemeLight),
            CreateTheme(AppTheme.Dark, TextKey.ThemeDark),
        ];
        Languages = [CreateLanguage(AppLanguage.English, "English"), CreateLanguage(AppLanguage.German, "Deutsch")];
        PollingRates = [.. Enum.GetValues<PollingRate>().Select(CreatePollingRate)];
        ChartMemories = [.. Enum.GetValues<ChartMemory>().Select(CreateChartMemory)];

        settings.Changed += (_, _) => Refresh();
        localizer.LanguageChanged += (_, _) => Refresh();
    }

    #endregion

    #region Private Methods

    private Choice CreateTheme(AppTheme theme, TextKey text, TextKey? hint = null)
    {
        return new Choice(
            () => _localizer[text],
            () => _settings.Current.Theme == theme,
            () => _settings.Change(current => current with { Theme = theme }))
        {
            GetHint = hint is { } key ? () => _localizer[key] : null,
        };
    }

    /// <summary>The name of a language is always shown in this language, so that everyone can find their own.</summary>
    private Choice CreateLanguage(AppLanguage language, string name)
    {
        return new Choice(
            () => name,
            () => _settings.Current.Language == language,
            () => _settings.Change(current => current with { Language = language }));
    }

    private Choice CreatePollingRate(PollingRate rate)
    {
        return new Choice(
            () => _localizer[rate.Text],
            () => _settings.Current.PollingRate == rate,
            () => _settings.Change(current => current with { PollingRate = rate }))
        {
            GetHint = () => DescribePollingRate(rate),
            GetNotRecommendedReason = rate == PollingRate.HighestResolution
                ? () => _localizer.Format(TextKey.PollingRateHighestReason, _localizer[PollingRate.HighResolution.Text])
                : null,
        };
    }

    private string DescribePollingRate(PollingRate rate)
    {
        // Each poll reads only one of the slots.
        var valuesPerSecond = 1 / (rate.Interval.TotalSeconds * Mc3000Client.SlotCount);
        var text = valuesPerSecond > 1 ? TextKey.PollingRateHint : TextKey.PollingRateHintOne;

        return _localizer.Format(text, rate.Interval.TotalMilliseconds, valuesPerSecond);
    }

    private Choice CreateChartMemory(ChartMemory memory)
    {
        return new Choice(
            () => memory.Name,
            () => _settings.Current.ChartMemory == memory,
            () => _settings.Change(current => current with { ChartMemory = memory }));
    }

    private void Refresh()
    {
        foreach (var choice in Themes.Concat(Languages).Concat(PollingRates).Concat(ChartMemories))
        {
            choice.Refresh();
        }

        RaiseAllChanged();
    }

    #endregion
}
