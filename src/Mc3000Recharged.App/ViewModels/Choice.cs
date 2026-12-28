namespace Mc3000Recharged.App.ViewModels;

/// <summary>One of several options, of which exactly one is selected. The texts are read again after a change of the language.</summary>
/// <param name="text">Returns the name in the current language.</param>
/// <param name="isSelected">Returns whether this is the current option.</param>
/// <param name="select">Makes this the current option.</param>
internal sealed class Choice(Func<string> text, Func<bool> isSelected, Action select) : ObservableObject
{
    #region Properties

    public string Text => text();

    public string? Hint => GetHint?.Invoke();

    /// <summary>Shows a warning next to the option.</summary>
    public bool IsNotRecommended => GetNotRecommendedReason is not null;

    /// <summary>Explains the warning in a tooltip.</summary>
    public string? NotRecommendedReason => GetNotRecommendedReason?.Invoke();

    /// <summary>Can only be set to true, because another option has to be selected instead of this one.</summary>
    public bool IsSelected
    {
        get => isSelected();
        set
        {
            if (value && !isSelected())
            {
                select();
            }
        }
    }

    /// <summary>Returns an explanation in the current language.</summary>
    internal Func<string>? GetHint { get; init; }

    /// <summary>Returns in the current language why the option is not recommended. Null if nothing speaks against it.</summary>
    internal Func<string>? GetNotRecommendedReason { get; init; }

    #endregion

    #region Internal Methods

    internal void Refresh() => RaiseAllChanged();

    #endregion
}
