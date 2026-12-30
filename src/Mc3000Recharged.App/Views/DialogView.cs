using Avalonia;
using Avalonia.Controls;
using Avalonia.Threading;

namespace Mc3000Recharged.App.Views;

/// <summary>Covers the whole window, so that nothing behind the dialog can be clicked.</summary>
internal abstract class DialogView : UserControl
{
    #region Properties

    /// <summary>The control that has the focus when the dialog opens, so that Escape and Tab do not go to the window behind it.</summary>
    private protected abstract Control FirstControl { get; }

    #endregion

    #region Protected Methods

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);

        if (change.Property == IsVisibleProperty && change.GetNewValue<bool>())
        {
            Dispatcher.UIThread.Post(() => FirstControl.Focus());
        }
    }

    #endregion
}
