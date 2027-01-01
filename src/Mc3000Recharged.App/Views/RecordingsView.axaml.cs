using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Threading;
using Mc3000Recharged.App.ViewModels;

namespace Mc3000Recharged.App.Views;

/// <summary>The list of the recordings, and the curves of the selected ones.</summary>
internal sealed partial class RecordingsView : UserControl
{
    #region Fields

    private RecordingsViewModel? _page;

    /// <summary>True while the list takes over the selection of the page, and not the other way around.</summary>
    private bool _isUpdating;

    /// <summary>True while the list reports its selection. It must not be changed at the same time.</summary>
    private bool _isReporting;

    #endregion

    #region Constructors

    public RecordingsView()
    {
        InitializeComponent();
        DeleteWarning.PropertyChanged += OnDeleteWarningChanged;
    }

    #endregion

    #region Protected Methods

    protected override void OnDataContextChanged(EventArgs e)
    {
        base.OnDataContextChanged(e);

        if (_page is { } old)
        {
            old.SelectionChanged -= OnPageSelectionChanged;
        }

        _page = DataContext as RecordingsViewModel;

        if (_page is { } page)
        {
            page.SelectionChanged += OnPageSelectionChanged;
            ShowSelection();
        }
    }

    #endregion

    #region Private Methods

    private void OnListSelectionChanged(object? sender, SelectionChangedEventArgs e)
    {
        if (_isUpdating || _page is not { } page)
        {
            return;
        }

        _isReporting = true;
        page.Select([.. (RecordingList.SelectedItems ?? Array.Empty<object>()).OfType<RecordingItem>()]);
        _isReporting = false;
    }

    private void OnPageSelectionChanged(object? sender, EventArgs e)
    {
        if (_isReporting)
        {
            Dispatcher.UIThread.Post(ShowSelection);
        }
        else
        {
            ShowSelection();
        }
    }

    private void ShowSelection()
    {
        if (_page is not { } page || RecordingList.SelectedItems is not { } items)
        {
            return;
        }

        _isUpdating = true;

        foreach (var item in items.OfType<RecordingItem>().Except(page.Selected).ToArray())
        {
            items.Remove(item);
        }

        foreach (var item in page.Selected.Except(items.OfType<RecordingItem>()).ToArray())
        {
            items.Add(item);
        }

        _isUpdating = false;
    }

    private void OnListKeyDown(object? sender, KeyEventArgs e)
    {
        // The delete key of a Mac is the one that is called backspace elsewhere.
        if (e is { Key: Key.Delete or Key.Back, KeyModifiers: KeyModifiers.None })
        {
            _page?.RequestDelete();
            e.Handled = true;
        }
    }

    private void OnKeepItemClick(object? sender, RoutedEventArgs e)
    {
        if ((sender as Control)?.DataContext is RecordingItem item)
        {
            item.IsKept = !item.IsKept;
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
            && (_page?.Selected.FirstOrDefault() ?? _page?.Items.FirstOrDefault()) is { } item)
        {
            RecordingList.ContainerFromItem(item)?.Focus();
        }
    }

    #endregion
}
