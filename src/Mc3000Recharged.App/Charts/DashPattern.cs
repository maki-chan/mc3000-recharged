namespace Mc3000Recharged.App.Charts;

/// <summary>Knows whether a dashed line is visible while it goes on.</summary>
internal sealed class DashPattern
{
    #region Fields

    private readonly IReadOnlyList<float> _lengths;
    private readonly float _total;
    private int _index;

    #endregion

    #region Properties

    internal bool IsSolid => _lengths.Count == 0;

    /// <summary>False in a gap.</summary>
    internal bool IsVisible => _index % 2 == 0;

    /// <summary>The length until the next change.</summary>
    internal float Remaining { get; private set; } = float.PositiveInfinity;

    #endregion

    #region Constructors

    /// <param name="lengths">The lengths of the dashes and the gaps between them. Empty for a solid line.</param>
    /// <param name="offset">How much of the pattern has already passed.</param>
    internal DashPattern(IReadOnlyList<float> lengths, float offset)
    {
        _lengths = lengths;
        _total = lengths.Sum();

        if (!IsSolid)
        {
            Remaining = lengths[0];
            Skip(offset);
        }
    }

    #endregion

    #region Internal Methods

    /// <summary>Goes on to the next dash or gap.</summary>
    internal void Next()
    {
        _index = (_index + 1) % _lengths.Count;
        Remaining = _lengths[_index];
    }

    /// <summary>Goes on by less than <see cref="Remaining"/>.</summary>
    internal void Pass(float length) => Remaining -= length;

    /// <summary>Goes on by any length.</summary>
    internal void Skip(float length)
    {
        if (IsSolid)
        {
            return;
        }

        length %= _total;

        // The curve may begin before the origin.
        length = length < 0 ? length + _total : length;

        while (length >= Remaining)
        {
            length -= Remaining;
            Next();
        }

        Pass(length);
    }

    #endregion
}
