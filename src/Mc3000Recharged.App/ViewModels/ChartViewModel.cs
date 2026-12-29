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
    private readonly Func<AppSettings, ChartOptions> _getOptions;
    private readonly Func<AppSettings, ChartOptions, AppSettings> _setOptions;

    #endregion

    #region Properties

    public ChartModel Chart { get; }

    /// <summary>True if all curves of a slot have its color.</summary>
    public bool HasSlotColors => Chart.HasSlotColors;

    /// <summary>True if each slot can have its own field.</summary>
    public bool CanStackBySlot => Chart.IsForSeveralSlots;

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

    /// <summary>True if all curves share one field. Never set to false, because it is one of several radio buttons.</summary>
    public bool IsMixed
    {
        get => Chart.Layout == ChartLayout.Mixed;
        set => Arrange(ChartLayout.Mixed, value);
    }

    /// <summary>True if each slot has its own field. Never set to false, because it is one of several radio buttons.</summary>
    public bool IsStackedBySlot
    {
        get => Chart.Layout == ChartLayout.BySlot;
        set => Arrange(ChartLayout.BySlot, value);
    }

    /// <summary>True if each quantity has its own field. Never set to false, because it is one of several radio buttons.</summary>
    public bool IsStackedByQuantity
    {
        get => Chart.Layout == ChartLayout.ByQuantity;
        set => Arrange(ChartLayout.ByQuantity, value);
    }

    /// <summary>The height that the chart needs at least, or 0 if it can have any.</summary>
    public virtual double MinimumHeight => 0;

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
    /// <param name="isForSeveralSlots">True if the chart can show several slots.</param>
    /// <param name="getOptions">Returns the part of the settings that belongs to this chart.</param>
    /// <param name="setOptions">Returns the settings with another part for this chart.</param>
    protected ChartViewModel(
        SettingsService settings,
        Localizer localizer,
        MonitorViewModel monitor,
        bool isForSeveralSlots,
        Func<AppSettings, ChartOptions> getOptions,
        Func<AppSettings, ChartOptions, AppSettings> setOptions)
    {
        _settings = settings;
        _localizer = localizer;
        _getOptions = getOptions;
        _setOptions = setOptions;
        Monitor = monitor;
        Chart = new ChartModel(CreateTexts()) { IsForSeveralSlots = isForSeveralSlots };
        ResetViewCommand = new Command(Chart.Reset);
        ApplySettings();

        settings.Changed += (_, _) => ApplySettings();
        localizer.LanguageChanged += (_, _) => Chart.Texts = CreateTexts();
        Chart.Changed += (_, _) => RaiseAllChanged();
    }

    #endregion

    #region Private Methods

    private bool IsVisible(Quantity quantity) => _getOptions(_settings.Current).Quantities.HasFlag(quantity);

    private void Show(Quantity quantity, bool isVisible)
    {
        Change(options => options with { Quantities = isVisible ? options.Quantities | quantity : options.Quantities & ~quantity });
    }

    /// <summary>Does nothing for the radio button that is no longer checked.</summary>
    private void Arrange(ChartLayout layout, bool isChecked)
    {
        if (isChecked)
        {
            Change(options => options with { Layout = layout });
        }
    }

    private void Change(Func<ChartOptions, ChartOptions> change)
    {
        _settings.Change(current => _setOptions(current, change(_getOptions(current))));
    }

    private void ApplySettings()
    {
        Chart.Range = _settings.Current.TimeRange.Duration;
        var options = _getOptions(_settings.Current);
        Chart.Quantities = options.Quantities;
        Chart.Layout = options.Layout;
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
