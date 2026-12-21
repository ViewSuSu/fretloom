using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;

namespace Fretloom.Controls;

public sealed class LogoMarkControl : Control
{
    public string Variant { get; set; } = "forest";

    public LogoMarkControl()
    {
        Width = 32;
        Height = 32;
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
        var dark = Variant != "cream";
        var bg = Palette.Brush(dark ? Palette.FretboardBg : Palette.Surface);
        var stringColor = dark ? "#B8B0A4" : Palette.InkSoft;
        var accent = Palette.Amber;
        var smallDot = dark ? Palette.Cream : Palette.Ink;
        context.DrawRectangle(bg, dark ? null : new Pen(Palette.Brush(Palette.LineStrong), 1), new Rect(0, 0, size, size), size * 0.22, size * 0.22);
        using (context.PushTransform(Matrix.CreateScale(size / 64.0, size / 64.0)))
        {
            for (var index = 0; index < 6; index += 1)
            {
                var y = 17.5 + index * 5.8;
                context.DrawLine(new Pen(Palette.Brush(stringColor), 1.45, null, PenLineCap.Round, PenLineJoin.Round), new Point(12, y), new Point(52, y));
            }
            context.DrawLine(new Pen(Palette.Brush(accent), 2.5, null, PenLineCap.Round, PenLineJoin.Round), new Point(40.5, 11.5), new Point(40.5, 52.5));
            context.DrawEllipse(Palette.Brush(accent), null, new Point(23.5, 26.2), 5.2, 5.2);
            context.DrawEllipse(Palette.Brush(smallDot), null, new Point(23.5, 37.8), 3.0, 3.0);
        }
    }
}
