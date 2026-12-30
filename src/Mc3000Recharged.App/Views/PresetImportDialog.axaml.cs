using Avalonia.Controls;

namespace Mc3000Recharged.App.Views;

/// <summary>Shows the presets in a file, and imports those that the user selects.</summary>
internal sealed partial class PresetImportDialog : DialogView
{
    #region Properties

    /// <summary>Not the button that imports, so that nobody presses it before reading.</summary>
    private protected override Control FirstControl => CancelImportButton;

    #endregion

    #region Constructors

    public PresetImportDialog() => InitializeComponent();

    #endregion
}
