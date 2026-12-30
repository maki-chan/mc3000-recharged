using System.Diagnostics;
using Mc3000Recharged.App.Connection;
using Mc3000Recharged.App.Enums;
using Mc3000Recharged.App.Localization;
using Mc3000Recharged.Core.Client;
using Mc3000Recharged.Core.Enums;
using Mc3000Recharged.Core.Exceptions;
using Mc3000Recharged.Core.Protocol;

namespace Mc3000Recharged.App.ViewModels;

/// <summary>Starts and stops the programs. The charger can only do this for all slots at once.</summary>
internal sealed class ProgramControlViewModel : ObservableObject
{
    #region Fields

    private static readonly TimeSpan DefaultDoubleClickTime = TimeSpan.FromSeconds(1);

    /// <summary>
    /// Expected of a slot whose settings the user has to see before a start. No slot can have them, because the charger does not know
    /// this unit.
    /// </summary>
    private static readonly SlotSettings UnseenSettings = new() { TemperatureUnit = (TemperatureUnit)byte.MaxValue };

    private readonly ChargerMonitor _monitor;
    private readonly Localizer _localizer;
    private readonly IReadOnlyList<SlotViewModel> _slots;

    /// <summary>
    /// The settings that the user has last seen or written. They are kept if the connection is lost, because the charger may have
    /// other ones afterwards.
    /// </summary>
    private readonly Dictionary<int, SlotSettings> _expected = [];

    /// <summary>The slots that have answered since the app began to wait.</summary>
    private readonly HashSet<int> _answeredSlots = [];

    /// <summary>The temperature unit that the charger has last reported. Null before the first answer.</summary>
    private TemperatureUnit? _temperatureUnit;

    /// <summary>The last request while its effect is not known. Null if there is none.</summary>
    private ProgramRequest? _request;

    /// <summary>When the last request was sent or the charger was connected. Null while a request is being checked and sent.</summary>
    private long? _waitingSince;

    /// <summary>
    /// True after a request until the next reading. The charger may have sent this one before the request, even if it only arrives
    /// now. All others are newer, because the slots are read one after the other.
    /// </summary>
    private bool _ignoresNextReading;

    /// <summary>When the user clicked on the button to stop. Null before the first time.</summary>
    private long? _stopClickedAt;

    #endregion

    #region Properties

    /// <summary>True if at least one slot runs a program. Then, stopping is the more likely wish, otherwise starting.</summary>
    public bool IsRunning => _slots.Any(slot => slot.IsRunning);

    /// <summary>
    /// True until it is clear what the charger is doing: after connecting until every slot has answered, and after a request until
    /// they also report its effect.
    /// </summary>
    public bool IsWaiting { get; private set; } = true;

    /// <summary>
    /// False only if it is certain that no slot is running. In case of doubt, stopping must be possible, even if this may open the
    /// setup menu of the charger.
    /// </summary>
    public bool CanStop => AccessExplanation is null && (IsUnclear || IsRunning);

    public bool CanStart => AccessExplanation is null && !IsUnclear && NothingToStartText is null && FaultySlots.Count == 0;

    /// <summary>Why the slots cannot be stopped. Null if they can.</summary>
    public string? StopExplanation => CanStop ? null : AccessExplanation ?? _localizer[TextKey.NothingRunning];

    /// <summary>Why the slots cannot be started. Null if they can.</summary>
    public string? StartExplanation => AccessExplanation
        ?? (IsUnclear ? _localizer[TextKey.WaitingHint] : null)
        ?? (NothingToStartText is { } text ? _localizer[text] : null)
        ?? (FaultySlots is { Count: > 0 } faulty ? DescribeErrors(faulty) : null);

    public Command StartAllCommand { get; }

    public Command StopAllCommand { get; }

    /// <summary>Why the last start did not happen. Null if it did, or if the reason may be gone.</summary>
    internal StartRejectedException? Rejection { get; private set; }

    /// <summary>The slots that have kept the last start from happening.</summary>
    internal IReadOnlyList<int> RejectedSlots => Rejection?.Slots ?? [];

    /// <summary>The slots that the charger has reset and whose settings the user has not seen since then. They do not start.</summary>
    internal IReadOnlyList<int> ResetSlots => [.. _expected.Where(slot => slot.Value == UnseenSettings).Select(slot => slot.Key).Order()];

    /// <summary>True if the last start did not happen because the charger did not answer.</summary>
    internal bool HasStartFailed { get; private set; }

    /// <summary>True if the last request to stop was not sent because no slot was running.</summary>
    internal bool IsStopRejected { get; private set; }

    /// <summary>True if the slots have taken longer to answer than they need after a start.</summary>
    internal bool IsLate => _waitingSince is { } since && Stopwatch.GetElapsedTime(since) >= ConfirmationTime;

    /// <summary>True if no slot is running although the request to start was sent.</summary>
    internal bool IsStartUnconfirmed { get; private set; }

    /// <summary>True if a slot is still running or does not answer although the request to stop was sent.</summary>
    internal bool IsStopUnconfirmed { get; private set; }

