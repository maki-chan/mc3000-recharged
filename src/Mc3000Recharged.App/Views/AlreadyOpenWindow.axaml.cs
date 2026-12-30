using Avalonia.Controls;
using Avalonia.Interactivity;

namespace Mc3000Recharged.App.Views;

/// <summary>The only window of a second instance of the app, which ends when it is closed.</summary>
internal sealed partial class AlreadyOpenWindow : Window
{
    #region Constructors

    public AlreadyOpenWindow() => InitializeComponent();

    #endregion

    #region Private Methods

    private void OnOkClick(object? sender, RoutedEventArgs e) => Close();

    #endregion
}
