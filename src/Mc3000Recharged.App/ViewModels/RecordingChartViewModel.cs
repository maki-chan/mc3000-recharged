using Mc3000Recharged.App.Charts;
using Mc3000Recharged.App.Enums;
using Mc3000Recharged.App.Localization;
using Mc3000Recharged.App.Settings;

namespace Mc3000Recharged.App.ViewModels;

/// <summary>
/// The chart with the selected recordings. One of them looks like a single slot. Several ones all begin at 0, so that they can be
/// compared, and each of them has its own color.
/// </summary>
internal sealed class RecordingChartViewModel : ChartViewModel
{
    #region Constants

    /// <summary>Between the slot and the start.</summary>
    internal const string NameSeparator = " · ";

    #endregion

    #region Fields

    private readonly Localizer _localizer;
    private readonly Func<IReadOnlyList<RecordingItem>> _getItems;
    private readonly TimeZoneInfo _zone;

    #endregion

    #region Properties

    public override string StackedBySlotText => _localizer[TextKey.StackedByRecording];

    public override string EmptyText
    {
        get
        {
            var curves = _getItems().Select(item => item.Curves).ToArray();

            if (curves.Any(item => item is { HasFailed: true }))
            {
                return _localizer[TextKey.RecordingNotRead];
            }

            return _localizer[curves.Any(item => item is { History: null }) ? TextKey.LoadingRecording : TextKey.NoValuesYet];
        }
    }

    #endregion

    #region Constructors

    /// <param name="settings">The settings of the app.</param>
    /// <param name="localizer">The current language.</param>
    /// <param name="getItems">Returns the selected recordings.</param>
    /// <param name="zone">The time zone of this computer.</param>
    internal RecordingChartViewModel(SettingsService settings, Localizer localizer, Func<IReadOnlyList<RecordingItem>> getItems, TimeZoneInfo zone)
        : base(
            settings,
            localizer,
            isForSeveralSlots: false,
            current => getItems().Count > 1 ? current.ComparisonChart : current.RecordingChart,
            (current, options) => getItems().Count > 1 ? current with { ComparisonChart = options } : current with { RecordingChart = options },
            hasTimeRange: false,
            () => CreateNames(getItems(), localizer))
    {
        _localizer = localizer;
        _getItems = getItems;
        _zone = zone;
    }

    #endregion

    #region Internal Methods

    /// <summary>Returns the names of the recordings by their place in the chart. If several of them have the same slot, they also need their start.</summary>
    internal static IReadOnlyList<string> CreateNames(IReadOnlyList<RecordingItem> items, Localizer localizer)
    {
        var names = new string[RecordingsViewModel.MaximumSelected];
        Array.Fill(names, "");

        foreach (var group in items.GroupBy(item => item.Recording.Slot))
        {
            var slot = localizer.NameSlots([group.Key]);

            // A slot can be started again within the same minute.
            var hasSeconds = group.DistinctBy(item => item.FormatShortStart(hasSeconds: false)).Count() < group.Count();

            foreach (var item in group)
            {
                names[item.ChartIndex] = group.Count() > 1 ? $"{slot}{NameSeparator}{item.FormatShortStart(hasSeconds)}" : slot;
            }
        }

        return names;
    }

    /// <summary>Called if other recordings are selected, or if one of them was loaded.</summary>
    internal void Update()
    {
        var items = _getItems();
        var slots = items
            .OrderBy(item => item.ChartIndex)
            .Select(item => item.Curves?.History is { } history ? new ChartSlot(item.ChartIndex, history) : null)
            .OfType<ChartSlot>()
            .ToArray();

        // Zooming in and then adding another recording must not change the view.
        var keepsView = slots.Intersect(Chart.Slots).Any();
        Chart.IsForSeveralSlots = items.Count > 1;
        ApplySettings();
        RefreshTexts();
        Clock = items is [{ Recording.StartedAt: var start }] ? new ChartClock(start, _zone) : null;
        Chart.Show(slots, keepsView);
    }

    #endregion
}