    /// <summary>How long the slots may take to report the effect of a request. Only tests set it.</summary>
    internal TimeSpan ConfirmationTime { get; set; } = Mc3000Client.ConfirmationTime;

    /// <summary>
    /// A second click on the button to stop within this time is ignored, because it would open the setup menu of the charger. Only
    /// tests set it.
    /// </summary>
    internal TimeSpan DoubleClickTime { get; set; } = DefaultDoubleClickTime;

    /// <summary>Also true if the latest answer of a slot is missing or damaged.</summary>
    private bool IsUnclear => IsWaiting || _slots.Any(slot => slot.HasError);

    private bool HasEverySlotAnswered => _answeredSlots.Count == _slots.Count;

    /// <summary>Only considers answers that are newer than the last request.</summary>
    private bool IsAnyAnsweredSlotRunning => _answeredSlots.Any(slot => _slots[slot].IsRunning);

    private IReadOnlyList<int> FaultySlots => [.. Enumerable.Range(0, _slots.Count).Where(slot => _slots[slot].IsFaulty)];

    /// <summary>Why there is no slot that could start. Null if at least one slot has a battery and is not running.</summary>
    private TextKey? NothingToStartText
    {
        get
        {
            if (!_slots.All(slot => slot.IsEmpty || slot.IsRunning))
            {
                return null;
            }

            return IsRunning ? TextKey.AlreadyRunning : TextKey.NoBattery;
        }
    }

    /// <summary>Why the app can neither start nor stop. Null if it can.</summary>
    private string? AccessExplanation
    {
        get
        {
            if (!_monitor.CanWrite)
            {
                return _localizer[TextKey.ReadOnlyControlHint];
            }

            return _monitor.State == ConnectionState.Connected ? null : _localizer[TextKey.ConnectionNone];
        }
    }

    #endregion

    #region Constructors

    internal ProgramControlViewModel(ChargerMonitor monitor, Localizer localizer, IReadOnlyList<SlotViewModel> slots)
    {
        _monitor = monitor;
        _localizer = localizer;
        _slots = slots;
        StartAllCommand = new Command(StartAllAsync);
        StopAllCommand = new Command(StopAllAsync);

        localizer.LanguageChanged += (_, _) => RaiseAllChanged();
        monitor.StateChanged += (_, _) => OnStateChanged();
        monitor.ReadingReceived += (_, reading) => OnReadingReceived(reading);
    }

    #endregion

    #region Internal Methods

    /// <summary>Called when the reason why the slots could not be started may be gone.</summary>
    internal void ForgetProblems()
    {
        Rejection = null;
        HasStartFailed = false;
        IsStopRejected = false;
        IsStartUnconfirmed = false;
        IsStopUnconfirmed = false;
        RaiseAllChanged();
    }

    /// <summary>Called when the user has seen or written the settings of a slot. It only starts with exactly these.</summary>
    internal void Expect(int slot, SlotSettings settings)
    {
        _expected[slot] = settings;

        if (Rejection?.Reason == StartRejectionReason.SettingsChanged && RejectedSlots.Contains(slot))
        {
            ForgetProblems();
        }
    }

    /// <summary>
    /// Called with the unit of every answer that names it. If it was changed at the charger, the charger resets the settings of all
    /// slots, also the battery type. The reset can come later than the new unit. Slots that were already looked at do not start then
    /// either, because they have other settings.
    /// </summary>
    internal void CheckTemperatureUnit(TemperatureUnit unit)
    {
        var hasChanged = _temperatureUnit is { } previous && previous != unit;
        _temperatureUnit = unit;

        if (!hasChanged)
        {
            return;
        }

        for (var slot = 0; slot < _slots.Count; slot++)
        {
            _expected[slot] = UnseenSettings;
        }

        RaiseAllChanged();
    }

    internal bool IsExpected(int slot, SlotSettings settings) => _expected.GetValueOrDefault(slot) == settings;

    /// <summary>Warns after the settings of these slots were written that the charger can only start all slots at once.</summary>
    internal string DescribeStart(IReadOnlyList<int> slots)
    {
        var text = slots.Count < _slots.Count
            ? _localizer.Format(TextKey.StartsOtherSlots, _localizer.ListSlots(slots))
            : _localizer[TextKey.StartsAllSlots];

        return _monitor.IsSimulated ? text : $"{_localizer[TextKey.CompareWithDisplay]} {text}";
    }

    /// <summary>
    /// Says what to do about the errors of these slots. An interrupted connection to a battery is different: the error can stay until
    /// the charger has noticed that the battery was taken out.
    /// </summary>
    internal string DescribeErrors(IReadOnlyList<int> slots)
    {
        var groups = slots
            .GroupBy(slot => _slots[slot].HasBatteryBreak ? TextKey.BatteryBreakMessage : TextKey.SlotErrorMessage)
            .Select(group => _localizer.Format(group.Key, _localizer.NameSlots([.. group])));

        return string.Join(" ", groups);
    }

