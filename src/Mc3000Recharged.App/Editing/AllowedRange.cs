namespace Mc3000Recharged.App.Editing;

/// <summary>Which values a setting can have, in the unit of the library.</summary>
/// <param name="Minimum">The lowest value.</param>
/// <param name="Maximum">The highest value.</param>
/// <param name="AllowsZero">True if 0 is allowed too, although it is below the minimum.</param>
/// <param name="Step">The value has to be a multiple of this.</param>
internal readonly record struct AllowedRange(int Minimum, int Maximum, bool AllowsZero = false, int Step = 1)
{
    #region Internal Methods

    internal bool Includes(int value) => (value >= Minimum && value <= Maximum) || (value == 0 && AllowsZero);

    #endregion
}
