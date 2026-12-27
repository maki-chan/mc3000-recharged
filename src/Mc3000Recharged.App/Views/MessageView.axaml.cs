using Avalonia;
using Avalonia.Controls;

namespace Mc3000Recharged.App.Views;

/// <summary>Explains why a page has nothing else to show.</summary>
internal sealed partial class MessageView : UserControl
{
    #region Fields

    public static readonly StyledProperty<string?> TitleProperty = AvaloniaProperty.Register<MessageView, string?>(nameof(Title));

    public static readonly StyledProperty<string?> MessageProperty = AvaloniaProperty.Register<MessageView, string?>(nameof(Message));

    #endregion

    #region Properties

    public string? Title
    {
        get => GetValue(TitleProperty);
        set => SetValue(TitleProperty, value);
    }

    public string? Message
    {
        get => GetValue(MessageProperty);
        set => SetValue(MessageProperty, value);
    }

    #endregion

    #region Constructors

    public MessageView() => InitializeComponent();

    #endregion
}
