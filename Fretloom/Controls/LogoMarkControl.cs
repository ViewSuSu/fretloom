using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;

namespace Fretloom.Controls;

public sealed class LogoMarkControl : Control
{
    public string Variant { get; set; } = "forest";

    public LogoMarkControl()
    {
        Width = 38;
        Height = 38;
        IsHitTestVisible = false;
    }

    public LogoMarkControl(double size, string variant = "forest")
    {
        Width = size;
        Height = size;
        Variant = variant;
        IsHitTestVisible = false;
    }

    public override void Render(DrawingContext context)
    {
        var size = Math.Min(Bounds.Width, Bounds.Height);
        var forest = Variant == "forest";
        var bg = Palette.Brush(forest ? Palette.Forest : Palette.Cream);
        var stringColor = forest ? Palette.Cream : Palette.Forest;
        var accent = forest ? Palette.Amber : Palette.AmberDeep;
        var smallDot = forest ? Palette.Cream : Palette.Forest;
        context.DrawRectangle(bg, null, new Rect(0, 0, size, size), size * 0.265, size * 0.265);
        using (context.PushTransform(Matrix.CreateScale(size / 64.0, size / 64.0)))
        {
            for (var index = 0; index < 6; index += 1)
            {
                var y = 17.5 + index * 5.8;
                context.DrawLine(new Pen(Palette.Brush(stringColor), 1.55, null, PenLineCap.Round, PenLineJoin.Round), new Point(12, y), new Point(52, y));
            }
            context.DrawLine(new Pen(Palette.Brush(accent), 2.4, null, PenLineCap.Round, PenLineJoin.Round), new Point(40.5, 11.5), new Point(40.5, 52.5));
            context.DrawEllipse(Palette.Brush(accent), null, new Point(23.5, 26.2), 5.4, 5.4);
            context.DrawEllipse(Palette.Brush(smallDot), null, new Point(23.5, 37.8), 3.1, 3.1);
        }
    }
}
