using Mc3000Recharged.App.Connection;
using Mc3000Recharged.App.Enums;
using Mc3000Recharged.App.Extensions;
using Mc3000Recharged.App.Localization;
using Mc3000Recharged.App.Presets;
using Mc3000Recharged.App.Recordings;
using Mc3000Recharged.App.Settings;
using Mc3000Recharged.Core.Enums;

namespace Mc3000Recharged.App.ViewModels;

/// <summary>The main window with its navigation and its status bar.</summary>
internal sealed class MainViewModel : ObservableObject
{
    #region Fields

    private readonly SettingsService _settings;
    private readonly Localizer _localizer;
    private readonly ChargerMonitor _monitor;
    private AppPage _page = AppPage.Monitor;
    private bool _isSettingsOpen;

    #endregion

    #region Properties

    public MonitorViewModel Monitor { get; }

    public RecordingsViewModel Recordings { get; }

    public PresetsViewModel Presets { get; }

    public SettingsViewModel Settings { get; }

    /// <summary>The dialog that saves the settings of a slot as a preset.</summary>
    public SavePresetViewModel SavePreset { get; }

    /// <summary>The dialog that warns before the app is closed while it records.</summary>
    public CloseAppViewModel CloseApp { get; }

    public IReadOnlyList<Choice> Pages { get; }

    /// <summary>All notices that the app knows, from the most to the least important one. Most of them are not visible.</summary>
    public IReadOnlyList<Notice> Notices { get; }

    public bool IsMonitorPage => _page == AppPage.Monitor;

    public bool IsRecordingsPage => _page == AppPage.Recordings;

    public bool IsPresetsPage => _page == AppPage.Presets;

    public bool IsSettingsOpen
    {
        get => _isSettingsOpen;
        private set => Set(ref _isSettingsOpen, value);
    }

    public Command OpenSettingsCommand { get; }

    public bool IsSimulated => _monitor.IsSimulated;

    public string ConnectionText => _localizer[_monitor.State switch
    {
        ConnectionState.Connected => _monitor.IsSimulated ? TextKey.ConnectionSimulated : TextKey.ConnectionUsb,
        ConnectionState.Lost => TextKey.ConnectionLost,
        _ => TextKey.ConnectionNone,
    }];

    public string? FirmwareText => _monitor.Firmware is { } firmware ? _localizer.Format(TextKey.Firmware, firmware) : null;

    /// <summary>
    /// Every slot reports the temperature of the charger. The highest one is shown, to be on the safe side. Null without a
    /// connection, because an old temperature would look like the current one.
    /// </summary>
    public string? ChargerTemperatureText
    {
        get
        {
            var warmest = Monitor.Slots.MaxBy(slot => slot.ChargerTemperatureC);

            if (!Monitor.IsConnected || warmest is not { ChargerTemperatureC: { } celsius })
            {
                return null;
            }

            var temperature = warmest.TemperatureUnit.FromCelsius(celsius).ToString("F0", _localizer.Culture);

            return _localizer.Format(TextKey.ChargerTemperature, temperature, warmest.TemperatureUnit.Symbol);
        }
    }

    public string? WarningText
    {
        get
        {
            // Without a connection, no slot answers. The text of the connection already says so.
            if (!Monitor.IsConnected)
            {
                return null;
            }

            if (Monitor.ProgramControl is { IsWaiting: true, IsLate: false })
            {
                return _localizer[TextKey.WaitingForCharger];
            }

            var slot = Monitor.Slots.Select((slot, index) => slot.HasError ? index + 1 : 0).FirstOrDefault(number => number > 0);

            return slot > 0 ? _localizer.Format(TextKey.NoAnswer, slot) : null;
        }
    }

    public string PollingRateText => _localizer.Format(TextKey.PollingRateStatus, _localizer[_settings.Current.PollingRate.Text]);

    #endregion

    #region Constructors

