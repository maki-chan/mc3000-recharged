namespace Mc3000Recharged.App.ViewModels;

/// <summary>One option in a combo box, for example of a <see cref="ChoiceField"/>. Its text can change, for example with the language.</summary>
/// <param name="value">The value of the setting in the library.</param>
/// <param name="text">Returns the name in the current language.</param>
/// <param name="shortText">Returns the name for the closed combo box, which has little space.</param>
internal sealed class SettingOption(int value, Func<string> text, Func<string> shortText) : ObservableObject
{
    #region Properties

    public string Text => text();

    public string ShortText => shortText();

    internal int Value => value;

    #endregion

    #region Internal Methods

    internal void Refresh() => RaiseAllChanged();

    #endregion
}
