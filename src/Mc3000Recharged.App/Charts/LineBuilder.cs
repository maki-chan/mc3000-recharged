using SkiaSharp;

namespace Mc3000Recharged.App.Charts;

/// <summary>Collects the points of a curve from left to right, and leaves out those that are on a straight line between others.</summary>
internal sealed class LineBuilder
{
    #region Constants

    /// <summary>How far a point may be away from the line that replaces it, in pixels. More than this would be visible as corners.</summary>
    private const float Tolerance = 0.03f;

    #endregion

    #region Fields

    private readonly List<IReadOnlyList<SKPoint>> _parts = [];

    /// <summary>The part that is not finished yet. Null in a gap.</summary>
    private List<SKPoint>? _part;

    /// <summary>The last point of the part.</summary>
    private SKPoint _anchor;

    /// <summary>The latest point. It only belongs to the part if the next one is not on the same line.</summary>
    private SKPoint _candidate;

    /// <summary>The slopes from the last point of the part that come close enough to all points since then.</summary>
    private (double Lowest, double Highest) _slopes;

    #endregion

    #region Internal Methods

    internal void Add(SKPoint point)
    {
        if (_part is null)
        {
            _part = [];
            Keep(_part, point);

            return;
        }

        if (point == _candidate || TryExtend(point))
        {
            return;
        }

        if (_candidate != _anchor)
        {
            Keep(_part, _candidate);
        }

        // A point directly above or below the last one has no slope.
        if (!TryExtend(point))
        {
            Keep(_part, point);
        }
    }

    /// <summary>Leaves a gap before the next point.</summary>
    internal void EndPart()
    {
        if (_part is null)
        {
            return;
        }

        if (_candidate != _anchor)
        {
            Keep(_part, _candidate);
        }

        _parts.Add(_part);
        _part = null;
    }

    internal ReducedCurve Build()
    {
        EndPart();

        return new ReducedCurve(_parts);
    }

    #endregion

    #region Private Methods

    /// <summary>Returns true if one straight line from the last point of the part replaces all points up to this one.</summary>
    private bool TryExtend(SKPoint point)
    {
        var distance = (double)point.X - _anchor.X;
        var slope = (point.Y - _anchor.Y) / distance;

        if (distance <= 0 || slope < _slopes.Lowest || slope > _slopes.Highest)
        {
            return false;
        }

        _slopes = (Math.Max(_slopes.Lowest, slope - (Tolerance / distance)), Math.Min(_slopes.Highest, slope + (Tolerance / distance)));
        _candidate = point;

        return true;
    }

    private void Keep(List<SKPoint> part, SKPoint point)
    {
        part.Add(point);
        _anchor = point;
        _candidate = point;
        _slopes = (double.NegativeInfinity, double.PositiveInfinity);
    }

    #endregion
}
