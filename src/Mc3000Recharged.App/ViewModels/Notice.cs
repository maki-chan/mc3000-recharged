using Mc3000Recharged.App.Enums;

namespace Mc3000Recharged.App.ViewModels;

/// <summary>
/// A message in a bar below the header. It is visible as long as its reason exists, so nobody has to show or hide it. To add
/// one, put it into the list of the <see cref="MainViewModel"/>.
/// </summary>
/// <param name="kind">How serious the problem is.</param>
/// <param name="title">Returns what is wrong, in the current language.</param>
/// <param name="message">Returns what this means or what helps, in the current language.</param>
/// <param name="isVisible">Returns whether the reason exists at the moment.</param>
internal sealed class Notice(NoticeKind kind, Func<string> title, Func<string> message, Func<bool> isVisible) : ObservableObject
{
    #region Properties

    public NoticeKind Kind => kind;

    public string Title => title();

    public string Message => message();

    public bool IsVisible => isVisible();

    /// <summary>The text of the button on the right. Without a text, there is no button.</summary>
    public string? ActionText => GetActionText?.Invoke();

    public Command? ActionCommand { get; init; }

    /// <summary>Returns the text of the button in the current language, or null if there is none at the moment.</summary>
    internal Func<string?>? GetActionText { get; init; }

    #endregion

    #region Internal Methods

    internal void Refresh() => RaiseAllChanged();

    #endregion
}
