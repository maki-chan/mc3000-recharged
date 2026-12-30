using Avalonia.Controls;

namespace Mc3000Recharged.App.Views;

/// <summary>Writes a preset to the slots that the user selects.</summary>
internal sealed partial class PresetSlotsDialog : DialogView
{
    #region Properties

    /// <summary>Not the button that writes, so that nobody presses it by accident.</summary>
    private protected override Control FirstControl => CloseButton;

    #endregion

    #region Constructors

    public PresetSlotsDialog() => InitializeComponent();

    #endregion
}
