using SkiaSharp;

namespace Mc3000Recharged.App.Charts;

/// <summary>
/// The charger rounds its values, for example to 1 mV. So a slowly changing value would look like stairs when the user zooms in. This
/// draws the smoothest curve that is still close to all values: the longer a part is almost straight, the stiffer the curve is there. It
/// never leaves the typical value of a few readings by more than two steps of the charger or two pixels, and larger changes stay as sharp
/// as they are.
/// </summary>
internal sealed class CurveSmoother
{
    #region Constants

    /// <summary>How far the shape of the curve depends on its surroundings, in pixels.</summary>
    internal const double Reach = 400;

    /// <summary>A constant value gets a point at least every few pixels, so that the curve can bend there.</summary>
    private const double PointDistance = 4;

    /// <summary>Points that are closer together become one.</summary>
    private const double MinimumDistance = 0.3;

    /// <summary>Between points that are further apart, the curve is drawn with several short lines.</summary>
    private const double MaximumLineLength = 6;

    /// <summary>The stiffness is a length in pixels. Changes that are much shorter disappear.</summary>
    private const double MaximumStiffness = 100;

    /// <summary>The stiffness compared to the distance of the points, which is enough for values that are rounded up and down.</summary>
    private const double StiffnessPerDistance = 3;

    /// <summary>The stiffness compared to the distance in both directions within which the values are on a straight line.</summary>
    private const double StiffnessPerReach = 0.4;

    /// <summary>How much further away the values are that are compared next.</summary>
    private const double ReachFactor = 1.6;

    /// <summary>A smaller step is not visible, but the corners between long lines would be.</summary>
    private const double MinimumStep = 1;

    /// <summary>
    /// If the typical values of several places are on a line within this many steps, they belong to the same smooth curve. A little more
    /// than two, because the heights are not exact.
    /// </summary>
    private const double MaximumNoise = 2.02;

    /// <summary>
    /// A single value may be this many steps away from the ones around it, because the last digit is not steady. That must not cause a
    /// corner or a jump in the curve.
    /// </summary>
    private const double MaximumOutlier = 6;

    /// <summary>The number of values before and after a point that decide about its typical value.</summary>
    private const int TypicalNeighbors = 2;

    /// <summary>From this distance to a value on, in steps, the curve is pulled towards it.</summary>
    private const double FreeSteps = 1.25;

    private const int MaximumPulls = 2;
    private const int PullExponent = 8;

    #endregion

    #region Fields

    private readonly LineBuilder _line;

    /// <summary>The height of the smallest possible change in pixels.</summary>
    private readonly double _step;

    /// <summary>The largest difference between typical values in pixels that is not a real change.</summary>
    private readonly double _noise;

    /// <summary>The largest difference of a single value in pixels that is not a real change.</summary>
    private readonly double _outlier;

    /// <summary>The distance from the first reading to the left edge of the picture.</summary>
    private readonly double _offset;

    private readonly double _left;
    private readonly double _right;

    /// <summary>The points since the last gap or vertical line.</summary>
    private readonly List<(double X, double Y)> _points = [];

    /// <summary>The typical value at each point, without outliers. It is only used to find out where the curve has to bend.</summary>
    private double[] _typical = [];

    #endregion

    #region Constructors

    /// <param name="area">Where to draw the curve.</param>
    /// <param name="resolution">The smallest possible change of a value.</param>
    /// <param name="line">Gets the smooth points.</param>
    internal CurveSmoother(PlotArea area, double resolution, LineBuilder line)
    {
        _line = line;
        _step = Math.Max(area.GetY(0) - area.GetY(resolution), MinimumStep);
        _noise = _step * MaximumNoise;
        _outlier = _step * MaximumOutlier;
        _offset = area.Left - area.GetWidth(area.Start);
        _left = area.GetWidth(area.Start) - Reach;
        _right = area.GetWidth(area.End) + Reach;
    }

    #endregion

