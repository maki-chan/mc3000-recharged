using Avalonia;
using Avalonia.Controls;
using Mc3000Recharged.App.Enums;

namespace Mc3000Recharged.App.Views;

/// <summary>A measured value with its name above it. If it has a curve, its line is next to the name.</summary>
internal sealed partial class MeasuredValue : UserControl
{
    #region Fields

    public static readonly StyledProperty<string?> TitleProperty = AvaloniaProperty.Register<MeasuredValue, string?>(nameof(Title));

    public static readonly StyledProperty<string?> TextProperty = AvaloniaProperty.Register<MeasuredValue, string?>(nameof(Text));

    public static readonly StyledProperty<Quantity> QuantityProperty = AvaloniaProperty.Register<MeasuredValue, Quantity>(nameof(Quantity));

    public static readonly DirectProperty<MeasuredValue, string> NumberProperty =
        AvaloniaProperty.RegisterDirect<MeasuredValue, string>(nameof(Number), control => control.Number);

    public static readonly DirectProperty<MeasuredValue, string> UnitProperty =
        AvaloniaProperty.RegisterDirect<MeasuredValue, string>(nameof(Unit), control => control.Unit);

    #endregion

    #region Properties

    public string? Title
    {
        get => GetValue(TitleProperty);
        set => SetValue(TitleProperty, value);
    }

    /// <summary>The number, followed by a space and its unit if it has one.</summary>
    public string? Text
    {
        get => GetValue(TextProperty);
        set => SetValue(TextProperty, value);
    }

    /// <summary>None if the value has no curve.</summary>
    public Quantity Quantity
    {
        get => GetValue(QuantityProperty);
        set => SetValue(QuantityProperty, value);
    }

    public string Number
    {
        get;
        private set => SetAndRaise(NumberProperty, ref field, value);
    } = "";

    public string Unit
    {
        get;
        private set => SetAndRaise(UnitProperty, ref field, value);
    } = "";

    #endregion

    #region Constructors

    public MeasuredValue() => InitializeComponent();

    #endregion

    #region Protected Methods

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);

        if (change.Property == TextProperty)
        {
            var parts = (Text ?? "").Split(' ', 2);
            Number = parts[0];
            Unit = parts.Length > 1 ? parts[1] : "";
        }
    }

    #endregion
}
