namespace Mc3000Recharged.App.Charts;

/// <summary>
/// Finds out how unsteady the values of a curve are, and where they jump. Values that only change because the battery does must not be
/// smoothed as much as values with an unsteady last digit. Otherwise, the curve would have dents next to a pause that nobody measured.
/// </summary>
internal sealed class CurveNoise
{
    #region Constants

    /// <summary>The number of changes before and after a value that decide how unsteady it is.</summary>
    private const int Neighbors = 7;

    /// <summary>A pause causes up to three reversals close to each other. Only more of them mean that the values are unsteady.</summary>
    private const int RealReversals = 3;

    /// <summary>The number of values before and after another one over which its unsteadiness is averaged.</summary>
    private const int AverageNeighbors = 2;

    /// <summary>The number of changes before and after a jump that it is compared with.</summary>
    private const int JumpNeighbors = 3;

    /// <summary>How much larger a jump is than the changes around it.</summary>
    private const double JumpFactor = 4;

    #endregion

    #region Fields

    private readonly IReadOnlyList<(double X, double Y)> _points;
    private readonly double _step;
    private readonly bool[] _isEdge;
    private readonly double[] _heights;

    #endregion

    #region Constructors

    /// <param name="points">The values in pixels.</param>
    /// <param name="step">The height of the smallest possible change in pixels.</param>
    /// <param name="outlier">A smaller change is never a jump, in pixels.</param>
    internal CurveNoise(IReadOnlyList<(double X, double Y)> points, double step, double outlier)
    {
        _points = points;
        _step = step;
        _isEdge = new bool[points.Count];
        _heights = new double[points.Count];
        FindEdges(outlier);
        FindHeights();
    }

    #endregion

    #region Internal Methods

    /// <summary>Returns true for the last value before a jump and the first one after it.</summary>
    internal bool IsEdge(int index) => _isEdge[index];

    /// <summary>Returns how far the values around a point usually jump back and forth, in steps. 0 if they do not.</summary>
    internal double GetHeight(int index) => _heights[index];

    #endregion

    #region Private Methods

    private double GetChange(int index) => _points[index].Y - _points[index - 1].Y;

    private void FindEdges(double outlier)
    {
        Span<double> changes = stackalloc double[2 * JumpNeighbors];

        for (var index = 1; index < _isEdge.Length; index++)
        {
            var jump = Math.Abs(GetChange(index));

            if (jump <= outlier)
            {
                continue;
            }

            var count = 0;

            for (var other = Math.Max(1, index - JumpNeighbors); other <= Math.Min(_isEdge.Length - 1, index + JumpNeighbors); other++)
            {
                if (other != index)
                {
                    changes[count++] = Math.Abs(GetChange(other));
                }
            }

            var used = changes[..count];
            used.Sort();

            if (count > 0 && jump > JumpFactor * used[count / 2])
            {
                _isEdge[index - 1] = true;
                _isEdge[index] = true;
            }
        }
    }

    /// <summary>Looks at the values between two jumps separately, because a pause can be steadier than the charging before it.</summary>
    private void FindHeights()
    {
        var first = 0;

        for (var index = 1; index <= _heights.Length; index++)
        {
            if (index == _heights.Length || (_isEdge[index] && _isEdge[index - 1]))
            {
                FindHeights(first, index);
                first = index;
            }
        }
    }

    /// <param name="first">The first point.</param>
    /// <param name="end">The point after the last one.</param>
    private void FindHeights(int first, int end)
    {
        // A value that stays the same for a while counts only once.
        var starts = new List<int>();

        for (var index = first; index < end; index++)
        {
            if (index == first || !GetChange(index).Equals(0))
            {
                starts.Add(index);
            }
        }

        var typical = FindTypicalReversals(FindReversals(starts));
        starts.Add(end);

        for (var number = 0; number < typical.Length; number++)
        {
            var from = Math.Max(0, number - AverageNeighbors);
            var to = Math.Min(typical.Length - 1, number + AverageNeighbors);
            var sum = 0d;

            for (var other = from; other <= to; other++)
            {
                sum += typical[other];
            }

            Array.Fill(_heights, sum / (to - from + 1), starts[number], starts[number + 1] - starts[number]);
        }
    }

    /// <summary>Returns for each value how far it is beyond both the one before and the one after it, in steps.</summary>
    private double[] FindReversals(List<int> starts)
    {
        var result = new double[starts.Count];

        for (var number = 1; number < result.Length - 1; number++)
        {
            var before = GetChange(starts[number]);
            var after = GetChange(starts[number + 1]);
            result[number] = before * after < 0 ? Math.Min(Math.Abs(before), Math.Abs(after)) / _step : 0;
        }

        return result;
    }

    /// <summary>Returns the height of the reversals around each value, without the largest ones, because these can be real.</summary>
    private static double[] FindTypicalReversals(double[] reversals)
    {
        const int width = (2 * Neighbors) + 1;
        var result = new double[reversals.Length];
        Span<double> sorted = stackalloc double[width];

        for (var number = 0; number < result.Length; number++)
        {
            // Close to the ends, there are more values on the other side.
            var first = Math.Max(0, Math.Min(number - Neighbors, result.Length - width));
            var used = sorted[..Math.Min(width, result.Length)];
            reversals.AsSpan(first, used.Length).CopyTo(used);
            used.Sort();

            // The average of two of them is steadier while the values change.
            var last = used.Length - 1 - RealReversals;
            result[number] = last > 0 ? (used[last] + used[last - 1]) / 2 : 0;
        }

        return result;
    }

    #endregion
}
