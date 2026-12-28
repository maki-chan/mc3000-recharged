using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Media;
using Avalonia.VisualTree;
using Mc3000Recharged.App.ViewModels;

namespace Mc3000Recharged.App.Views;

/// <summary>Shows the live values of one slot, and selects it for the sidebar.</summary>
internal sealed partial class SlotCard : UserControl
{
    #region Fields

    public static readonly StyledProperty<IBrush?> AccentProperty = AvaloniaProperty.Register<SlotCard, IBrush?>(nameof(Accent));

    #endregion

    #region Properties

    /// <summary>The color of the slot, which its curve has.</summary>
    public IBrush? Accent
    {
        get => GetValue(AccentProperty);
        set => SetValue(AccentProperty, value);
    }

    #endregion

    #region Constructors

    public SlotCard() => InitializeComponent();

    #endregion

    #region Private Methods

    /// <summary>The whole card works like its check box, which is much smaller. The check box counts as a button, too.</summary>
    private void OnCardTapped(object? sender, TappedEventArgs e)
    {
        var isButton = (e.Source as Visual)?.FindAncestorOfType<Button>(includeSelf: true) is not null;

        if (!isButton && DataContext is SlotViewModel slot)
        {
            slot.IsSelected = !slot.IsSelected;
        }
    }

    #endregion
}
