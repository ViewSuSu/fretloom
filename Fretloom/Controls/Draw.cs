using System.Globalization;
using Avalonia;
using Avalonia.Media;

namespace Fretloom.Controls;

public static class Draw
{
    // Linux ships with invariant globalization (no ICU); fall back cleanly there.
    public static readonly CultureInfo Culture = ResolveCulture();

    private static CultureInfo ResolveCulture()
    {
        try
        {
            return CultureInfo.GetCultureInfo("zh-CN");
        }
        catch (CultureNotFoundException)
        {
            return CultureInfo.InvariantCulture;
        }
    }

    public static FormattedText Text(
        string text,
        double size,
        IBrush brush,
        FontFamily? family = null,
        FontWeight weight = FontWeight.Normal,
        bool italic = false,
        double? maxWidth = null,
        TextAlignment alignment = TextAlignment.Left,
        double? lineHeight = null)
    {
        var ft = new FormattedText(
            text,
            Culture,
            FlowDirection.LeftToRight,
            new Typeface(family ?? AppTheme.Sans, italic ? FontStyle.Italic : FontStyle.Normal, weight),
            size,
            brush);
        if (maxWidth is { } width) ft.MaxTextWidth = width;
        ft.TextAlignment = alignment;
        if (lineHeight is { } lh) ft.LineHeight = AppTheme.FitLineHeight(lh, size);
        return ft;
    }

    public static void At(
        DrawingContext context,
        string text,
        double x,
        double y,
        double size,
        IBrush brush,
        FontFamily? family = null,
        FontWeight weight = FontWeight.Normal,
        bool centered = false,
        bool italic = false)
    {
        var ft = Text(text, size, brush, family, weight, italic);
        context.DrawText(ft, new Point(centered ? x - ft.Width / 2 : x, y));
    }

    public static void Centered(
        DrawingContext context,
        string text,
        double cx,
        double cy,
        double size,
        IBrush brush,
        FontFamily? family = null,
        FontWeight weight = FontWeight.Normal,
        bool italic = false)
    {
        var ft = Text(text, size, brush, family, weight, italic);
        context.DrawText(ft, new Point(cx - ft.Width / 2, cy - ft.Height / 2));
    }

    public static Pen Line(string color, double width = 1, double opacity = 1) =>
        new(Palette.Brush(color), width, null, PenLineCap.Round, PenLineJoin.Round);

    public static IBrush Alpha(string color, byte alpha)
    {
        var parsed = Color.Parse(color.StartsWith('#') ? color : color switch
        {
            "ink" => Palette.Ink,
            "forest" => Palette.Forest,
            "cream" => Palette.Cream,
            "amber" => Palette.Amber,
            "muted" => Palette.Muted,
            _ => Palette.Ink,
        });
        return new SolidColorBrush(Color.FromArgb(alpha, parsed.R, parsed.G, parsed.B));
    }
}
