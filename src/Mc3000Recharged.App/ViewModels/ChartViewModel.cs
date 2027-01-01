using Mc3000Recharged.App.Charts;
using Mc3000Recharged.App.Enums;
using Mc3000Recharged.App.Localization;
using Mc3000Recharged.App.Settings;
using Mc3000Recharged.Core.Client;

namespace Mc3000Recharged.App.ViewModels;

/// <summary>A large chart with its buttons. The derived classes decide which slots or recordings it shows.</summary>
internal abstract class ChartViewModel : ObservableObject
{
    #region Fields

    private readonly SettingsService _settings;
    private readonly Localizer _localizer;
    private readonly Func<AppSettings, ChartOptions> _getOptions;
    private readonly Func<AppSettings, ChartOptions, AppSettings> _setOptions;
    private readonly Func<IReadOnlyList<string>>? _createNames;

    /// <summary>What the user has chosen. It stays the same while the chart cannot show the time of day.</summary>
    private bool _wantsTimeOfDay;

    #endregion

    #region Properties

    public ChartModel Chart { get; }

    /// <summary>True if all curves of a slot have its color.</summary>
    public bool HasSlotColors => Chart.HasSlotColors;

    /// <summary>True if each slot can have its own field.</summary>
    public bool CanStackBySlot => Chart.IsForSeveralSlots;

    /// <summary>Names the button that gives each slot its own field.</summary>
    public virtual string StackedBySlotText => _localizer[TextKey.StackedBySlot];

    /// <summary>False if the chart shows everything at first instead of the time range from the settings.</summary>
    public bool HasTimeRange { get; }

    /// <summary>The same for all charts. Empty if this one has none.</summary>
    public virtual IReadOnlyList<Choice> TimeRanges => [];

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

    /// <summary>Why there are no curves.</summary>
    public virtual string EmptyText => _localizer[TextKey.NoValuesYet];

    /// <summary>True if the user can choose between the time since the start and the time of day.</summary>
    public bool CanShowTimeOfDay => Clock is not null;

    public bool IsTimeOfDayVisible
    {
        get => Chart.Clock is not null;
        set
        {
            _wantsTimeOfDay = value;
            ApplyClock();
        }
    }

    /// <summary>Explains the time axis.</summary>
    public string TimeHint => _localizer[IsTimeOfDayVisible ? TextKey.AxisTimeOfDayHint : TextKey.AxisTimeHint];

    /// <summary>True if the user has zoomed or moved the chart.</summary>
    public bool CanResetView => !Chart.IsAutomatic;

    public Command ResetViewCommand { get; }

    /// <summary>Knows the time of day. Null if the chart cannot show it, because its curves did not start at the same time.</summary>
    protected ChartClock? Clock
    {
        get;
        set
        {
            field = value;
            ApplyClock();
        }
    }

    #endregion

    #region Constructors

    /// <param name="settings">The settings of the app.</param>
    /// <param name="localizer">The current language.</param>
    /// <param name="isForSeveralSlots">True if the chart can show several slots.</param>
    /// <param name="getOptions">Returns the part of the settings that belongs to this chart.</param>
    /// <param name="setOptions">Returns the settings with another part for this chart.</param>
    /// <param name="hasTimeRange">True if the chart follows new readings and shows the time range from the settings.</param>
    /// <param name="createNames">Returns the names of the curves in the current language, by their index. Null for those of the slots.</param>
    protected ChartViewModel(
        SettingsService settings,
        Localizer localizer,
        bool isForSeveralSlots,
        Func<AppSettings, ChartOptions> getOptions,
        Func<AppSettings, ChartOptions, AppSettings> setOptions,
        bool hasTimeRange = true,
        Func<IReadOnlyList<string>>? createNames = null)
    {
        _settings = settings;
        _localizer = localizer;
        _getOptions = getOptions;
        _setOptions = setOptions;
        _createNames = createNames;
        HasTimeRange = hasTimeRange;
        Chart = new ChartModel(CreateTexts()) { IsForSeveralSlots = isForSeveralSlots, KeepsSlotNames = !hasTimeRange };
        ResetViewCommand = new Command(Chart.Reset);
        ApplySettings();

        settings.Changed += (_, _) => ApplySettings();
        localizer.LanguageChanged += (_, _) => RefreshTexts();
        Chart.Changed += (_, _) => RaiseAllChanged();
    }

    #endregion

    #region Protected Methods

    /// <summary>Has to be called if the names have changed.</summary>
    protected void RefreshTexts() => Chart.Texts = CreateTexts();

    /// <summary>Has to be called if another part of the settings belongs to the chart now.</summary>
    protected void ApplySettings()
    {
        Chart.Range = HasTimeRange ? _settings.Current.TimeRange.Duration : null;
        var options = _getOptions(_settings.Current);
        Chart.Quantities = options.Quantities;
        Chart.Layout = options.Layout;
    }

    #endregion

    #region Private Methods

    private void ApplyClock() => Chart.Clock = _wantsTimeOfDay ? Clock : null;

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

    private ChartTexts CreateTexts()
    {
        return new ChartTexts(
            _localizer.Culture,
            QuantityExtensions.Each.ToDictionary(quantity => quantity, quantity => _localizer[quantity.Text]),
            _createNames?.Invoke() ?? [.. Enumerable.Range(0, Mc3000Client.SlotCount).Select(slot => _localizer.NameSlots([slot]))],
            _localizer[TextKey.ThinnedOut]);
    }

    #endregion
}