    internal MainViewModel(SettingsService settings, PresetService presets, Localizer localizer, ChargerMonitor monitor, Recorder recorder)
    {
        _settings = settings;
        _localizer = localizer;
        _monitor = monitor;
        Monitor = new MonitorViewModel(settings, presets, localizer, monitor);
        Recordings = new RecordingsViewModel(recorder, settings, localizer, monitor, Monitor.Slots, TimeZoneInfo.Local);
        Presets = new PresetsViewModel(presets, localizer, monitor, Monitor);
        SavePreset = new SavePresetViewModel(presets, localizer);
        CloseApp = new CloseAppViewModel(recorder, localizer, monitor);
        Monitor.SlotSettings.SavePresetRequested += (_, slotSettings) => SavePreset.Open(slotSettings);
        var control = Monitor.ProgramControl;
        Settings = new SettingsViewModel(settings, localizer, () => IsSettingsOpen = false);
        OpenSettingsCommand = new Command(() => IsSettingsOpen = true);
        Pages =
        [
            CreatePage(AppPage.Monitor, TextKey.Monitor),
            CreatePage(AppPage.Recordings, TextKey.Recordings),
            CreatePage(AppPage.Presets, TextKey.Presets),
        ];
        Notices =
        [
            CreateNotice(NoticeKind.Warning, TextKey.ChargerLostTitle, TextKey.ChargerLostMessage, () => monitor.State == ConnectionState.Lost),
            new Notice(
                NoticeKind.Error,
                () => localizer[TextKey.NotStartedTitle],
                DescribeRejection,
                () => control.Rejection is not null)
            {
                // The other reasons have nothing to do with the settings.
                GetActionText = () => control.Rejection?.Reason is StartRejectionReason.SettingsNotAllowed or StartRejectionReason.SettingsChanged
                    ? localizer[TextKey.ShowSettings]
                    : null,
                ActionCommand = new Command(ShowRejectedSlots),
            },
            CreateNotice(NoticeKind.Warning, TextKey.NotStartedTitle, TextKey.StartFailedMessage, () => control.HasStartFailed),
            CreateNotice(NoticeKind.Warning, TextKey.NotStoppedTitle, TextKey.NothingRunning, () => control.IsStopRejected),
            CreateNotice(
                NoticeKind.Error, TextKey.StopUnconfirmedTitle, TextKey.StopUnconfirmedMessage, () => control.IsStopUnconfirmed),
            CreateNotice(
                NoticeKind.Warning, TextKey.StartUnconfirmedTitle, TextKey.StartUnconfirmedMessage, () => control.IsStartUnconfirmed),

            // A start that was refused because of the reset already says the same and shows the same settings.
            new Notice(
                NoticeKind.Warning,
                () => localizer[TextKey.SlotsResetTitle],
                () => localizer[TextKey.SlotsResetMessage],
                () => control.ResetSlots.Count > 0 && control.Rejection?.Reason != StartRejectionReason.SettingsChanged)
            {
                GetActionText = () => localizer[TextKey.ShowSettings],
                ActionCommand = new Command(() => ShowSettings(control.ResetSlots)),
            },
            new Notice(
                NoticeKind.Warning,
                () => localizer[TextKey.RecordingProblemTitle],
                () => recorder.Problem is { } problem ? localizer[problem.Text] : "",
                () => recorder.Problem is not null),
            CreateNotice(NoticeKind.Warning, TextKey.PresetsNotSavedTitle, TextKey.PresetsNotSavedMessage, () => presets.HasSaveFailed),
            CreateNotice(NoticeKind.Warning, TextKey.WriteTestTitle, TextKey.WriteTestMessage, () => monitor is { IsSimulated: false, CanWrite: true }),
        ];

        settings.Changed += (_, _) => Refresh();
        presets.Changed += (_, _) => RefreshNotices();
        recorder.ProblemChanged += (_, _) => RefreshNotices();
        localizer.LanguageChanged += (_, _) => Refresh();
        monitor.StateChanged += (_, _) => Refresh();
        control.PropertyChanged += (_, _) =>
        {
            RefreshNotices();
            RaiseAllChanged();
        };

        // The slots were updated before, because their view model is older and gets the event first.
        monitor.ReadingReceived += (_, _) => RaiseAllChanged();
    }

    #endregion

    #region Private Methods

    private Choice CreatePage(AppPage page, TextKey text)
    {
        return new Choice(() => _localizer[text], () => _page == page, () => ShowPage(page));
    }

    private Notice CreateNotice(NoticeKind kind, TextKey title, TextKey message, Func<bool> isVisible)
    {
        return new Notice(kind, () => _localizer[title], () => _localizer[message], isVisible);
    }

    private string DescribeRejection()
    {
        // The bar also asks for its text while it is hidden.
        if (Monitor.ProgramControl.Rejection is not { } rejection)
        {
            return "";
        }

        if (rejection.Reason == StartRejectionReason.SlotError)
        {
            return Monitor.ProgramControl.DescribeErrors(rejection.Slots);
        }

        var text = rejection.Reason switch
        {
            StartRejectionReason.NoBattery => TextKey.NoBattery,
            StartRejectionReason.AlreadyRunning => TextKey.AlreadyRunning,
            StartRejectionReason.SettingsChanged => TextKey.StartChangedMessage,
            _ => TextKey.StartRejectedMessage,
        };

        return _localizer.Format(text, _localizer.NameSlots(rejection.Slots));
    }

    private void ShowPage(AppPage page)
    {
        _page = page;

        if (page == AppPage.Recordings)
        {
            Recordings.Open();
        }

        Refresh();
    }

    private void Refresh()
    {
        foreach (var page in Pages)
        {
            page.Refresh();
        }

        RefreshNotices();
        RaiseAllChanged();
    }

    private void RefreshNotices()
    {
        foreach (var notice in Notices)
        {
            notice.Refresh();
        }
    }

    private void ShowRejectedSlots()
    {
        var control = Monitor.ProgramControl;

        // Empty slots are not a reason to refuse a start, but the charger has reset them too. Otherwise, their notice would follow.
        ShowSettings(control.Rejection?.Reason == StartRejectionReason.SettingsChanged
            ? [.. control.RejectedSlots.Union(control.ResetSlots).Order()]
            : control.RejectedSlots);
    }

    private void ShowSettings(IReadOnlyList<int> slots)
    {
        Monitor.Select([.. slots.Select(slot => Monitor.Slots[slot])]);

        // If the slots were already selected, nothing would tell the sidebar that the user now looks at the new values.
        Monitor.SlotSettings.RetryCommand.Execute(null);
        ShowPage(AppPage.Monitor);
    }

    #endregion
}
