using Mc3000Recharged.App.Charts;
using Mc3000Recharged.App.Enums;
using Mc3000Recharged.App.Localization;
using Mc3000Recharged.App.Settings;

namespace Mc3000Recharged.App.ViewModels;

/// <summary>A large chart with its buttons. The derived classes decide which slots it shows.</summary>
internal abstract class ChartViewModel : ObservableObject
{
    #region Fields

    private readonly SettingsService _settings;
    private readonly Localizer _localizer;
    private readonly Func<AppSettings, Quantity> _getQuantities;
    private readonly Func<AppSettings, Quantity, AppSettings> _setQuantities;

    #endregion

    #region Properties

    public ChartModel Chart { get; }

    /// <summary>True if all curves of a slot have its color.</summary>
    public bool HasSlotColors => Chart.HasSlotColors;

    public IReadOnlyList<Choice> TimeRanges => Monitor.TimeRanges;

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

    public bool HasValues => Chart.HasValues;

    /// <summary>True if the user has zoomed or moved the chart.</summary>
    public bool CanResetView => !Chart.IsAutomatic;

    public Command ResetViewCommand { get; }

    protected MonitorViewModel Monitor { get; }

    #endregion

    #region Constructors

    /// <param name="settings">The settings of the app.</param>
    /// <param name="localizer">The current language.</param>
    /// <param name="monitor">The slots.</param>
    /// <param name="hasSlotColors">True if the chart can show several slots.</param>
    /// <param name="getQuantities">Returns the visible quantities of this chart from the settings.</param>
    /// <param name="setQuantities">Returns the settings with other visible quantities.</param>
    protected ChartViewModel(
        SettingsService settings,
        Localizer localizer,
        MonitorViewModel monitor,
        bool hasSlotColors,
        Func<AppSettings, Quantity> getQuantities,
        Func<AppSettings, Quantity, AppSettings> setQuantities)
    {
        _settings = settings;
        _localizer = localizer;
        _getQuantities = getQuantities;
        _setQuantities = setQuantities;
        Monitor = monitor;
        Chart = new ChartModel(CreateTexts()) { HasSlotColors = hasSlotColors };
        ResetViewCommand = new Command(Chart.Reset);
        ApplySettings();

        settings.Changed += (_, _) => ApplySettings();
        localizer.LanguageChanged += (_, _) => Chart.Texts = CreateTexts();
        Chart.Changed += (_, _) => RaiseAllChanged();
    }

    #endregion

    #region Private Methods

    private bool IsVisible(Quantity quantity) => _getQuantities(_settings.Current).HasFlag(quantity);

    private void Show(Quantity quantity, bool isVisible)
    {
        _settings.Change(current =>
        {
            var quantities = _getQuantities(current);

            return _setQuantities(current, isVisible ? quantities | quantity : quantities & ~quantity);
        });
    }

    private void ApplySettings()
    {
        Chart.Range = _settings.Current.TimeRange.Duration;
        Chart.Quantities = _getQuantities(_settings.Current);
    }

    private ChartTexts CreateTexts()
    {
        return new ChartTexts(
            _localizer.Culture,
            QuantityExtensions.Each.ToDictionary(quantity => quantity, quantity => _localizer[quantity.Text]),
            [.. Enumerable.Range(0, Monitor.Slots.Count).Select(slot => _localizer.NameSlots([slot]))],
            _localizer[TextKey.ThinnedOut]);
    }

    #endregion
}
