using Avalonia.Controls;
using Avalonia.Input;
using Mc3000Recharged.App.ViewModels;

namespace Mc3000Recharged.App.Views;

/// <summary>The values of the selected recordings, and their note.</summary>
internal sealed partial class RecordingDetailsView : UserControl
{
    #region Constructors

    public RecordingDetailsView() => InitializeComponent();

    #endregion

    #region Private Methods

    private void OnColumnEntered(object? sender, PointerEventArgs e) => Highlight((sender as Control)?.DataContext as RecordingColumn);

    private void OnColumnExited(object? sender, PointerEventArgs e) => Highlight(null);

    private void Highlight(RecordingColumn? column) => (DataContext as RecordingDetailsViewModel)?.Highlight(column);

    #endregion
}
