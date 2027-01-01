using Mc3000Recharged.App.Charts;
using Mc3000Recharged.App.Editing;
using Mc3000Recharged.App.Enums;
using Mc3000Recharged.App.Extensions;
using Mc3000Recharged.App.Localization;
using Mc3000Recharged.App.Recordings;
using Mc3000Recharged.Core.Enums;
using Mc3000Recharged.Core.Protocol;

namespace Mc3000Recharged.App.ViewModels;

/// <summary>The sidebar with the values of the selected recordings, either of a single one or next to each other.</summary>
internal sealed class RecordingDetailsViewModel : ObservableObject
{
    #region Constants

    public const int MaximumNoteLength = 2000;

    /// <summary>The settings of a recording are always shown as if they belonged to the first slot.</summary>
    private const int DraftSlot = 0;

    private const decimal MilliPerUnit = 1000;

    #endregion

    #region Fields

    private readonly RecordingsViewModel _page;
    private readonly Recorder _recorder;
    private readonly Localizer _localizer;
    private readonly SettingsDraft _draft = new();
    private readonly SettingField[] _fields;

    /// <summary>What the draft contains.</summary>
    private SlotSettings? _settings;

    #endregion

    #region Properties

    public bool IsComparison => Items.Count > 1;

    public bool IsSingle => !IsComparison;

    public string Title => IsComparison ? _localizer[TextKey.Comparison] : First?.Battery ?? "";

    public string? Subtitle => IsComparison ? null : First?.Started;

    /// <summary>The names of the recordings if there are several.</summary>
    public IReadOnlyList<RecordingColumn> Columns { get; private set; } = [];

    public IReadOnlyList<RecordingValue> Values { get; private set; } = [];

    /// <summary>The steps of a single recording. Empty if there is only one, because the values above already say everything about it.</summary>
    public IReadOnlyList<RecordingStepRow> Steps { get; private set; } = [];

    public bool HasSteps => Steps.Count > 0;

    public bool IsStartMissing => First is { Recording.IsStartMissing: true } && IsSingle;

    /// <summary>The settings of the slot during a single recording, beginning with the important ones.</summary>
    public IReadOnlyList<RecordingValue> Settings { get; private set; } = [];

    public bool HasSettings => Settings.Count > 0;

    public bool AreSettingsOpen
    {
        get;
        set => Set(ref field, value);
    }

    /// <summary>The note that all selected recordings have. Changing it replaces the notes of all of them.</summary>
    public string Note
    {
        get => HasSameNote ? First?.Recording.Note ?? "" : "";
        set
        {
            // A text box can report null for an empty text, and also reports that it shows the note of another recording.
            var note = (string?)value ?? "";

            if (note != Note)
            {
                _recorder.SetNote(Items.Select(item => item.Recording.Id), note);
            }
        }
    }

    public string NotePlaceholder => _localizer[HasSameNote ? TextKey.NotePlaceholder : TextKey.NotesDiffer];

    /// <summary>Null for a single recording.</summary>
    public string? NoteScope => Items.Count switch
    {
        <= 1 => null,
        2 => _localizer[TextKey.NoteForBoth],
        var count => _localizer.Format(TextKey.NoteForAll, count),
    };

    public bool IsNoteReadOnly => !_recorder.CanChange;

    private IReadOnlyList<RecordingItem> Items => _page.Selected;

    private RecordingItem? First => Items.FirstOrDefault();

    private bool HasSameNote => Items.DistinctBy(item => item.Recording.Note).Count() <= 1;

    #endregion

    #region Constructors

    internal RecordingDetailsViewModel(RecordingsViewModel page, Recorder recorder, Localizer localizer)
    {
        _page = page;
        _recorder = recorder;
        _localizer = localizer;
        _fields = [.. Enum.GetValues<SlotSetting>().Where(setting => setting != SlotSetting.BatteryType).Select(CreateField)];
    }

    #endregion

    #region Internal Methods

    /// <summary>Called if other recordings are selected, or if one of them or the language has changed.</summary>
    internal void Refresh()
    {
        // Only what has changed, because a running recording calls this with every reading.
        var columns = IsComparison ? CreateColumns() : [];

        if (!columns.SequenceEqual(Columns))
        {
            Columns = columns;

            // The column below the mouse can be another one now, or none at all.
            Highlight(null);
        }

        Values = Keep(Values, [.. CreateValues()]);
        var steps = First is { Recording.Steps.Count: > 1 } item && IsSingle ? CreateSteps(item) : [];
        Steps = steps.SequenceEqual(Steps) ? Steps : steps;
        Settings = Keep(Settings, CreateSettings());
        RaiseAllChanged();
    }

    /// <summary>Lets the curves of one recording stand out in the chart. They are also in front of all others then.</summary>
    /// <param name="column">Its column, or null for none.</param>
    internal void Highlight(RecordingColumn? column)
    {
        _page.Chart.Chart.Highlight = column is { ChartIndex: var index } ? new ChartHighlight(index, null) : null;
    }

