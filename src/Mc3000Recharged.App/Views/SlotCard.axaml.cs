using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Media;
using Avalonia.VisualTree;
using Mc3000Recharged.App.Charts;
using Mc3000Recharged.App.ViewModels;

namespace Mc3000Recharged.App.Views;

/// <summary>Shows the live values of one slot, and selects it for the sidebar.</summary>
internal sealed partial class SlotCard : UserControl
{
    #region Fields

    public static readonly StyledProperty<IBrush?> AccentProperty = AvaloniaProperty.Register<SlotCard, IBrush?>(nameof(Accent));

    public static readonly StyledProperty<bool> IsCompactProperty = AvaloniaProperty.Register<SlotCard, bool>(nameof(IsCompact));

    /// <summary>Raised after the user has selected the slot or removed it from the selection.</summary>
    public static readonly RoutedEvent<SlotToggledEventArgs> ToggledEvent =
        RoutedEvent.Register<SlotCard, SlotToggledEventArgs>("Toggled", RoutingStrategies.Bubble);

    #endregion

    #region Properties

    /// <summary>The color of the slot, which its curve has.</summary>
    public IBrush? Accent
    {
        get => GetValue(AccentProperty);
        set => SetValue(AccentProperty, value);
    }

    /// <summary>True to show only the most important values in one line.</summary>
    public bool IsCompact
    {
        get => GetValue(IsCompactProperty);
        set => SetValue(IsCompactProperty, value);
    }

    #endregion

    #region Constructors

    public SlotCard() => InitializeComponent();

    #endregion

    #region Protected Methods

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);

        // The chart highlights the curves of this slot.
        if (change.Property == IsPointerOverProperty && DataContext is SlotViewModel slot)
        {
            slot.IsPointedAt = IsPointerOver;
        }
    }

    #endregion

    #region Private Methods

    /// <summary>The whole card works like its check box, which is much smaller. The check box counts as a button, too.</summary>
    private void OnCardTapped(object? sender, TappedEventArgs e)
    {
        var source = e.Source as Visual;

        if (source?.FindAncestorOfType<Button>(includeSelf: true) is null)
        {
            Toggle(isCurve: source is Sparkline);
        }
    }

    private void OnCheckBoxClick(object? sender, RoutedEventArgs e) => Toggle(isCurve: false);

    private void Toggle(bool isCurve)
    {
        if (DataContext is SlotViewModel slot)
        {
            slot.IsSelected = !slot.IsSelected;
            RaiseEvent(new SlotToggledEventArgs(ToggledEvent, slot, isCurve));
        }
    }

    #endregion
}
