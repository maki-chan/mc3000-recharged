using System.Globalization;
using Mc3000Recharged.App.Charts;
using Mc3000Recharged.App.Enums;
using Mc3000Recharged.App.Extensions;
using Mc3000Recharged.App.Localization;
using Mc3000Recharged.App.Recordings;
using Mc3000Recharged.Core.Enums;

namespace Mc3000Recharged.App.ViewModels;

/// <summary>One recording in the list.</summary>
internal sealed class RecordingItem : ObservableObject
{
    #region Constants

    internal const string NoValue = "–";

    #endregion

    #region Fields

    private readonly RecordingsViewModel _page;
    private readonly Localizer _localizer;
    private readonly TimeZoneInfo _zone;

    #endregion

    #region Properties

    /// <summary>Everything important in one line, for screen readers.</summary>
    public string Name => $"{Started}, {Battery}, {_localizer.NameSlots([Recording.Slot])}, {Program}, {StatusText}";

    /// <summary>When it has started, in the time zone of this computer.</summary>
    public string Started => FormatTime(Recording.StartedAt);

    /// <summary>The name of the preset says more than the battery type.</summary>
    public string Battery => Recording.PresetName ?? BatteryType;

    public string BatteryType => Recording.BatteryType.DisplayName;

    public string Slot => (Recording.Slot + 1).ToString(Culture);

    public string Program => Recording.Settings is { } settings
        ? _localizer.DescribeProgram(settings)
        : _localizer.Format(Recording.BatteryType.GetProgram(Recording.Mode).Text, (int)Recording.Mode);

    public string RunTime => TimeTicks.Format(Recording.Duration.TotalSeconds, hasSeconds: true);

    public string Capacity => Recording.Result is { } step ? FormatCapacity(step) : NoValue;

    public RecordingStatus Status => Recording.End switch
    {
        RecordingEnd.None when !_page.IsConnected => RecordingStatus.Waiting,
        RecordingEnd.None => LatestStatus switch
        {
            SlotStatus.Charge => RecordingStatus.Charging,
            SlotStatus.Discharge => RecordingStatus.Discharging,
            _ => RecordingStatus.Resting,
        },
        RecordingEnd.Finished => RecordingStatus.Finished,
        RecordingEnd.Error => RecordingStatus.Error,
        RecordingEnd.ConnectionLost => RecordingStatus.ConnectionLost,
        _ => RecordingStatus.Stopped,
    };

    public string StatusText => Status switch
    {
        RecordingStatus.Waiting => _localizer[TextKey.RecordingWaiting],
        RecordingStatus.Finished => _localizer[TextKey.StatusFinished],
        RecordingStatus.Stopped => _localizer[TextKey.RecordingStopped],
        RecordingStatus.Error when Recording.Error is { } error => _localizer.Format(error.Text, (byte)error),
        RecordingStatus.Error => _localizer[TextKey.RecordingError],
        RecordingStatus.ConnectionLost => _localizer[TextKey.ConnectionLost],
        _ => LatestStatus is { } status ? _localizer.Format(status.Text, (byte)status) : _localizer[TextKey.StatusResting],
    };

    public bool IsKept
    {
        get => Recording.IsKept;
        set => _page.SetKept([this], value);
    }

    /// <summary>True if its curves are in the chart.</summary>
    public bool IsSelected
    {
        get => _page.Selected.Contains(this);
        set => _page.Select(this, value);
    }

    /// <summary>False if there are already as many others in the chart as possible.</summary>
    public bool CanSelect => IsSelected || _page.CanSelectMore;

    internal Recording Recording { get; private set; }

    /// <summary>Its place in the chart, which decides about its color. It stays the same while the recording is selected.</summary>
    internal int ChartIndex { get; set; }

    /// <summary>Null if it is not selected.</summary>
    internal RecordingCurves? Curves { get; set; }

    private CultureInfo Culture => _localizer.Culture;

    private SlotStatus? LatestStatus => Recording.Steps is [.., var step] ? step.Status : null;

    #endregion

    #region Constructors

    /// <param name="recording">The first known state.</param>
    /// <param name="page">Knows which recordings are selected.</param>
    /// <param name="localizer">Supplies the texts.</param>
    /// <param name="zone">The time zone of this computer.</param>
    internal RecordingItem(Recording recording, RecordingsViewModel page, Localizer localizer, TimeZoneInfo zone)
    {
        Recording = recording;
        _page = page;
        _localizer = localizer;
        _zone = zone;
    }

    #endregion

    #region Internal Methods

    internal void Update(Recording recording)
    {
        Recording = recording;
        Refresh();
    }

    internal void Refresh() => RaiseAllChanged();

    /// <summary>Returns a time with its date, for example "12/26/2026 6:04 PM".</summary>
    internal string FormatTime(DateTimeOffset time) => TimeZoneInfo.ConvertTime(time, _zone).ToString("g", Culture);

    /// <summary>Returns the start without the year, for example "Dec 26, 6:04 PM".</summary>
    internal string FormatShortStart(bool hasSeconds)
    {
        var time = TimeZoneInfo.ConvertTime(Recording.StartedAt, _zone);

        return $"{ChartClock.FormatDay(time.DateTime, Culture)}, {time.ToString(hasSeconds ? "T" : "t", Culture)}";
    }

    internal string FormatCapacity(RecordedStep step, bool hasUnit = true)
    {
        var capacity = step.CapacityMah.ToString("N0", Culture);

        return hasUnit ? $"{capacity} {Quantity.Capacity.GetUnit(Recording.TemperatureUnit)}" : capacity;
    }

    #endregion
}
