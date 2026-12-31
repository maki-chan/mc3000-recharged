using Mc3000Recharged.App.Charts;
using SkiaSharp;

namespace Mc3000Recharged.App.ChartTests;

/// <summary>Compares the triangles with the lines of Skia.</summary>
public sealed class CurveMeshTests
{
    #region Constants

    private const int Width = 400;
    private const int Height = 200;
    private const float LineWidth = 2.2f;

    #endregion

    #region Fields

    private static readonly float[] Dashes = [8, 4];

    #endregion

    #region Public Methods

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Draw_Curve_LooksLikeALine(bool hasDashes)
    {
        SKPoint[] points = [.. Enumerable.Range(0, 381).Select(x => new SKPoint(10 + x, 100 + (60 * MathF.Sin(x / 25f))))];

        using var mesh = DrawMesh(points, hasDashes ? Dashes : []);
        using var line = DrawLine(points, hasDashes ? Dashes : []);

        GetInk(line).Should().BeGreaterThan(500);
        GetDifference(mesh, line).Should().BeLessThan(0.08);
    }

    [Fact]
    public void Draw_Corners_AreComplete()
    {
        SKPoint[] points = [new(20, 180), new(20.5f, 20), new(120, 20), new(120, 180), new(220, 180), new(240, 20), new(260, 180), new(380, 180)];

        using var mesh = DrawMesh(points, []);
        using var line = DrawLine(points, []);

        GetDifference(mesh, line).Should().BeLessThan(0.08);
    }

    [Fact]
    public void Draw_ManyPeaksWithinAPixel_FillsTheArea()
    {
        SKPoint[] points = [.. Enumerable.Range(0, 3001).Select(index => new SKPoint(50 + (index / 10f), index % 2 == 0 ? 50 : 150))];

        using var mesh = DrawMesh(points, Dashes);

        for (var x = 52; x < 348; x++)
        {
            mesh.GetPixel(x, 51).Should().Be(SKColors.Black);
            mesh.GetPixel(x, 100).Should().Be(SKColors.Black);
            mesh.GetPixel(x, 149).Should().Be(SKColors.Black);
        }

        mesh.GetPixel(200, 46).Should().Be(SKColors.White);
        mesh.GetPixel(45, 100).Should().Be(SKColors.White);
    }

    [Fact]
    public void Draw_MoreVerticesThanAnIndexCanHave_HasNoGaps()
    {
        SKPoint[] points = [.. Enumerable.Range(0, 40_001).Select(index => new SKPoint(10 + (index * 380 / 40_000f), 100))];

        // Too close to each other would be skipped, so it goes up and down slowly.
        points = [.. points.Select((point, index) => new SKPoint(point.X, 100 + (index / 200 % 2 == 0 ? index % 200 : 200 - (index % 200)) / 4f))];

        using var mesh = DrawMesh(points, []);
        using var line = DrawLine(points, []);

        GetDifference(mesh, line).Should().BeLessThan(0.08);
    }

    [Fact]
    public void Draw_SinglePosition_DrawsNothing()
    {
        using var mesh = DrawMesh([new SKPoint(100, 100), new SKPoint(100, 100)], []);

        GetInk(mesh).Should().Be(0);
    }

    #endregion

    #region Private Methods

    private static SKBitmap DrawMesh(IReadOnlyList<SKPoint> points, IReadOnlyList<float> dashes)
    {
        using var mesh = new CurveMesh(SKColors.Black, LineWidth);
        mesh.Add(points, dashes, 0);
        mesh.Complete();
        var bitmap = new SKBitmap(Width, Height);
        using var canvas = CreateCanvas(bitmap);
        mesh.Draw(canvas);

        return bitmap;
    }

    private static SKBitmap DrawLine(SKPoint[] points, IReadOnlyList<float> dashes)
    {
        using var path = new SKPath();
        path.AddPoly(points, close: false);
        using var effect = dashes.Count > 0 ? SKPathEffect.CreateDash([.. dashes], 0) : null;
        using var paint = new SKPaint();
        paint.IsAntialias = true;
        paint.IsStroke = true;
        paint.StrokeWidth = LineWidth;
        paint.StrokeJoin = SKStrokeJoin.Round;
        paint.PathEffect = effect;
        var bitmap = new SKBitmap(Width, Height);
        using var canvas = CreateCanvas(bitmap);
        canvas.DrawPath(path, paint);

        return bitmap;
    }

    private static SKCanvas CreateCanvas(SKBitmap bitmap)
    {
        var canvas = new SKCanvas(bitmap);
        canvas.Clear(SKColors.White);

        return canvas;
    }

    /// <summary>Returns how many pixels are covered.</summary>
    private static double GetInk(SKBitmap bitmap) => bitmap.Pixels.Sum(pixel => byte.MaxValue - pixel.Red) / (double)byte.MaxValue;

    /// <summary>Returns the difference of all pixels, compared with those of the line.</summary>
    private static double GetDifference(SKBitmap mesh, SKBitmap line)
    {
        var difference = mesh.Pixels.Zip(line.Pixels, (first, second) => Math.Abs(first.Red - second.Red)).Sum() / (double)byte.MaxValue;

        return difference / GetInk(line);
    }

    #endregion
}
