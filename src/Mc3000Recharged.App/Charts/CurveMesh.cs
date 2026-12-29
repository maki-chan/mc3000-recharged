using SkiaSharp;

namespace Mc3000Recharged.App.Charts;

/// <summary>
/// A curve as triangles. Skia needs a long time for lines that go up and down hundreds of times, above all if they have dashes.
/// Triangles are drawn many times faster. The edges fade out within one pixel, so they look as smooth as those of a normal line.
/// </summary>
internal sealed class CurveMesh : IDisposable
{
    #region Constants

    /// <summary>Half of the width of the edge that fades out.</summary>
    private const float HalfEdge = 0.5f;

    /// <summary>If a line goes up and down several times within this width, there is no background left between, in pixels.</summary>
    private const float FilledWidth = 2;

    /// <summary>How many times the line has to pass all heights within this width.</summary>
    private const float FilledPasses = 3;

    /// <summary>Below this cosine of the angle between two pieces, the line has a corner.</summary>
    private const float CornerCosine = 0.3f;

    /// <summary>Shorter pieces have no reliable direction, in pixels.</summary>
    private const float ShortestPiece = 0.02f;

    private const int VerticesPerSection = 4;

    /// <summary>One index of a triangle has 16 bits.</summary>
    private const int MaximumVertices = ushort.MaxValue - (4 * VerticesPerSection);

    #endregion

    #region Fields

    private readonly List<SKVertices> _finished = [];
    private readonly List<SKPoint> _positions = [];
    private readonly List<SKColor> _colors = [];
    private readonly List<ushort> _indices = [];
    private readonly List<SKPoint> _line = [];
    private readonly SKColor _color;
    private readonly float _halfWidth;

    #endregion

    #region Constructors

    /// <param name="color">Should be opaque, because some triangles overlap.</param>
    /// <param name="width">The width of the line in pixels.</param>
    internal CurveMesh(SKColor color, float width)
    {
        _color = color;
        _halfWidth = width / 2;
    }

    #endregion

    #region Public Methods

    public void Dispose()
    {
        foreach (var vertices in _finished)
        {
            vertices.Dispose();
        }

        _finished.Clear();
    }

    #endregion

    #region Internal Methods

    /// <summary>Adds a curve without gaps.</summary>
    /// <param name="points">From left to right.</param>
    /// <param name="dashes">The lengths of the dashes and the gaps between them. Empty for a solid line.</param>
    /// <param name="offset">How much of the pattern has already passed at the beginning.</param>
    internal void Add(IReadOnlyList<SKPoint> points, IReadOnlyList<float> dashes, float offset)
    {
        var pattern = new DashPattern(dashes, offset);
        _line.Clear();
        _line.Add(points[0]);

        for (var index = 0; index < points.Count - 1;)
        {
            var last = FindFilledEnd(points, index, out var lowest, out var highest, out var length);

            if (last > index)
            {
                EndLine();
                AddRectangle(new SKRect(points[index].X, lowest, points[last].X, highest));
                pattern.Skip(length);
                index = last;
                _line.Add(points[index]);
            }
            else
            {
                AddPiece(points[index], points[index + 1], pattern);
                index++;
            }
        }

        EndLine();
    }

    /// <summary>Has to be called after the last curve.</summary>
    internal void Complete()
    {
        if (_indices.Count > 0)
        {
            _finished.Add(SKVertices.CreateCopy(SKVertexMode.Triangles, [.. _positions], null, [.. _colors], [.. _indices]));
        }

        _positions.Clear();
        _colors.Clear();
        _indices.Clear();
    }

    internal void Draw(SKCanvas canvas)
    {
        using var paint = new SKPaint();

        foreach (var vertices in _finished)
        {
            // Only the colors of the vertices count.
            canvas.DrawVertices(vertices, SKBlendMode.Dst, paint);
        }
    }

    #endregion

    #region Private Methods

    /// <summary>Returns the last point of a piece that fills everything between its lowest and highest one, or the first point.</summary>
    private static int FindFilledEnd(IReadOnlyList<SKPoint> points, int first, out float top, out float bottom, out float length)
    {
        top = bottom = points[first].Y;
        length = 0;
        var last = first;

        while (last + 1 < points.Count && points[last + 1].X - points[first].X <= FilledWidth)
        {
            last++;
            top = Math.Min(top, points[last].Y);
            bottom = Math.Max(bottom, points[last].Y);
            length += Math.Abs(points[last].Y - points[last - 1].Y);
        }

        return bottom - top > FilledWidth && length >= FilledPasses * (bottom - top) ? last : first;
    }

    private void AddPiece(SKPoint first, SKPoint second, DashPattern pattern)
    {
        var length = SKPoint.Distance(first, second);
        var position = 0f;

        while (!pattern.IsSolid && length - position > pattern.Remaining)
        {
            position += pattern.Remaining;
            var point = first + new SKPoint((second.X - first.X) * position / length, (second.Y - first.Y) * position / length);

            if (pattern.IsVisible)
            {
                _line.Add(point);
                EndLine();
            }

            pattern.Next();
            _line.Clear();
            _line.Add(point);
        }

        pattern.Pass(length - position);

        if (pattern.IsVisible)
        {
            _line.Add(second);
        }
    }

