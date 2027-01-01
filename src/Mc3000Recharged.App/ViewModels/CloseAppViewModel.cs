using Mc3000Recharged.App.Connection;
using Mc3000Recharged.App.Enums;
using Mc3000Recharged.App.Localization;
using Mc3000Recharged.App.Recordings;

namespace Mc3000Recharged.App.ViewModels;

/// <summary>The dialog that warns that a real charger goes on without the app, but that nothing is recorded then.</summary>
internal sealed class CloseAppViewModel : ObservableObject
{
    #region Fields

    private readonly Recorder _recorder;
    private readonly Localizer _localizer;
    private readonly ChargerMonitor _monitor;

    /// <summary>The slots that were running when the user wanted to close the app. Empty while the dialog is closed.</summary>
    private IReadOnlyList<int> _slots = [];

    private bool _isConfirmed;

    #endregion

    #region Events

    /// <summary>Raised if the user wants to close the app nevertheless.</summary>
    internal event EventHandler? Confirmed;

    #endregion

    #region Properties

    public bool IsOpen => _slots.Count > 0;

    public string Message => IsOpen ? _localizer.Format(TextKey.CloseAppMessage, _localizer.NameSlots(_slots)) : "";

    public Command ConfirmCommand { get; }

    public Command CancelCommand { get; }

    #endregion

    #region Constructors

    internal CloseAppViewModel(Recorder recorder, Localizer localizer, ChargerMonitor monitor)
    {
        _recorder = recorder;
        _localizer = localizer;
        _monitor = monitor;
        ConfirmCommand = new Command(Confirm);
        CancelCommand = new Command(() => Show([]));
        localizer.LanguageChanged += (_, _) => RaiseAllChanged();
    }

    #endregion

    #region Internal Methods

    /// <summary>Returns whether the app may be closed now. If not, the dialog asks the user.</summary>
    internal bool TryClose()
    {
        // A simulated charger ends together with the app.
        if (_isConfirmed || _monitor.IsSimulated || _recorder.RecordedSlots is not { Count: > 0 } slots)
        {
            return true;
        }

        Show(slots);

        return false;
    }

    #endregion

    #region Private Methods

    private void Confirm()
    {
        _isConfirmed = true;
        Confirmed?.Invoke(this, EventArgs.Empty);
    }

    private void Show(IReadOnlyList<int> slots)
    {
        _slots = slots;
        RaiseAllChanged();
    }

    #endregion
}