    #endregion

    #region Private Methods

    private static IReadOnlyList<RecordingValue> Keep(IReadOnlyList<RecordingValue> old, IReadOnlyList<RecordingValue> current)
    {
        return old.Count == current.Count && old.Zip(current, (first, second) => first.IsSame(second)).All(isSame => isSame) ? old : current;
    }

    private SettingField CreateField(SlotSetting setting)
    {
        return setting is SlotSetting.Mode or SlotSetting.CycleMode or SlotSetting.TrickleTime
            ? new ChoiceField(setting, _draft, _localizer, canEdit: false, () => { })
            : new NumberField(setting, _draft, _localizer, canEdit: false, () => { });
    }

    private RecordingColumn[] CreateColumns()
    {
        // The columns are narrow, so the start always has its own line.
        var names = RecordingChartViewModel.CreateNames(Items, _localizer);

        return [.. Items.Select(item => new RecordingColumn(names[item.ChartIndex].Replace(RecordingChartViewModel.NameSeparator, Environment.NewLine), item.ChartIndex))];
    }

    private IEnumerable<RecordingValue> CreateValues()
    {
        if (First is not { } first)
        {
            yield break;
        }

        if (IsSingle)
        {
            yield return new RecordingValue(_localizer[TextKey.RecordingStatus], [first.StatusText]);

            if (!first.Recording.IsUnfinished)
            {
                yield return new RecordingValue(_localizer[TextKey.RecordingEnded], [first.FormatTime(first.Recording.LastReadingAt)]);
            }

            yield return new RecordingValue(_localizer[TextKey.BatteryType], [first.BatteryType]);
            yield return new RecordingValue(_localizer[TextKey.Program], [first.Program]);
        }

        yield return CreateValue(TextKey.SlotColumn, "", item => item.Slot);
        yield return CreateValue(TextKey.RunTime, "h", item => item.RunTime);
        yield return CreateValue(TextKey.Capacity, "mAh", item => item.Recording.Result is { } step ? item.FormatCapacity(step, hasUnit: false) : null);
        yield return CreateValue(TextKey.Energy, "Wh", item => Format(item.Recording.Result?.EnergyMwh / MilliPerUnit, "F2"));
        yield return CreateValue(TextKey.Resistance, "mΩ", item => Format(item.Recording.ResistanceMilliohm, "N0"));
        yield return CreateValue(TextKey.MaximumTemperature, _page.TemperatureUnit.Symbol, item => Format(ConvertTemperature(item.Recording), "F1"));
    }

    /// <summary>A single value has its unit behind it. With several ones, the unit is behind the name to save space.</summary>
    private RecordingValue CreateValue(TextKey label, string unit, Func<RecordingItem, string?> getText)
    {
        var name = IsComparison && unit.Length > 0 ? $"{_localizer[label]}, {unit}" : _localizer[label];

        return new RecordingValue(
            name,
            [
                .. Items.Select(getText).Select(text => text switch
                {
                    null => RecordingItem.NoValue,
                    _ => IsComparison ? text : $"{text} {unit}".TrimEnd(),
                }),
            ]);
    }

    private decimal? ConvertTemperature(Recording recording)
    {
        return recording.MaximumTemperatureC is { } celsius ? _page.TemperatureUnit.FromCelsius(celsius) : null;
    }

    private string? Format(decimal? value, string format) => value?.ToString(format, _localizer.Culture);

    private RecordingStepRow[] CreateSteps(RecordingItem item)
    {
        const double milliPerSecond = 1000;
        var steps = item.Recording.Steps;
        var ends = steps.Skip(1).Select(step => step.StartMs).Append((long)item.Recording.Duration.TotalMilliseconds);
        var hasCycles = steps.DistinctBy(step => step.Cycle).Count() > 1;

        return [.. steps.Zip(ends, CreateStep)];

        RecordingStepRow CreateStep(RecordedStep step, long endMs)
        {
            var name = _localizer.Format(step.Status.Text, (byte)step.Status);

            return new RecordingStepRow(
                hasCycles ? _localizer.Format(TextKey.StepOfCycle, name, step.Cycle) : name,
                TimeTicks.Format((endMs - step.StartMs) / milliPerSecond, hasSeconds: true),
                step.Status is SlotStatus.Charge or SlotStatus.Discharge ? item.FormatCapacity(step) : null);
        }
    }

    private IReadOnlyList<RecordingValue> CreateSettings()
    {
        var settings = IsSingle ? First?.Recording.Settings?.ConvertTo(_page.TemperatureUnit) : null;

        if (settings != _settings)
        {
            _settings = settings;
            _draft.Load(settings is null ? new Dictionary<int, SlotSettings>() : new Dictionary<int, SlotSettings> { [DraftSlot] = settings });
        }

        return settings is null
            ? []
            : [.. _fields.OrderByDescending(field => field.IsImportant).Select(field => new RecordingValue(field.Label, [field.ReadOnlyText]))];
    }

    #endregion
}
