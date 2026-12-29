using Mc3000Recharged.App.Charts;
using Mc3000Recharged.App.Enums;
using Mc3000Recharged.App.Localization;
using Mc3000Recharged.App.Settings;

namespace Mc3000Recharged.App.ViewModels;

/// <summary>The page with all curves of one slot.</summary>
internal sealed class SlotChartViewModel : ObservableObject
{
    #region Fields

    private readonly SettingsService _settings;
    private readonly Localizer _localizer;
    private readonly MonitorViewModel _monitor;

    #endregion

    #region Properties

    /// <summary>The slot whose values are visible. It stays the same while the page is closed.</summary>
    public SlotViewModel Slot { get; private set; }

    public bool IsOpen { get; private set; }

    /// <summary>One entry for each slot.</summary>
    public IReadOnlyList<Choice> Slots { get; }

    public ChartModel Chart { get; }

    public IReadOnlyList<Choice> TimeRanges => _monitor.TimeRanges;

    public string TimeRangeText => _localizer[_settings.Current.TimeRange.Text];

    public bool IsVoltageVisible
    {
        get => IsVisible(Quantity.Voltage);
        set => Show(Quantity.Voltage, value);
    }

    public bool IsCurrentVisible
    {
        get => IsVisible(Quantity.Current);
        set => Show(Quantity.Current, value);
    }

    public bool IsCapacityVisible
    {
        get => IsVisible(Quantity.Capacity);
        set => Show(Quantity.Capacity, value);
    }

    public bool IsTemperatureVisible
    {
        get => IsVisible(Quantity.Temperature);
        set => Show(Quantity.Temperature, value);
    }

    /// <summary>True if the chart follows the latest readings. The user can hold it without losing any.</summary>
    public bool IsLive
    {
        get => Chart.IsLive;
        set => Chart.IsLive = value;
    }

    public bool HasValues => Slot.Readings.HasValues;

    /// <summary>True if the user has zoomed or moved the chart.</summary>
    public bool CanResetView => !Chart.IsAutomatic;

    /// <summary>False if the values are no longer updated.</summary>
    public bool IsConnected => _monitor.IsConnected;

    /// <summary>False if the sidebar already shows this slot, and only this one.</summary>
    public bool CanEditSettings => _monitor.Slots.Any(slot => slot.IsSelected != (slot == Slot));

    public Command CloseCommand { get; }

    public Command EditSettingsCommand { get; }

    public Command ResetViewCommand { get; }

    #endregion

    #region Constructors

    internal SlotChartViewModel(SettingsService settings, Localizer localizer, MonitorViewModel monitor)
    {
        _settings = settings;
        _localizer = localizer;
        _monitor = monitor;
        Slot = monitor.Slots[0];
        Slots = [.. monitor.Slots.Select(slot => new Choice(() => slot.Name, () => Slot == slot, () => Open(slot)))];
        Chart = new ChartModel(CreateTexts()) { History = Slot.Readings };
        ApplySettings();
        CloseCommand = new Command(Close);
        EditSettingsCommand = new Command(() => _monitor.Select([Slot]));
        ResetViewCommand = new Command(Chart.Reset);

        settings.Changed += (_, _) => ApplySettings();
        localizer.LanguageChanged += (_, _) => Chart.Texts = CreateTexts();
        Chart.Changed += (_, _) => RaiseAllChanged();

        // Also raised if the connection or the selection changes.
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
        Chart.History = slot.Readings;
        Refresh();
    }

    #endregion

    #region Private Methods

    private void Close()
    {
        IsOpen = false;
        RaiseAllChanged();
    }

    private bool IsVisible(Quantity quantity) => _settings.Current.Quantities.HasFlag(quantity);

    private void Show(Quantity quantity, bool isVisible)
    {
        _settings.Change(current => current with
        {
            Quantities = isVisible ? current.Quantities | quantity : current.Quantities & ~quantity,
        });
    }

    private void ApplySettings()
    {
        Chart.Range = _settings.Current.TimeRange.Duration;
        Chart.Quantities = _settings.Current.Quantities;
    }

    private ChartTexts CreateTexts()
    {
        return new ChartTexts(
            _localizer.Culture,
            QuantityExtensions.Each.ToDictionary(quantity => quantity, quantity => _localizer[quantity.Text]),
            _localizer[TextKey.ThinnedOut]);
    }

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