    #region Internal Methods

    /// <param name="x">The width of the time since the first reading in pixels, which does not depend on the visible part.</param>
    /// <param name="y">The height in pixels.</param>
    internal void Add(double x, double y)
    {
        if (_points.Count > 0)
        {
            var last = _points[^1];

            if (x - last.X < MinimumDistance)
            {
                if (Math.Abs(y - last.Y) <= _outlier)
                {
                    _points[^1] = ((last.X + x) / 2, (last.Y + y) / 2);

                    return;
                }

                Draw();
            }
            else if (y.Equals(last.Y))
            {
                AddConstant(x, y);

                return;
            }
        }

        _points.Add((x, y));
    }

    /// <summary>Returns true if a difference is too large for an unsteady last digit.</summary>
    /// <param name="height">The difference in pixels.</param>
    /// <param name="minimum">Smaller differences are never large enough to be seen, in pixels.</param>
    internal bool IsRealChange(double height, double minimum) => height > Math.Max(minimum, _outlier);

    /// <summary>Leaves a gap before the next point.</summary>
    internal void EndPart()
    {
        if (_points.Count > 0)
        {
            Draw();
        }

        _line.EndPart();
    }

    #endregion

    #region Private Methods

    /// <summary>Goes on with the last value up to a position.</summary>
    private void AddConstant(double x, double y)
    {
        var first = _points[^1].X;

        if (first < _left && x > _left)
        {
            _points[^1] = (_left, y);
            first = _left;
        }

        var last = Math.Max(first, Math.Min(x, _right));

        // Always at the same positions of the curve, no matter which part of it is visible.
        for (var position = (Math.Floor(first / PointDistance) + 1) * PointDistance; position < last; position += PointDistance)
        {
            if (position - first >= MinimumDistance && last - position >= MinimumDistance)
            {
                _points.Add((position, y));
            }
        }

        _points.Add((Math.Max(last, first + MinimumDistance), y));
    }

    private void Draw()
    {
        _typical = FindTypicalValues();
        var stiffness = FindStiffness();
        var heights = Smooth(stiffness);

        for (var index = 0; index < heights.Length; index++)
        {
            if (index > 0)
            {
                DrawCurve(heights, stiffness, index - 1);
            }

            _line.Add(new SKPoint((float)(_points[index].X + _offset), (float)heights[index]));
        }

        _points.Clear();
    }

    /// <summary>Draws a long line between two points as a curve that has the same slopes there as its neighbors.</summary>
    private void DrawCurve(double[] heights, double[] stiffness, int index)
    {
        var width = _points[index + 1].X - _points[index].X;

        if (width <= MaximumLineLength)
        {
            return;
        }

        var (first, last) = (heights[index], heights[index + 1]);
        var firstRise = FindSlope(heights, stiffness, index, index) * width;
        var lastRise = FindSlope(heights, stiffness, index + 1, index) * width;
        var count = (int)Math.Ceiling(width / PointDistance);

        for (var number = 1; number < count; number++)
        {
            // A cubic Hermite spline.
            var x = (double)number / count;
            var rest = 1 - x;
            var y = (first * rest * rest * (1 + (2 * x))) + (last * x * x * (3 - (2 * x))) + (x * rest * ((firstRise * rest) - (lastRise * x)));
            _line.Add(new SKPoint((float)(_points[index].X + (x * width) + _offset), (float)y));
        }
    }

    /// <summary>Returns the slope at a point, or the one of the line after another point if there is a corner.</summary>
    private double FindSlope(double[] heights, double[] stiffness, int index, int lineIndex)
    {
        if (stiffness[index] <= 0)
        {
            return GetSlope(lineIndex);
        }

        var before = _points[index].X - _points[index - 1].X;
        var after = _points[index + 1].X - _points[index].X;

        return ((GetSlope(index - 1) * after) + (GetSlope(index) * before)) / (before + after);

        double GetSlope(int start) => (heights[start + 1] - heights[start]) / (_points[start + 1].X - _points[start].X);
    }

