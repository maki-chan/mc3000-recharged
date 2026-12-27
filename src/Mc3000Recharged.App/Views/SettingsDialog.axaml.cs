using Avalonia;
using Avalonia.Controls;
using Avalonia.Threading;

namespace Mc3000Recharged.App.Views;

/// <summary>Covers the whole window, so that nothing behind the dialog can be clicked.</summary>
internal sealed partial class SettingsDialog : UserControl
{
    #region Constructors

    public SettingsDialog() => InitializeComponent();

    #endregion

    #region Protected Methods

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);

        // The dialog must have the focus, so that Escape and Tab do not go to the window behind it.
        if (change.Property == IsVisibleProperty && change.GetNewValue<bool>())
        {
            Dispatcher.UIThread.Post(() => DoneButton.Focus());
        }
    }

    #endregion
}
