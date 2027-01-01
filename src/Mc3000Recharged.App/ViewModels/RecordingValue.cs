namespace Mc3000Recharged.App.ViewModels;

/// <summary>One property of the selected recordings.</summary>
/// <param name="Label">Its name, and also its unit if there are several values.</param>
/// <param name="Texts">The value of each recording.</param>
internal sealed record RecordingValue(string Label, IReadOnlyList<string> Texts)
{
    #region Properties

    /// <summary>The value of the only recording.</summary>
    public string Text => Texts[0];

    #endregion

    #region Internal Methods

    internal bool IsSame(RecordingValue other) => Label == other.Label && Texts.SequenceEqual(other.Texts);

    #endregion
}
