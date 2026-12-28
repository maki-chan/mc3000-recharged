using Mc3000Recharged.App.Connection;
using Mc3000Recharged.App.Enums;
using Mc3000Recharged.App.Localization;
using Mc3000Recharged.Core.Exceptions;

namespace Mc3000Recharged.App.ViewModels;

/// <summary>Starts and stops the programs. The charger can only do this for all slots at once.</summary>
internal sealed class ProgramControlViewModel : ObservableObject
{
    #region Fields

    private readonly ChargerMonitor _monitor;
    private readonly Localizer _localizer;
    private readonly IReadOnlyList<SlotViewModel> _slots;
    private bool _isStarting;

    #endregion

    #region Properties

    /// <summary>True if at least one slot runs a program. Then, stopping is the more likely wish, otherwise starting.</summary>
    public bool IsRunning => _slots.Any(slot => slot.IsRunning);

    /// <summary>Does not depend on anything else, so that stopping is always possible.</summary>
    public bool CanStop => _monitor is { CanControl: true, State: ConnectionState.Connected };

    public bool CanStart => CanStop && !_isStarting;

    /// <summary>Why the buttons cannot be used. Null if they can, or if they only wait for a moment.</summary>
    public string? Explanation
    {
        get
        {
            if (!_monitor.CanControl)
            {
                return _localizer[TextKey.ReadOnlyControlHint];
            }

            return _monitor.State == ConnectionState.Connected ? null : _localizer[TextKey.ConnectionNone];
        }
    }

    public Command StartAllCommand { get; }

    public Command StopAllCommand { get; }

    /// <summary>The slots whose settings have kept the last start from happening.</summary>
    internal IReadOnlyList<int> RejectedSlots { get; private set; } = [];

    /// <summary>True if the last start did not happen because the charger did not answer.</summary>
    internal bool HasStartFailed { get; private set; }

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
        monitor.StateChanged += (_, _) => ForgetProblems();
        monitor.ReadingReceived += (_, _) => RaiseAllChanged();
    }

    #endregion

    #region Internal Methods

    /// <summary>Called when the reason why the slots could not be started may be gone.</summary>
    internal void ForgetProblems()
    {
        RejectedSlots = [];
        HasStartFailed = false;
        RaiseAllChanged();
    }

    #endregion

    #region Private Methods

    private async Task StartAllAsync()
    {
        if (!CanStart)
        {
            return;
        }

        _isStarting = true;
        ForgetProblems();

        try
        {
            await _monitor.StartAllAsync();
        }
        catch (StartRejectedException exception)
        {
            RejectedSlots = exception.Slots;
        }
        catch (ChargerDisconnectedException)
        {
            // The monitor notices this too, and the window then says that the connection is lost.
        }
        catch (ChargerException)
        {
            HasStartFailed = true;
        }
        finally
        {
            _isStarting = false;
            RaiseAllChanged();
        }
    }

    private async Task StopAllAsync()
    {
        if (!CanStop)
        {
            return;
        }

        ForgetProblems();

        try
        {
            await _monitor.StopAllAsync();
        }
        catch (ChargerDisconnectedException)
        {
            // The same as for starting. Nothing else can go wrong, because there is no answer to wait for.
        }
    }

    #endregion
}
