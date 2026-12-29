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
    private readonly AppSettings _defaults = new();

    /// <summary>True from the first click until the user has decided.</summary>
    private bool _isResetRequested;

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

    /// <summary>False if all settings already have their defaults.</summary>
    public bool CanReset => _settings.Current != _defaults;

    /// <summary>True while the user has to confirm that all settings are reset.</summary>
    public bool IsResetWarningVisible => _isResetRequested && CanReset;

    /// <summary>What the user loses. Only mentions what applies to the current settings.</summary>
    public string ResetWarning
    {
        get
        {
            var current = _settings.Current;
            var parts = new List<string> { _localizer[TextKey.ResetSettingsWarning] };

            if (current.ChartMemory.Bytes > _defaults.ChartMemory.Bytes)
            {
                parts.Add(_localizer.Format(TextKey.ResetSettingsMemory, KeepTogether(current.ChartMemory), KeepTogether(_defaults.ChartMemory)));
            }

            if (current.Language != _defaults.Language)
            {
                parts.Add(_localizer[TextKey.ResetSettingsLanguage]);
            }

            return string.Join(' ', parts);
        }
    }

    /// <summary>Only shows the warning.</summary>
    public Command RequestResetCommand { get; }

    public Command ResetCommand { get; }

    public Command CancelResetCommand { get; }

    /// <summary>Closes the dialog, or only the warning if there is one.</summary>
    public Command BackCommand { get; }

    public Command CloseCommand { get; }

    #endregion

    #region Constructors

    internal SettingsViewModel(SettingsService settings, Localizer localizer, Action close)
    {
        _settings = settings;
        _localizer = localizer;
        RequestResetCommand = new Command(() => RequestReset(true));
        CancelResetCommand = new Command(() => RequestReset(false));
        ResetCommand = new Command(Reset);
        CloseCommand = new Command(() =>
        {
            RequestReset(false);
            close();
        });
        BackCommand = new Command(() => (IsResetWarningVisible ? CancelResetCommand : CloseCommand).Execute(null));
        Themes =
        [
            CreateTheme(AppTheme.System, TextKey.ThemeSystem, TextKey.ThemeSystemHint),
            CreateTheme(AppTheme.Light, TextKey.ThemeLight),
            CreateTheme(AppTheme.Dark, TextKey.ThemeDark),
        ];
        Languages = [CreateLanguage(AppLanguage.English, "English"), CreateLanguage(AppLanguage.German, "Deutsch")];
        PollingRates = [.. Enum.GetValues<PollingRate>().Select(CreatePollingRate)];
        ChartMemories = [.. Enum.GetValues<ChartMemory>().Select(CreateChartMemory)];

        settings.Changed += (_, _) =>
        {
            // The user has seen a warning for other settings, and it must not come back later by itself.
            _isResetRequested = false;
            Refresh();
        };
        localizer.LanguageChanged += (_, _) => Refresh();
    }

    #endregion

    #region Private Methods

    /// <summary>Returns the name of a limit without a place for a line break in front of the unit.</summary>
    private static string KeepTogether(ChartMemory memory) => memory.Name.Replace(' ', '\u00A0');

    private void RequestReset(bool isRequested)
    {
        _isResetRequested = isRequested;
        RaiseAllChanged();
    }

    /// <summary>
    /// Every part of the app applies its settings again, as after any other change. This only concerns the app: nothing may ever be
    /// written, started or stopped at the charger here.
    /// </summary>
    private void Reset() => _settings.Change(_ => _defaults);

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