    #endregion

    #region Private Methods

    /// <summary>Only the new reading is certainly newer than the last start or stop. Those of the other slots may be older.</summary>
    private void OnReadingReceived(SlotReading reading)
    {
        if (reading.Data is { } data)
        {
            CheckTemperatureUnit(data.TemperatureUnit);
        }

        if (_ignoresNextReading)
        {
            _ignoresNextReading = false;
            RaiseAllChanged();

            return;
        }

        if (reading.Data is not null)
        {
            _answeredSlots.Add(reading.Slot);
        }

        if (reading.Data is { Status.IsWorking: true })
        {
            IsStopRejected = false;
            IsStartUnconfirmed = false;
        }

        CheckState();

        if (!IsWaiting && _slots.All(slot => slot.IsStopped))
        {
            IsStopUnconfirmed = false;
        }

        // The values from before the start may be old, so this waits until every slot has answered again.
        if (Rejection?.Reason is StartRejectionReason.NoBattery or StartRejectionReason.AlreadyRunning
            && !IsWaiting
            && NothingToStartText is null)
        {
            Rejection = null;
        }

        if (Rejection?.Reason == StartRejectionReason.SlotError
            && RejectedSlots.Contains(reading.Slot)
            && reading.Data is not null
            && FaultySlots.Count == 0)
        {
            Rejection = null;
        }

        RaiseAllChanged();
    }

    private void OnStateChanged()
    {
        _ignoresNextReading = false;
        Wait(null);
        ForgetProblems();
    }

    /// <summary>Waits until every slot has answered again, and until they report the effect of the request if there is one.</summary>
    private void Wait(ProgramRequest? request)
    {
        _request = request;
        _waitingSince = Stopwatch.GetTimestamp();
        _answeredSlots.Clear();
        IsWaiting = true;
    }

    /// <summary>
    /// The charger does not answer requests to start and stop, so only the slots show whether they had an effect. Missing answers
    /// are normal for a while. The request is never sent again automatically.
    /// </summary>
    private void CheckState()
    {
        if (!IsWaiting || _waitingSince is null)
        {
            return;
        }

        var isLate = IsLate;
        var hasEffect = _request switch
        {
            ProgramRequest.Start => IsAnyAnsweredSlotRunning || FaultySlots.Count > 0,

            // If the charger did not accept the request, a start that was sent before may still have an effect.
            ProgramRequest.Stop => HasEverySlotAnswered && !IsAnyAnsweredSlotRunning && (isLate || !IsStopUnconfirmed),
            _ => true,
        };

        if (isLate)
        {
            IsStartUnconfirmed = _request == ProgramRequest.Start && !hasEffect;
            IsStopUnconfirmed = _request == ProgramRequest.Stop && !hasEffect;
        }

        // Without an answer of every slot, the state is not clear, no matter how long it takes.
        if (HasEverySlotAnswered && (hasEffect || isLate))
        {
            _request = null;
            IsWaiting = false;
        }
    }

    /// <summary>Called before a request is checked and sent. The effect is only awaited afterwards.</summary>
    private void Begin()
    {
        IsWaiting = true;
        _waitingSince = null;
        ForgetProblems();
    }

    /// <param name="request">Null if nothing was sent.</param>
    private void End(ProgramRequest? request)
    {
        Wait(request);
        _ignoresNextReading = true;
        RaiseAllChanged();
    }

    private async Task StartAllAsync()
    {
        if (!CanStart)
        {
            return;
        }

        Begin();
        ProgramRequest? request = null;

        try
        {
            await _monitor.StartAllAsync(_expected);
            request = ProgramRequest.Start;
        }
        catch (StartRejectedException exception)
        {
            Rejection = exception;
        }
        catch (ChargerDisconnectedException)
        {
            // The monitor notices this too, and the window then says that the connection is lost.
        }
        catch (StartNotConfirmedException)
        {
            // The slots may start nevertheless, so they are watched as if the request was accepted.
            request = ProgramRequest.Start;
        }
        catch (ChargerException)
        {
            HasStartFailed = true;
        }
        finally
        {
            End(request);
        }
    }

    private async Task StopAllAsync()
    {
        if (!CanStop || (_stopClickedAt is { } clickedAt && Stopwatch.GetElapsedTime(clickedAt) < DoubleClickTime))
        {
            return;
        }

        _stopClickedAt = Stopwatch.GetTimestamp();
        Begin();
        ProgramRequest? request = null;

        try
        {
            await _monitor.StopAllAsync();
            request = ProgramRequest.Stop;
        }
        catch (StopRejectedException)
        {
            IsStopRejected = true;
        }
        catch (ChargerDisconnectedException)
        {
            // The same as for starting. Missing answers do not matter, because the request is sent anyway.
        }
        catch (ChargerException)
        {
            // The charger did not accept the request in time. The user decides whether to try again.
            IsStopUnconfirmed = true;
            request = ProgramRequest.Stop;
        }
        finally
        {
            End(request);
        }
    }

    #endregion
}
