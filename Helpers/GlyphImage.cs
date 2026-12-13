using System.Globalization;
using System.Windows.Media;

namespace GamerRadio.Helpers;

/// <summary>Renders an icon-font glyph to an ImageSource (taskbar thumbnail buttons need images).</summary>
public static class GlyphImage
{
    public const char Previous = '\uE892';
    public const char Play = '\uE768';
    public const char Pause = '\uE769';
    public const char Next = '\uE893';

    private static readonly Typeface IconFont = new(
        new FontFamily("Segoe Fluent Icons, Segoe MDL2 Assets"), FontStyles.Normal, FontWeights.Normal, FontStretches.Normal);

    public static ImageSource Create(char glyph, double size = 16)
    {
        var text = new FormattedText(glyph.ToString(), CultureInfo.InvariantCulture, FlowDirection.LeftToRight,
            IconFont, size, Brushes.White, 1.0);
        var geometry = text.BuildGeometry(new Point(0, 0));
        var image = new DrawingImage(new GeometryDrawing(Brushes.White, null, geometry));
        image.Freeze();
        return image;
    }
}
