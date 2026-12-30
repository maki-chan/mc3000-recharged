using Mc3000Recharged.App.Charts;
using Mc3000Recharged.App.Connection;
using Mc3000Recharged.App.Enums;
using Mc3000Recharged.App.Localization;
using Mc3000Recharged.App.Presets;
using Mc3000Recharged.App.Settings;
using Mc3000Recharged.Core.Client;

namespace Mc3000Recharged.App.ViewModels;

/// <summary>The live values of the four slots, and the settings of those that are selected.</summary>
internal sealed class MonitorViewModel : ObservableObject
{
    #region Fields

    private readonly SettingsService _settings;
    private readonly Localizer _localizer;
    private readonly ChargerMonitor _monitor;

    #endregion

    #region Properties

    public IReadOnlyList<SlotViewModel> Slots { get; }

    public ProgramControlViewModel ProgramControl { get; }

    /// <summary>The sidebar with the settings of the selected slots.</summary>
    public SlotSettingsViewModel SlotSettings { get; }

    /// <summary>The large chart of one slot. As long as it is open, it replaces the four cards and the chart below them.</summary>
    public SlotChartViewModel SlotChart { get; }

    /// <summary>The chart below the cards.</summary>
    public OverviewChartViewModel OverviewChart { get; }

    public string SelectionText => SelectedCount == 0
        ? _localizer[TextKey.NoSlotSelected]
        : _localizer.Format(TextKey.SlotsSelected, SelectedCount, Slots.Count);

    public bool HasSelection => SelectedCount > 0;

    public bool CanSelectMore => SelectedCount < Slots.Count;

    public Command SelectAllCommand { get; }

    public Command ClearSelectionCommand { get; }

    public IReadOnlyList<Choice> TimeRanges { get; }

    /// <summary>True if there are values, even if the connection has been lost since then.</summary>
    public bool HasCharger => _monitor.State != ConnectionState.NotConnected;

    public bool IsConnected => _monitor.State == ConnectionState.Connected;

    internal SettingsWriter SettingsWriter { get; }

    internal PresetTracker PresetTracker { get; }

    private int SelectedCount => Slots.Count(slot => slot.IsSelected);

    #endregion

    #region Constructors

    internal MonitorViewModel(SettingsService settings, PresetService presets, Localizer localizer, ChargerMonitor monitor)
    {
        _settings = settings;
        _localizer = localizer;
        _monitor = monitor;
        var origin = new TimeOrigin();
        Slots =
        [
            .. Enumerable.Range(0, Mc3000Client.SlotCount)
                .Select(slot => new SlotViewModel(slot, localizer, settings.Current.TimeRange, new SlotHistory(origin))),
        ];

        // Registered first, because the other view models read the slots when they get the same event.
        monitor.ReadingReceived += (_, reading) => Slots[reading.Slot].Update(reading);
        ProgramControl = new ProgramControlViewModel(monitor, localizer, Slots);
        SettingsWriter = new SettingsWriter(monitor, ProgramControl);
        SlotSettings = new SlotSettingsViewModel(monitor, localizer, presets, Slots, ProgramControl, SettingsWriter);
        PresetTracker = new PresetTracker(monitor, presets, localizer, Slots, ProgramControl);
        SelectAllCommand = new Command(() => Select(Slots));
        ClearSelectionCommand = new Command(() => Select([]));
        TimeRanges = [.. Enum.GetValues<TimeRange>().Select(range => new Choice(
            () => localizer[range.Text],
            () => settings.Current.TimeRange == range,
            () => settings.Change(current => current with { TimeRange = range }))
        {
            GetNotRecommendedReason = range.Duration is null ? () => localizer[TextKey.TimeRangeAllHint] : null,
        })];
        SlotChart = new SlotChartViewModel(settings, localizer, this);
        OverviewChart = new OverviewChartViewModel(settings, localizer, this);

        settings.Changed += (_, _) => Refresh();
        localizer.LanguageChanged += (_, _) => Refresh();
        monitor.StateChanged += (_, _) => OnStateChanged();
        SlotSettings.HiddenChanged += (_, _) => RaiseAllChanged();

        foreach (var slot in Slots)
        {
            slot.SelectionChanged += (_, _) => RaiseAllChanged();
            slot.ChartRequested += (_, _) => SlotChart.Open(slot);
        }
    }

    #endregion

    #region Internal Methods

    /// <summary>Selects exactly these slots.</summary>
    internal void Select(IReadOnlyCollection<SlotViewModel> slots)
    {
        foreach (var slot in Slots)
        {
            slot.IsSelected = slots.Contains(slot);
        }
    }

    /// <summary>Goes back to the selection before the last click, including the changes that were not written yet.</summary>
    /// <param name="slot">The slot that the user has clicked.</param>
    internal void UndoClick(SlotViewModel slot) => SlotSettings.KeepChanges(() => slot.IsSelected = !slot.IsSelected);

    #endregion

    #region Private Methods

    private void OnStateChanged()
    {
        foreach (var slot in Slots)
        {
            slot.Interrupt();
        }

        RaiseAllChanged();
    }

    private void Refresh()
    {
        foreach (var slot in Slots)
        {
            slot.TimeRange = _settings.Current.TimeRange;
            slot.Refresh();
        }

        foreach (var range in TimeRanges)
        {
            range.Refresh();
        }

        RaiseAllChanged();
    }

    #endregion
}
