namespace Mc3000Recharged.App.Charts;

/// <summary>
/// A smooth curve swings a little before and after a sudden change, which looks like a dent. This removes everything from the curve that
/// rises while the values fall, or the other way round. It has no effect where the values are unsteady.
/// </summary>
internal sealed class DentRemover
{
    #region Constants

    /// <summary>From this change on, in steps, the values really go into the other direction.</summary>
    private const double MinimumReversal = 0.5;

    /// <summary>How much larger that change has to be if the values are unsteady, compared to their unsteadiness.</summary>
    private const double ReversalPerNoise = 3;

    #endregion

    #region Fields

    private readonly IReadOnlyList<(double X, double Y)> _points;
    private readonly double _step;
    private readonly CurveNoise _noise;

    #endregion

    #region Constructors

    /// <param name="points">The values in pixels.</param>
    /// <param name="step">The height of the smallest possible change in pixels.</param>
    /// <param name="noise">How unsteady the values are.</param>
    internal DentRemover(IReadOnlyList<(double X, double Y)> points, double step, CurveNoise noise)
    {
        _points = points;
        _step = step;
        _noise = noise;
    }

    #endregion

    #region Internal Methods

    /// <param name="heights">The heights of the curve. Gets the ones without dents.</param>
    /// <param name="weights">How important the height of each point is.</param>
    internal void Remove(double[] heights, double[] weights)
    {
        var result = (double[])heights.Clone();
        var turns = FindTurns(heights);
        var first = 0;

        // Between two turns, the curve only goes into one direction. 1 is down, because the heights are pixels.
        for (var number = 0; number <= turns.Count; number++)
        {
            var isLast = number == turns.Count;
            var last = isLast ? result.Length - 1 : turns[number].Index;
            var direction = isLast ? GetLastDirection(turns) : turns[number].Direction;
            Limit(result, first, last, direction);
            Straighten(result, weights, first, last, direction);
            first = last;
        }

        for (var index = 0; index < result.Length; index++)
        {
            heights[index] = double.Lerp(result[index], heights[index], Math.Min(1, _noise.GetHeight(index) / CurveSmoother.UnsteadyHeight));
        }
    }

    #endregion

    #region Private Methods

    private int GetLastDirection(List<(int Index, int Direction)> turns)
    {
        if (turns.Count > 0)
        {
            return -turns[^1].Direction;
        }

        return _points[^1].Y < _points[0].Y ? -1 : 1;
    }

    /// <summary>Finds the places where the values begin to go into the other direction, and the direction before each of them.</summary>
    private List<(int Index, int Direction)> FindTurns(double[] heights)
    {
        var result = new List<(int, int)>();
        var (lowest, highest, direction) = (0, 0, 0);

        for (var index = 1; index < _points.Count; index++)
        {
            var y = _points[index].Y;
            var minimum = _step * (MinimumReversal + (ReversalPerNoise * _noise.GetHeight(index)));
            lowest = y > _points[lowest].Y ? index : lowest;
            highest = y < _points[highest].Y ? index : highest;

            if (direction >= 0 && _points[lowest].Y - y > minimum)
            {
                result.Add((FindTurn(heights, lowest, 1), 1));
                (lowest, highest, direction) = (index, index, -1);
            }
            else if (direction <= 0 && y - _points[highest].Y > minimum)
            {
                result.Add((FindTurn(heights, highest, -1), -1));
                (lowest, highest, direction) = (index, index, 1);
            }
        }

        return result;
    }

    /// <summary>If the value stays the same for a while, the curve turns where it is already the furthest.</summary>
    private int FindTurn(double[] heights, int first, int direction)
    {
        var result = first;

        for (var index = first; index < heights.Length && _points[index].Y.Equals(_points[first].Y); index++)
        {
            result = (heights[index] - heights[result]) * direction > 0 ? index : result;
        }

        return result;
    }

    /// <summary>
    /// The curve must not go further than the values at both turns. The first and the last value always count as turns. Otherwise, the
    /// curve would change when the user moves it and a turn outside of the visible part gets too far away.
    /// </summary>
    private void Limit(double[] heights, int first, int last, int direction)
    {
        var start = _points[first].Y * direction;
        var end = _points[last].Y * direction;

        for (var index = first; index <= last; index++)
        {
            heights[index] = Math.Min(Math.Max(heights[index] * direction, start), end) * direction;
        }
    }

    /// <summary>
    /// Changes the heights as little as possible, so that they only go into one direction. Heights in the wrong order get their average
    /// (an isotonic regression).
    /// </summary>
    private static void Straighten(double[] heights, double[] weights, int first, int last, int direction)
    {
        var (start, end) = (heights[first], heights[last]);
        var levels = new Stack<(double Height, double Weight, int Count)>();

        for (var index = first; index <= last; index++)
        {
            var level = (Height: heights[index], Weight: weights[index], Count: 1);

            while (levels.TryPeek(out var before) && (before.Height - level.Height) * direction > 0)
            {
                levels.Pop();
                var weight = before.Weight + level.Weight;
                level = (((before.Height * before.Weight) + (level.Height * level.Weight)) / weight, weight, before.Count + level.Count);
            }

            levels.Push(level);
        }

        var next = last + 1;

        foreach (var (height, _, count) in levels)
        {
            next -= count;
            Array.Fill(heights, height, next, count);
        }

        heights[first] = start;
        heights[last] = end;
    }

    #endregion
}
