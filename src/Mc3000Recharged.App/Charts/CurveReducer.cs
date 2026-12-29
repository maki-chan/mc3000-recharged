using Mc3000Recharged.App.Enums;

namespace Mc3000Recharged.App.Charts;

/// <summary>
/// Turns the readings of a slot into as few points as possible, without a visible difference. The caller has to lock the history.
/// </summary>
internal sealed class CurveReducer
{
    #region Constants

    /// <summary>Readings within this width are drawn as one, in pixels.</summary>
    internal const float MaximumBlockWidth = 0.75f;

    /// <summary>If the values of a block go further beyond its first and last one, that may be a peak. In pixels.</summary>
    private const float MaximumNoise = 3;

    /// <summary>A larger difference between the first and the last value of a block is drawn as a step. In pixels.</summary>
    private const float MaximumRise = 12;

    /// <summary>How far the curve goes on beyond the edges, in pixels.</summary>
    private const float Margin = 4;

    #endregion

    #region Fields

    private readonly SlotHistory _history;
    private readonly Quantity _quantity;
    private readonly ValueSeries _series;
    private readonly PlotArea _area;
    private readonly int _count;
    private readonly LineBuilder _line = new();
    private readonly CurveSmoother _smoother;

    #endregion

    #region Constructors

    /// <param name="history">The readings.</param>
    /// <param name="quantity">Which value of the readings to draw.</param>
    /// <param name="area">Where to draw it.</param>
    /// <param name="count">The number of rows of the history to use. The later ones are ignored.</param>
    internal CurveReducer(SlotHistory history, Quantity quantity, PlotArea area, int count)
    {
        _history = history;
        _quantity = quantity;
        _count = count;
        _series = history[quantity];
        _area = area;
        _smoother = new CurveSmoother(area, quantity.Resolution, _line);
    }

    #endregion

    #region Internal Methods

    internal ReducedCurve Reduce()
    {
        if (_count == 0)
        {
            return new ReducedCurve([]);
        }

        // The shape of the curve also depends on the readings outside of the edges.
        var last = _count - 1;
        var reach = _area.GetDuration(CurveSmoother.Reach);
        var first = Math.Clamp(_history.FindFirst(_area.Start - reach) - 1, 0, last);
        var end = Math.Min(_history.FindFirst(_area.End + reach), last);
        var level = 0;

        while (IsNarrow(level + 1, first))
        {
            level++;
        }

        level = Math.Max(level, _series.GetLevel(first));

        // The blocks always begin at the same readings, no matter which part is visible. Otherwise, a moving curve would flicker.
        var index = first >> level << level;

        while (index <= end)
        {
            if (GetWidth(index, last) <= MaximumBlockWidth)
            {
                AddEnd(index, last);

                break;
            }

            level = FindLevel(level, index);
            Add(_series.GetBlock(level, index >> level), index, index + (1 << level) - 1);
            index += 1 << level;
        }

        _smoother.EndPart();

        return _line.Build().Trim(_area.Left - Margin, _area.Right + Margin);
    }

    #endregion

    #region Private Methods

    private double GetX(int index) => _area.GetWidth(_history.GetTime(index));

    /// <summary>Does not depend on the position of the curve, so the blocks stay the same while it moves.</summary>
    private double GetWidth(int first, int last) => _area.GetWidth(_history.GetTime(last) - _history.GetTime(first));

    /// <summary>Returns the level of the largest block that begins at the index and can be drawn as one.</summary>
    private int FindLevel(int level, int index)
    {
        // Old readings may have been thinned out, so that there is nothing smaller.
        var smallest = _series.GetLevel(index);
        level = Math.Max(level, smallest);

        while (index % (2 << level) == 0 && IsOne(level + 1, index))
        {
            level++;
        }

        while (level > smallest && !IsOne(level, index))
        {
            level--;
        }

        return level;
    }

    private bool IsOne(int level, int index) => IsNarrow(level, index) || _series.IsFlat(level, index >> level);

    /// <summary>Checks the block that contains the index. A block with a long gap is never narrow, so the gap stays visible.</summary>
    private bool IsNarrow(int level, int index)
    {
        var block = index >> level;

        return _series.HasBlock(level, block) && GetWidth(block << level, ((block + 1) << level) - 1) <= MaximumBlockWidth;
    }

    private void Add(ValueBlock block, int first, int last)
    {
        if (block.StartsWithGap)
        {
            _smoother.EndPart();
        }

        if (!block.IsEmpty)
        {
            AddValues(block, GetX(first), GetX(last));
        }

        if (block.EndsWithGap)
        {
            _smoother.EndPart();
        }
    }

    /// <summary>Adds the last block, which gets longer with each reading. At first, it has too few readings for a steady height.</summary>
    private void AddEnd(int first, int last)
    {
        var end = _history.SummarizeEnd(_quantity, last, _area.GetDuration(MaximumBlockWidth));
        var block = _series.Summarize(first, last);

        if (end.IsEmpty || end.Lowest.Equals(end.Highest) || block.EndsWithGap || _smoother.IsRealChange(GetHeight(end), MaximumRise))
        {
            Add(block, first, last);

            return;
        }

        if (block.StartsWithGap)
        {
            _smoother.EndPart();
        }

        _smoother.Add((GetX(first) + GetX(last)) / 2, _area.GetY(end.Mean));
    }

    private float GetHeight(ValueBlock block) => _area.GetY(block.Lowest) - _area.GetY(block.Highest);

    private void AddValues(ValueBlock block, double left, double right)
    {
        var highest = _area.GetY(block.Highest);
        var lowest = _area.GetY(block.Lowest);
        var first = _area.GetY(block.First);
        var last = _area.GetY(block.Last);
        var middle = (left + right) / 2;

        // Only possible if old readings were thinned out. Nobody knows any more when the lowest and the highest one of them were.
        var isWide = right - left > MaximumBlockWidth;

        if (block.Lowest.Equals(block.Highest))
        {
            _smoother.Add(left, first);
            _smoother.Add(right, first);
        }
        else if (_smoother.IsRealChange(Math.Max(Math.Min(first, last) - highest, lowest - Math.Max(first, last)), MaximumNoise))
        {
            // A short peak has to stay visible, however long the time range is.
            if (isWide)
            {
                _smoother.Add(left, first);
            }

            _smoother.Add(isWide ? (left + middle) / 2 : middle, block.IsLowestFirst ? lowest : highest);
            _smoother.Add(isWide ? (middle + right) / 2 : middle, block.IsLowestFirst ? highest : lowest);

            if (isWide)
            {
                _smoother.Add(right, last);
            }
        }
        else if (_smoother.IsRealChange(Math.Abs(first - last), MaximumRise))
        {
            _smoother.Add(isWide ? left : middle, first);
            _smoother.Add(isWide ? right : middle, last);
        }
        else
        {
            _smoother.Add(middle, _area.GetY(block.Mean));
        }
    }

    #endregion
}
