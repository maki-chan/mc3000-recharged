using Mc3000Recharged.App.Localization;
using Mc3000Recharged.App.Settings;

namespace Mc3000Recharged.App.ViewModels;

/// <summary>The page with all curves of one slot.</summary>
internal sealed class SlotChartViewModel : ChartViewModel
{
    #region Fields

    private readonly MonitorViewModel _monitor;

    #endregion

    #region Properties

    public override IReadOnlyList<Choice> TimeRanges => _monitor.TimeRanges;

    /// <summary>The slot whose values are visible. It stays the same while the page is closed.</summary>
    public SlotViewModel Slot { get; private set; }

    public bool IsOpen { get; private set; }

    /// <summary>One entry for each slot.</summary>
    public IReadOnlyList<Choice> Slots { get; }

    /// <summary>False if the values are no longer updated.</summary>
    public bool IsConnected => _monitor.IsConnected;

    /// <summary>False if the sidebar already shows this slot, and only this one.</summary>
    public bool CanEditSettings => !_monitor.SlotSettings.IsOpen || _monitor.Slots.Any(slot => slot.IsSelected != (slot == Slot));

    public Command CloseCommand { get; }

    public Command EditSettingsCommand { get; }

    #endregion

    #region Constructors

    internal SlotChartViewModel(SettingsService settings, Localizer localizer, MonitorViewModel monitor)
        : base(
            settings,
            localizer,
            isForSeveralSlots: false,
            current => current.SlotChart,
            (current, options) => current with { SlotChart = options })
    {
        _monitor = monitor;
        Slot = monitor.Slots[0];
        Slots = [.. monitor.Slots.Select(slot => new Choice(() => slot.Name, () => Slot == slot, () => Open(slot)))];
        ShowSlot();
        CloseCommand = new Command(Close);
        EditSettingsCommand = new Command(EditSettings);

        // Also raised if the connection, the selection or the sidebar changes.
        monitor.PropertyChanged += (_, _) => Refresh();
    }

    #endregion

    #region Internal Methods

    /// <summary>Shows the curves of another slot, or opens the page.</summary>
    internal void Open(SlotViewModel slot)
    {
        if (!IsOpen)
        {
            Chart.IsLive = true;
        }

        Slot = slot;
        IsOpen = true;
        ShowSlot();
        Refresh();
    }

    #endregion

    #region Private Methods

    private void Close()
    {
        IsOpen = false;
        RaiseAllChanged();
    }

    private void EditSettings()
    {
        _monitor.Select([Slot]);
        _monitor.SlotSettings.IsHidden = false;
    }

    /// <summary>Another slot is always shown from the beginning.</summary>
    private void ShowSlot() => Chart.Show([Slot.ChartSlot], keepsView: false);

    private void Refresh()
    {
        foreach (var slot in Slots)
        {
            slot.Refresh();
        }

        RaiseAllChanged();
    }

    #endregion
}
