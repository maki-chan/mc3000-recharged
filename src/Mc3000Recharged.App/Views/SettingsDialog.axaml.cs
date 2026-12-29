using Avalonia;
using Avalonia.Controls;
using Avalonia.Threading;
using Mc3000Recharged.App.ViewModels;

namespace Mc3000Recharged.App.Views;

/// <summary>Covers the whole window, so that nothing behind the dialog can be clicked.</summary>
internal sealed partial class SettingsDialog : UserControl
{
    #region Constructors

    public SettingsDialog()
    {
        InitializeComponent();
        ResetWarningArea.PropertyChanged += OnResetWarningChanged;

        // Whoever looks at other settings in between has to ask for the warning again.
        AdvancedCategory.IsCheckedChanged += (_, _) => (DataContext as SettingsViewModel)?.CancelResetCommand.Execute(null);
    }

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

    #region Private Methods

    /// <summary>
    /// The button that had the focus disappears, so Escape would no longer work. Cancel gets it at first, so that nobody confirms by
    /// pressing a key twice.
    /// </summary>
    private void OnResetWarningChanged(object? sender, AvaloniaPropertyChangedEventArgs e)
    {
        if (e.Property == IsVisibleProperty && IsVisible)
        {
            Dispatcher.UIThread.Post(MoveFocus);
        }
    }

    private void MoveFocus()
    {
        if (ResetWarningArea.IsVisible)
        {
            CancelResetButton.Focus();
        }
        else if (!IsKeyboardFocusWithin)
        {
            // Not if the user has already clicked something else in the dialog.
            DoneButton.Focus();
        }
    }

    #endregion
}