    /// <summary>
    /// Returns the median of a few values around each point. Unlike an average, it keeps the position and the height of a jump. A value
    /// that is far away from the others stays as it is, because it is a real peak.
    /// </summary>
    private double[] FindTypicalValues()
    {
        var result = new double[_points.Count];
        Span<double> values = stackalloc double[(2 * TypicalNeighbors) + 1];

        for (var index = 0; index < result.Length; index++)
        {
            // The same number on both sides, because otherwise a rising curve would look flat at its ends.
            var neighbors = Math.Min(TypicalNeighbors, Math.Min(index, result.Length - 1 - index));
            var used = values[..((2 * neighbors) + 1)];

            for (var offset = -neighbors; offset <= neighbors; offset++)
            {
                used[neighbors + offset] = _points[index + offset].Y;
            }

            used.Sort();
            var value = _points[index].Y;
            result[index] = Math.Abs(value - used[neighbors]) > _outlier ? value : used[neighbors];
        }

        return result;
    }

    /// <summary>Returns how stiff the curve is at each point. At 0, it may have a corner.</summary>
    private double[] FindStiffness()
    {
        var result = new double[_points.Count];
        var reaches = FindReaches();

        for (var index = 1; index < _points.Count - 1; index++)
        {
            var before = _points[index - 1].X;
            var width = _points[index + 1].X - before;
            var line = double.Lerp(_typical[index - 1], _typical[index + 1], (_points[index].X - before) / width);

            if (Math.Abs(_typical[index] - line) <= _noise)
            {
                var stiffness = Math.Max(width / 2 * StiffnessPerDistance, reaches[index] * StiffnessPerReach);
                result[index] = Math.Min(MaximumStiffness, stiffness);
            }
        }

        return result;
    }

    /// <summary>Finds out for each point how far the values around it are on a straight line, apart from their noise.</summary>
    private double[] FindReaches()
    {
        var result = new double[_points.Count];
        var bends = new double[_points.Count];
        var isEnded = new bool[_points.Count];
        var highest = Math.Min(MaximumStiffness / StiffnessPerReach, (_points[^1].X - _points[0].X) / 2);
        var before = 0d;

        for (var reach = PointDistance; reach <= highest; reach *= ReachFactor)
        {
            CompareNeighbors(reach, before, result, bends, isEnded);
            before = reach;
        }

        return result;
    }

    /// <summary>Compares each point with the middle between the values on both sides of it.</summary>
    /// <param name="reach">The distance to these values.</param>
    /// <param name="previousReach">The distance that was compared before.</param>
    /// <param name="reaches">Gets the largest distance at which each point is on the line.</param>
    /// <param name="bends">The difference between each point and the line at the previous distance.</param>
    /// <param name="isEnded">True for the points that are already finished.</param>
    private void CompareNeighbors(double reach, double previousReach, double[] reaches, double[] bends, bool[] isEnded)
    {
        var (first, center, last) = (0, 0, 0);

        for (var index = 0; index < _points.Count; index++)
        {
            if (isEnded[index])
            {
                continue;
            }

            // Close to the ends there are no values on one side, so the closest possible place counts.
            var x = Math.Clamp(_points[index].X, _points[0].X + reach, _points[^1].X - reach);
            var bend = Math.Abs(FindValue(x, ref center) - ((FindValue(x - reach, ref first) + FindValue(x + reach, ref last)) / 2));

            if (bend <= _noise)
            {
                (reaches[index], bends[index]) = (reach, bend);
            }
            else
            {
                // Between both distances, so that the stiffness does not jump.
                reaches[index] = double.Lerp(previousReach, reach, (_noise - bends[index]) / (bend - bends[index]));
                isEnded[index] = true;
            }
        }
    }

