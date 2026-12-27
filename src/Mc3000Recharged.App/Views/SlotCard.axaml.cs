using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;

namespace Mc3000Recharged.App.Views;

/// <summary>Shows the live values of one slot.</summary>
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
}
