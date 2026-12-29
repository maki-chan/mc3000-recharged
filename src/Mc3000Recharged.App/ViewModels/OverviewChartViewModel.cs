using Mc3000Recharged.App.Charts;
using Mc3000Recharged.App.Localization;
using Mc3000Recharged.App.Settings;

namespace Mc3000Recharged.App.ViewModels;

/// <summary>
/// The chart below the cards, which shows the selected slots together, or all of them if none is selected. It can be enlarged. Then
/// the cards are smaller, and the sidebar is only open if the user asks for it.
/// </summary>
internal sealed class OverviewChartViewModel : ChartViewModel
{
    #region Properties

    public bool IsEnlarged { get; private set; }

    /// <summary>True if slots are selected, but the sidebar is hidden to leave more room for the chart.</summary>
    public bool CanEditSettings => Monitor.HasSelection && Monitor.SlotSettings.IsHidden;

    /// <summary>With less, the page can be scrolled.</summary>
    public override double MinimumHeight => Chart.MinimumHeight;

    public Command EnlargeCommand { get; }

    public Command CloseCommand { get; }

    public Command EditSettingsCommand { get; }

    #endregion

    #region Constructors

    internal OverviewChartViewModel(SettingsService settings, Localizer localizer, MonitorViewModel monitor)
        : base(
            settings,
            localizer,
            monitor,
            isForSeveralSlots: true,
            current => current.OverviewChart,
            (current, options) => current with { OverviewChart = options })
    {
        EnlargeCommand = new Command(() => Enlarge(true));
        CloseCommand = new Command(() => Enlarge(false));
        EditSettingsCommand = new Command(() => monitor.SlotSettings.IsHidden = false);
        ShowSlots();

        // Also raised if the selection or the sidebar changes.
        monitor.PropertyChanged += (_, _) => RaiseAllChanged();

        foreach (var slot in monitor.Slots)
        {
            slot.SelectionChanged += (_, _) => ShowSlots();
            slot.PointedAtChanged += (_, _) => Highlight();
        }
    }

    #endregion

    #region Private Methods

    private void Enlarge(bool isEnlarged)
    {
        IsEnlarged = isEnlarged;
        Monitor.SlotSettings.KeepsSelection = isEnlarged;
        Monitor.SlotSettings.IsHidden = isEnlarged;
        RaiseAllChanged();
    }

    private void ShowSlots()
    {
        var slots = Monitor.Slots.Where(slot => slot.IsSelected || !Monitor.HasSelection);
        Chart.Show([.. slots.Select(slot => slot.ChartSlot)], keepsView: true);
    }

    private void Highlight()
    {
        Chart.Highlight = Monitor.Slots.FirstOrDefault(slot => slot.IsPointedAt) is { ChartSlot.Index: var index } ? new ChartHighlight(index, null) : null;
    }

    #endregion
}
