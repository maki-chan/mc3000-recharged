using System.Collections.ObjectModel;
using Mc3000Recharged.App.Connection;
using Mc3000Recharged.App.Enums;
using Mc3000Recharged.App.Extensions;
using Mc3000Recharged.App.Localization;
using Mc3000Recharged.App.Recordings;
using Mc3000Recharged.App.Settings;
using Mc3000Recharged.Core.Enums;

namespace Mc3000Recharged.App.ViewModels;

/// <summary>The page with all recordings. It never changes anything in the charger.</summary>
internal sealed class RecordingsViewModel : ObservableObject
{
    #region Constants

    /// <summary>As many as there are colors. More curves could hardly be told apart.</summary>
    internal const int MaximumSelected = 4;

    #endregion

    #region Fields

    private readonly Recorder _recorder;
    private readonly Localizer _localizer;
    private readonly ChargerMonitor _monitor;
    private readonly IReadOnlyList<SlotViewModel> _slots;
    private readonly TimeZoneInfo _zone;
    private readonly Dictionary<long, RecordingItem> _items = [];
    private List<RecordingItem> _selected = [];

    /// <summary>True for a moment while the list changes. What it then reports as selected does not come from the user.</summary>
    private bool _isListChanging;

    private bool _isDeleteRequested;
    private bool _isDeleting;
    private bool _hasDeleteFailed;

    #endregion

    #region Events

    /// <summary>Raised if the list has to show the selection again.</summary>
    internal event EventHandler? SelectionChanged;

    #endregion

    #region Properties

    /// <summary>Running recordings come first, then the latest ones.</summary>
    public ObservableCollection<RecordingItem> Items { get; } = [];

    /// <summary>The recordings in the chart, in the order of their colors.</summary>
    public IReadOnlyList<RecordingItem> Selected => _selected;

    public bool HasSelection => _selected.Count > 0;

    public bool IsNothingSelected => !HasSelection && !IsEmpty;

    public bool IsEmpty => Items.Count == 0;

    /// <summary>Without the file, nobody knows whether there are any. The bar below the header says why it is not open.</summary>
    public string EmptyTitle => _localizer[_recorder.IsLoaded ? TextKey.NoRecordings : TextKey.RecordingsNotOpen];

    public string? EmptyMessage => _recorder.IsLoaded ? _localizer[TextKey.NoRecordingsHint] : null;

    public string SelectionText => _localizer.Format(
        CanSelectMore ? TextKey.RecordingsSelected : TextKey.MaximumRecordingsSelected, _selected.Count, Items.Count);

    /// <summary>True if all selected recordings are protected.</summary>
    public bool IsKept
    {
        get => HasSelection && _selected.All(item => item.IsKept);
        set => SetKept(_selected, value);
    }

    public bool CanKeep => HasSelection && _recorder.CanChange;

    public bool CanDelete => HasSelection && _recorder.CanChange && _selected.All(item => !item.Recording.IsUnfinished);

    /// <summary>Why the selected recordings cannot be deleted. Null if they can.</summary>
    public string? DeleteExplanation => _selected.Any(item => item.Recording.IsUnfinished) ? _localizer[TextKey.RunningNotDeletable] : null;

    /// <summary>True while the user has to confirm that the recordings are deleted.</summary>
    public bool IsDeleteWarningVisible => _isDeleteRequested && CanDelete;

    public string DeleteQuestion => _selected is [var item]
        ? _localizer.Format(TextKey.DeleteRecordingQuestion, item.Battery, item.Started)
        : _localizer.Format(TextKey.DeleteRecordingsQuestion, _selected.Count);

    public string DeleteWarning => _localizer[_selected.Any(item => item.IsKept) ? TextKey.DeleteKeptWarning : TextKey.DeleteRecordingsWarning];

    /// <summary>Null if nothing has gone wrong.</summary>
    public string? DeleteError => _hasDeleteFailed ? _localizer[TextKey.RecordingsNotDeleted] : null;

    public RecordingChartViewModel Chart { get; }

    public RecordingDetailsViewModel Details { get; }

    public string NothingSelectedHint => _localizer.Format(TextKey.NoRecordingSelectedHint, MaximumSelected);

    public Command ClearCommand { get; }

