using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;

namespace Fretloom.Controls;

public sealed class IconControl : Control
{
    public string IconName { get; set; } = "music";
    public double Size { get; set; } = 18;
    public string Color { get; set; } = "ink";
    public bool Filled { get; set; }
    public double StrokeWidth { get; set; } = 1.8;

    public IconControl()
    {
        Width = 18;
        Height = 18;
        IsHitTestVisible = false;
    }

    public IconControl(string iconName, double size = 18, string color = "ink", bool filled = false, double strokeWidth = 1.8)
    {
        IconName = iconName;
        Size = size;
        Color = color;
        Filled = filled;
        StrokeWidth = strokeWidth;
        Width = size;
        Height = size;
        IsHitTestVisible = false;
    }

    public override void Render(DrawingContext context)
    {
        if (!Icons.Paths.TryGetValue(IconName, out var data)) return;
        var geometry = Geometry.Parse(data);
        var brush = Palette.Brush(Color);
        var pen = new Pen(brush, StrokeWidth, null, PenLineCap.Round, PenLineJoin.Round);
        var scale = Math.Min(Bounds.Width, Bounds.Height) / 24.0;
        using (context.PushTransform(Matrix.CreateScale(scale, scale)))
        {
            context.DrawGeometry(Filled ? brush : null, Filled ? null : pen, geometry);
        }
    }
}
