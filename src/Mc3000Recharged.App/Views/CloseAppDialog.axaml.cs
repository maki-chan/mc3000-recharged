using Avalonia.Controls;

namespace Mc3000Recharged.App.Views;

/// <summary>Asks before the app is closed while it records.</summary>
internal sealed partial class CloseAppDialog : DialogView
{
    #region Properties

    private protected override Control FirstControl => CancelCloseButton;

    #endregion

    #region Constructors

    public CloseAppDialog() => InitializeComponent();

    #endregion
}