    /// <summary>Turns the collected points into triangles.</summary>
    private void EndLine()
    {
        var hasStarted = false;
        var direction = default(SKPoint);
        var start = _line.FirstOrDefault();

        foreach (var point in _line.Skip(1))
        {
            var length = SKPoint.Distance(start, point);

            if (length < ShortestPiece)
            {
                continue;
            }

            var next = new SKPoint((point.X - start.X) / length, (point.Y - start.Y) / length);

            if (hasStarted)
            {
                AddJoint(start, direction, next);
            }
            else
            {
                AddEnd(start, next, isStart: true, extension: 0);
            }

            hasStarted = true;
            (start, direction) = (point, next);
        }

        if (hasStarted)
        {
            AddEnd(start, direction, isStart: false, extension: 0);
        }

        _line.Clear();
    }

    private void AddJoint(SKPoint point, SKPoint before, SKPoint after)
    {
        var cosine = (before.X * after.X) + (before.Y * after.Y);

        if (cosine < CornerCosine)
        {
            // Both pieces overlap a little, so that the corner is complete.
            AddEnd(point, before, isStart: false, _halfWidth);
            AddEnd(point, after, isStart: true, _halfWidth);

            return;
        }

        var normal = new SKPoint(-(before.Y + after.Y) / (1 + cosine), (before.X + after.X) / (1 + cosine));
        AddSection(point, normal, isVisible: true, isConnected: true);
    }

    /// <summary>Adds the first or the last edge of a line.</summary>
    private void AddEnd(SKPoint point, SKPoint direction, bool isStart, float extension)
    {
        var normal = new SKPoint(-direction.Y, direction.X);
        var sign = isStart ? -1 : 1;
        var outer = (extension + HalfEdge) * sign;
        var inner = (extension - HalfEdge) * sign;
        AddSection(Move(point, direction, isStart ? outer : inner), normal, isVisible: !isStart, isConnected: !isStart);
        AddSection(Move(point, direction, isStart ? inner : outer), normal, isVisible: isStart, isConnected: true);
    }

    private static SKPoint Move(SKPoint point, SKPoint direction, float distance)
    {
        return new SKPoint(point.X + (direction.X * distance), point.Y + (direction.Y * distance));
    }

    private void AddRectangle(SKRect area)
    {
        var middle = area.MidY;
        var halfHeight = (area.Height / 2) + _halfWidth;
        var down = new SKPoint(0, 1);
        AddSection(new SKPoint(area.Left - _halfWidth - HalfEdge, middle), down, isVisible: false, isConnected: false, halfHeight);
        AddSection(new SKPoint(area.Left - _halfWidth + HalfEdge, middle), down, isVisible: true, isConnected: true, halfHeight);
        AddSection(new SKPoint(area.Right + _halfWidth - HalfEdge, middle), down, isVisible: true, isConnected: true, halfHeight);
        AddSection(new SKPoint(area.Right + _halfWidth + HalfEdge, middle), down, isVisible: false, isConnected: true, halfHeight);
    }

    /// <summary>Adds the four points across the line at one position, and connects them with the ones before.</summary>
    private void AddSection(SKPoint point, SKPoint normal, bool isVisible, bool isConnected, float? halfWidth = null)
    {
        if (_positions.Count >= MaximumVertices)
        {
            StartAgain(isConnected);
        }

        var outer = (halfWidth ?? _halfWidth) + HalfEdge;
        var inner = outer - (2 * HalfEdge);
        var transparent = _color.WithAlpha(0);
        var color = isVisible ? _color : transparent;
        AddVertex(Move(point, normal, -outer), transparent);
        AddVertex(Move(point, normal, -inner), color);
        AddVertex(Move(point, normal, inner), color);
        AddVertex(Move(point, normal, outer), transparent);

        if (!isConnected)
        {
            return;
        }

        var before = _positions.Count - (2 * VerticesPerSection);
        var here = _positions.Count - VerticesPerSection;

        for (var index = 0; index < VerticesPerSection - 1; index++)
        {
            _indices.Add((ushort)(before + index));
            _indices.Add((ushort)(before + index + 1));
            _indices.Add((ushort)(here + index));
            _indices.Add((ushort)(here + index));
            _indices.Add((ushort)(before + index + 1));
            _indices.Add((ushort)(here + index + 1));
        }
    }

    /// <summary>Goes on with new vertices, beginning with the last ones if they are still needed.</summary>
    private void StartAgain(bool isConnected)
    {
        var positions = _positions[^VerticesPerSection..];
        var colors = _colors[^VerticesPerSection..];
        Complete();

        if (isConnected)
        {
            _positions.AddRange(positions);
            _colors.AddRange(colors);
        }
    }

    private void AddVertex(SKPoint position, SKColor color)
    {
        _positions.Add(position);
        _colors.Add(color);
    }

    #endregion
}
