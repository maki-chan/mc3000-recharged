using Avalonia;
using Avalonia.Controls;
using Mc3000Recharged.App.ViewModels;

namespace Mc3000Recharged.App.Views;

internal sealed partial class MainWindow : Window
{
    #region Constants

    private const double MacButtonsWidth = 80;

    #endregion

    #region Constructors

    public MainWindow()
    {
        InitializeComponent();

        // On macOS, the buttons of the window are on the left.
        if (OperatingSystem.IsMacOS())
        {
            Header.Padding = new Thickness(MacButtonsWidth, 0, Header.Padding.Left, 0);
        }
    }

    #endregion

    #region Protected Methods

    protected override void OnDataContextChanged(EventArgs e)
    {
        base.OnDataContextChanged(e);

        if (DataContext is MainViewModel viewModel)
        {
            viewModel.CloseApp.Confirmed += (_, _) => Close();
        }
    }

    protected override void OnClosing(WindowClosingEventArgs e)
    {
        base.OnClosing(e);

        // The app must never keep the system from shutting down.
        if (e.CloseReason != WindowCloseReason.OSShutdown && DataContext is MainViewModel viewModel && !viewModel.CloseApp.TryClose())
        {
            e.Cancel = true;
        }
    }

    #endregion
}
