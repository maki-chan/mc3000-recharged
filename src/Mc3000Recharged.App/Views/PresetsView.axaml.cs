using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Threading;
using Mc3000Recharged.App.ViewModels;

namespace Mc3000Recharged.App.Views;

/// <summary>The list of the presets, and the values of the selected one.</summary>
internal sealed partial class PresetsView : UserControl
{
    #region Constructors

    public PresetsView()
    {
        InitializeComponent();
        DeleteWarning.PropertyChanged += OnDeleteWarningChanged;
    }

    #endregion

    #region Private Methods

    /// <summary>A new preset needs another name first.</summary>
    private void OnNewClick(object? sender, RoutedEventArgs e)
    {
        Dispatcher.UIThread.Post(() =>
        {
            NameBox.Focus();
            NameBox.SelectAll();
        });
    }

    private void OnDuplicateItemClick(object? sender, RoutedEventArgs e) => Duplicate((sender as Control)?.DataContext);

    private void OnDeleteItemClick(object? sender, RoutedEventArgs e) => RequestDelete((sender as Control)?.DataContext);

    private void OnListKeyDown(object? sender, KeyEventArgs e)
    {
        switch (e)
        {
            case { Key: Key.D, KeyModifiers: KeyModifiers.Control }:
                Duplicate(PresetList.SelectedItem);
                e.Handled = true;
                break;

            // The delete key of a Mac is the one that is called backspace elsewhere.
            case { Key: Key.Delete or Key.Back, KeyModifiers: KeyModifiers.None }:
                RequestDelete(PresetList.SelectedItem);
                e.Handled = true;
                break;
        }
    }

    private void Duplicate(object? item)
    {
        if (DataContext is PresetsViewModel page && item is PresetEditor editor)
        {
            page.Duplicate(editor);
        }
    }

    private void RequestDelete(object? item)
    {
        if (DataContext is PresetsViewModel page && item is PresetEditor editor)
        {
            page.RequestDelete(editor);
        }
    }

    /// <summary>The question gets the focus, and the list gets it back after the answer.</summary>
    private void OnDeleteWarningChanged(object? sender, AvaloniaPropertyChangedEventArgs e)
    {
        if (e.Property == IsVisibleProperty)
        {
            Dispatcher.UIThread.Post(MoveFocus);
        }
    }

    private void MoveFocus()
    {
        if (!IsEffectivelyVisible)
        {
            return;
        }

        if (DeleteWarning.IsVisible)
        {
            CancelDeleteButton.Focus();
        }
        else if (TopLevel.GetTopLevel(this)?.FocusManager.GetFocusedElement() is not Control { IsEffectivelyVisible: true } and not TopLevel
            && PresetList.SelectedItem is { } item)
        {
            PresetList.ContainerFromItem(item)?.Focus();
        }
    }

    #endregion
}
