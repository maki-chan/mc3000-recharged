using Avalonia.Platform;
using SkiaSharp;

namespace Mc3000Recharged.App.Charts;

/// <summary>The font of the app for texts that are drawn directly. ScottPlot would use one of the system.</summary>
internal static class ChartFonts
{
    #region Constants

    private const float Size = 11.5f;

    #endregion

    #region Fields

    private static readonly SKTypeface RegularTypeface = Load("Regular");
    private static readonly SKTypeface SemiBoldTypeface = Load("SemiBold");

    #endregion

    #region Internal Methods

    internal static SKFont CreateRegular() => Create(RegularTypeface);

    internal static SKFont CreateSemiBold() => Create(SemiBoldTypeface);

    #endregion

    #region Private Methods

    private static SKFont Create(SKTypeface typeface) => new(typeface, Size) { Subpixel = true, Edging = SKFontEdging.Antialias };

    private static SKTypeface Load(string style)
    {
        using var stream = AssetLoader.Open(new Uri($"avares://Avalonia.Fonts.Inter/Assets/Inter-{style}.ttf"));

        return SKTypeface.FromStream(stream);
    }

    #endregion
}