    public Command RequestDeleteCommand { get; }

    public Command CancelDeleteCommand { get; }

    public Command DeleteCommand { get; }

    internal bool CanSelectMore => _selected.Count < MaximumSelected;

    internal bool IsConnected => _monitor.State == ConnectionState.Connected;

    /// <summary>The unit of the charger, or the one of the selected recording if there was no charger yet.</summary>
    internal TemperatureUnit TemperatureUnit => _slots
        .Select(slot => slot.Program?.Unit)
        .Concat(_selected.Select(item => (TemperatureUnit?)item.Recording.TemperatureUnit))
        .FirstOrDefault(unit => unit is { } known && Enum.IsDefined(known)) ?? TemperatureUnit.Celsius;

    #endregion

    #region Constructors

    /// <param name="recorder">Supplies and changes the recordings.</param>
    /// <param name="settings">Hold the look of the chart.</param>
    /// <param name="localizer">Supplies the texts.</param>
    /// <param name="monitor">Knows whether the charger is connected.</param>
    /// <param name="slots">Know the unit of the charger.</param>
    /// <param name="zone">The time zone of this computer.</param>
    internal RecordingsViewModel(
        Recorder recorder, SettingsService settings, Localizer localizer, ChargerMonitor monitor, IReadOnlyList<SlotViewModel> slots, TimeZoneInfo zone)
    {
        _recorder = recorder;
        _localizer = localizer;
        _monitor = monitor;
        _slots = slots;
        _zone = zone;
        Chart = new RecordingChartViewModel(settings, localizer, () => _selected, zone);
        Details = new RecordingDetailsViewModel(this, recorder, localizer);
        ClearCommand = new Command(() => Select([]));
        RequestDeleteCommand = new Command(RequestDelete);
        CancelDeleteCommand = new Command(() => ShowDeleteWarning(false));
        DeleteCommand = new Command(DeleteAsync);

        OnRecordingsChanged();
        recorder.RecordingsChanged += (_, _) => OnRecordingsChanged();
        recorder.RecordingUpdated += (_, update) => OnRecordingUpdated(update);
        recorder.ProblemChanged += (_, _) => RefreshAll();
        localizer.LanguageChanged += (_, _) => RefreshAll();
        monitor.StateChanged += (_, _) => RefreshAll();

        // Each reading contains the unit, but it hardly ever changes.
        monitor.ReadingReceived += (_, _) => UpdateUnit();
    }

    #endregion

    #region Internal Methods

    /// <summary>Called if the user opens the page. An empty chart would not say much, so it shows the latest recording.</summary>
    internal void Open()
    {
        if (!HasSelection && Items.Count > 0)
        {
            Select([Items[0]]);
        }
    }

    /// <summary>Selects exactly these recordings, or as many of them as possible. Those that are already selected come first.</summary>
    internal void Select(IReadOnlyList<RecordingItem> items)
    {
        if (_isListChanging)
        {
            return;
        }

        List<RecordingItem> selected = [.. _selected.Intersect(items).Concat(items.Except(_selected)).Take(MaximumSelected)];

        if (!selected.SequenceEqual(_selected))
        {
            ChangeSelection(selected);
        }

        if (selected.Count < items.Count)
        {
            SelectionChanged?.Invoke(this, EventArgs.Empty);
        }
    }

    /// <summary>Adds one recording to the chart or removes it.</summary>
    internal void Select(RecordingItem item, bool isSelected)
    {
        Select(isSelected ? [.. _selected.Union([item])] : [.. _selected.Except([item])]);
    }

    internal void SetKept(IReadOnlyList<RecordingItem> items, bool isKept) => _recorder.SetKept(items.Select(item => item.Recording.Id), isKept);

    /// <summary>Asks whether the selected recordings should be deleted.</summary>
    internal void RequestDelete()
    {
        if (CanDelete)
        {
            ShowDeleteWarning(true);
        }
    }

    #endregion

    #region Private Methods

