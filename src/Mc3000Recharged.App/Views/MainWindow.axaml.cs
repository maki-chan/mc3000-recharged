using Avalonia;
using Avalonia.Controls;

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
}