    /// <summary>Returns the value at a position between the points.</summary>
    /// <param name="x">The position, which must not be lower than the one before.</param>
    /// <param name="index">The last point before the position. It is only moved forward.</param>
    private double FindValue(double x, ref int index)
    {
        while (index < _points.Count - 2 && _points[index + 1].X <= x)
        {
            index++;
        }

        var (first, second) = (_points[index].X, _points[index + 1].X);

        return double.Lerp(_typical[index], _typical[index + 1], (x - first) / (second - first));
    }

    /// <summary>Returns the heights of the smooth curve.</summary>
    private double[] Smooth(double[] stiffness)
    {
        var weights = new double[_points.Count];

        for (var index = 0; index < weights.Length; index++)
        {
            weights[index] = (_points[Math.Min(index + 1, weights.Length - 1)].X - _points[Math.Max(index - 1, 0)].X) / 2;
        }

        if (weights.Length < 3)
        {
            return [.. _points.Select(point => point.Y)];
        }

        var heights = Solve(weights, stiffness);

        for (var pull = 0; pull < MaximumPulls && Pull(weights, heights); pull++)
        {
            heights = Solve(weights, stiffness);
        }

        for (var index = 0; index < heights.Length; index++)
        {
            heights[index] = Math.Clamp(heights[index], _typical[index] - _noise, _typical[index] + _noise);
        }

        return heights;
    }

    /// <summary>Gives more weight to the points that are too far away from the curve. Returns false if there are none.</summary>
    private bool Pull(double[] weights, double[] heights)
    {
        var hasChanged = false;

        for (var index = 0; index < weights.Length; index++)
        {
            var distance = Math.Abs(heights[index] - _typical[index]) / (_step * FreeSteps);

            if (distance > 1)
            {
                weights[index] *= Math.Pow(distance, PullExponent);
                hasChanged = true;
            }
        }

        return hasChanged;
    }

    /// <summary>
    /// Finds the heights with the smallest sum of all squared distances to the points and all squared curvatures (a Whittaker smoother).
    /// Each height only depends directly on two neighbors on each side, so the time is proportional to the number of points.
    /// </summary>
    private double[] Solve(double[] weights, double[] stiffness)
    {
        // The matrix is symmetric, so one half of its five diagonals is enough.
        var count = weights.Length;
        var middle = (double[])weights.Clone();
        var next = new double[count];
        var afterNext = new double[count];
        var result = new double[count];

        for (var index = 1; index < count - 1; index++)
        {
            var before = _points[index].X - _points[index - 1].X;
            var after = _points[index + 1].X - _points[index].X;
            var width = before + after;
            var first = 2 / (before * width);
            var last = 2 / (after * width);
            var center = -first - last;
            var square = stiffness[index] * stiffness[index];
            var factor = square * square * width / 2;
            middle[index - 1] += factor * first * first;
            middle[index] += factor * center * center;
            middle[index + 1] += factor * last * last;
            next[index - 1] += factor * first * center;
            next[index] += factor * center * last;
            afterNext[index - 1] += factor * first * last;
        }

        // Cholesky decomposition without roots, and the first substitution.
        for (var index = 0; index < count; index++)
        {
            result[index] = weights[index] * _points[index].Y;

            if (index > 1)
            {
                var ratio = afterNext[index - 2] / middle[index - 2];
                middle[index] -= ratio * afterNext[index - 2];
                result[index] -= ratio * result[index - 2];
            }

            if (index > 0)
            {
                var ratio = next[index - 1] / middle[index - 1];
                middle[index] -= ratio * next[index - 1];
                next[index] -= ratio * afterNext[index - 1];
                result[index] -= ratio * result[index - 1];
            }
        }

        for (var index = count - 1; index >= 0; index--)
        {
            var sum = result[index];
            sum -= index + 1 < count ? next[index] * result[index + 1] : 0;
            sum -= index + 2 < count ? afterNext[index] * result[index + 2] : 0;
            result[index] = sum / middle[index];
        }

        return result;
    }

    #endregion
}
