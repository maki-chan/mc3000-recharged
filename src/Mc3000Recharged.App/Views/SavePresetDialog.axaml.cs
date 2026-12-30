using Avalonia.Controls;

namespace Mc3000Recharged.App.Views;

/// <summary>Asks for the name of a new preset.</summary>
internal sealed partial class SavePresetDialog : DialogView
{
    #region Properties

    private protected override Control FirstControl => NameBox;

    #endregion

    #region Constructors

    public SavePresetDialog() => InitializeComponent();

    #endregion
}