    private void ChangeSelection(List<RecordingItem> selected)
    {
        foreach (var item in _selected.Except(selected))
        {
            item.Curves = null;
        }

        var added = selected.Except(_selected).ToArray();

        foreach (var item in added)
        {
            // The others keep their colors.
            item.ChartIndex = Enumerable.Range(0, MaximumSelected)
                .Except(selected.Where(other => other.Curves is not null).Select(other => other.ChartIndex))
                .First();
            item.Curves = new RecordingCurves(item.Recording.Id, TemperatureUnit);
        }

        _selected = [.. selected.OrderBy(item => item.ChartIndex)];
        _isDeleteRequested = false;
        _hasDeleteFailed = false;
        Chart.Update();
        RefreshAll();
        SelectionChanged?.Invoke(this, EventArgs.Empty);

        foreach (var item in added)
        {
            LoadAsync(item).EndAppOnError();
        }
    }

    private async Task LoadAsync(RecordingItem item)
    {
        if (item.Curves is not { } curves)
        {
            return;
        }

        await curves.LoadAsync(_recorder);

        // The user may have selected something else in the meantime.
        if (item.Curves == curves)
        {
            curves.ChangeTemperatureUnit(TemperatureUnit);
            Chart.Update();
        }
    }

    private void OnRecordingsChanged()
    {
        foreach (var recording in _recorder.Recordings)
        {
            if (!_items.ContainsKey(recording.Id))
            {
                _items.Add(recording.Id, CreateItem(recording));
            }
        }

        var known = _recorder.Recordings.Select(recording => recording.Id).ToHashSet();

        foreach (var id in _items.Keys.Where(id => !known.Contains(id)).ToArray())
        {
            _items.Remove(id);
        }

        SortItems();
    }

    private void OnRecordingUpdated(RecordingUpdate update)
    {
        var recording = update.Recording;

        if (!_items.TryGetValue(recording.Id, out var item))
        {
            _items.Add(recording.Id, CreateItem(recording));
            SortItems();

            return;
        }

        var hasEnded = item.Recording.IsUnfinished != recording.IsUnfinished;
        item.Update(recording);

        if (update.Reading is { } reading)
        {
            item.Curves?.Add(reading);
        }

        if (hasEnded)
        {
            SortItems();
        }
        else if (_selected.Contains(item))
        {
            Details.Refresh();
            RaiseAllChanged();
        }
    }

    private RecordingItem CreateItem(Recording recording) => new(recording, this, _localizer, _zone);

    /// <summary>Updates the list after recordings were added or deleted, or have ended.</summary>
    private void SortItems()
    {
        _isListChanging = true;
        Items.Synchronize(
        [
            .. _items.Values
                .OrderByDescending(item => item.Recording.IsUnfinished)
                .ThenByDescending(item => item.Recording.StartedAt)
                .ThenByDescending(item => item.Recording.Id),
        ]);
        _isListChanging = false;

        if (_selected.Exists(item => !_items.ContainsKey(item.Recording.Id)))
        {
            ChangeSelection([.. _selected.Where(item => _items.ContainsKey(item.Recording.Id))]);

            return;
        }

        // A list forgets the selection of an item that has moved.
        SelectionChanged?.Invoke(this, EventArgs.Empty);
        RefreshAll();
    }

    private void UpdateUnit()
    {
        var unit = TemperatureUnit;

        if (!_selected.Exists(item => item.Curves?.History is { } history && history.TemperatureUnit != unit))
        {
            return;
        }

        foreach (var item in _selected)
        {
            item.Curves?.ChangeTemperatureUnit(unit);
        }

        Details.Refresh();
    }

    private void ShowDeleteWarning(bool isVisible)
    {
        _isDeleteRequested = isVisible;
        _hasDeleteFailed = false;
        RaiseAllChanged();
    }

    private async Task DeleteAsync()
    {
        if (!IsDeleteWarningVisible || _isDeleting)
        {
            return;
        }

        // The question disappears together with the recordings, so that the focus then moves to one that still exists.
        _isDeleting = true;
        var isDeleted = await _recorder.DeleteAsync(_selected.Select(item => item.Recording.Id).ToArray());
        _isDeleting = false;
        _isDeleteRequested = false;
        _hasDeleteFailed = !isDeleted;
        RaiseAllChanged();
    }

    private void RefreshAll()
    {
        foreach (var item in Items)
        {
            item.Refresh();
        }

        Details.Refresh();
        RaiseAllChanged();
    }

    #endregion
}
