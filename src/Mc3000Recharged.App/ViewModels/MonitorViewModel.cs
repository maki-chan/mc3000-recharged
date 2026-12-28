using Mc3000Recharged.App.Connection;
using Mc3000Recharged.App.Enums;
using Mc3000Recharged.App.Localization;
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

    public string SelectionText => SelectedCount == 0
        ? _localizer[TextKey.NoSlotSelected]
        : _localizer.Format(TextKey.SlotsSelected, SelectedCount, Slots.Count);

    public bool HasSelection => SelectedCount > 0;

    public bool CanSelectMore => SelectedCount < Slots.Count;

    public Command SelectAllCommand { get; }

    public Command ClearSelectionCommand { get; }

    public IReadOnlyList<Choice> TimeRanges { get; }

    public Choice? SelectedTimeRange
    {
        get => TimeRanges.FirstOrDefault(choice => choice.IsSelected);
        set => value?.IsSelected = true;
    }

    /// <summary>True if there are values, even if the connection has been lost since then.</summary>
    public bool HasCharger => _monitor.State != ConnectionState.NotConnected;

    public bool IsConnected => _monitor.State == ConnectionState.Connected;

    private int SelectedCount => Slots.Count(slot => slot.IsSelected);

    #endregion

    #region Constructors

    internal MonitorViewModel(SettingsService settings, Localizer localizer, ChargerMonitor monitor)
    {
        _settings = settings;
        _localizer = localizer;
        _monitor = monitor;
        Slots = [.. Enumerable.Range(0, Mc3000Client.SlotCount).Select(slot => new SlotViewModel(slot, localizer, settings.Current.TimeRange))];

        // Registered first, because the other view models read the slots when they get the same event.
        monitor.ReadingReceived += (_, reading) => Slots[reading.Slot].Update(reading);
        ProgramControl = new ProgramControlViewModel(monitor, localizer, Slots);
        SlotSettings = new SlotSettingsViewModel(monitor, localizer, Slots, ProgramControl);
        SelectAllCommand = new Command(() => Select(Slots));
        ClearSelectionCommand = new Command(() => Select([]));
        TimeRanges = [.. Enum.GetValues<TimeRange>().Select(range => new Choice(
            () => localizer[range.Text],
            () => settings.Current.TimeRange == range,
            () => settings.Change(current => current with { TimeRange = range })))];

        settings.Changed += (_, _) => Refresh();
        localizer.LanguageChanged += (_, _) => Refresh();
        monitor.StateChanged += (_, _) => OnStateChanged();

        foreach (var slot in Slots)
        {
            slot.SelectionChanged += (_, _) => RaiseAllChanged();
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
