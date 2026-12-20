using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Fretloom.Core;

namespace Fretloom.Controls;

public sealed class LineProgress : Control
{
    public double Value { get; set; }
    public string TrackColor { get; set; } = Palette.Line;
    public string FillColor { get; set; } = Palette.Amber;
    public double BarHeight { get; set; } = 6;

    public LineProgress()
    {
        Height = 6;
        BarHeight = 6;
        IsHitTestVisible = false;
    }

    public LineProgress(double value, string fillColor = Palette.Amber, string trackColor = Palette.Line, double height = 6)
    {
        Value = value;
        FillColor = fillColor;
        TrackColor = trackColor;
        Height = height;
        BarHeight = height;
        IsHitTestVisible = false;
    }

    protected override Size MeasureOverride(Size availableSize)
    {
        var width = double.IsInfinity(availableSize.Width) ? 100 : availableSize.Width;
        return new Size(width, BarHeight);
    }

    public override void Render(DrawingContext context)
    {
        var rect = new Rect(0, 0, Bounds.Width, Bounds.Height);
        context.DrawRectangle(Palette.Brush(TrackColor), null, rect, BarHeight / 2, BarHeight / 2);
        var safe = Math.Clamp(Value, 0, 1);
        if (safe <= 0) return;
        var fill = new Rect(0, 0, Math.Max(BarHeight, Bounds.Width * safe), Bounds.Height);
        context.DrawRectangle(Palette.Brush(FillColor), null, fill, BarHeight / 2, BarHeight / 2);
    }
}

public sealed class ProgressRingControl : Control
{
    public double Value { get; set; }
    public double RingSize { get; set; } = 120;
    public double StrokeWidth { get; set; } = 8;
    public string Color { get; set; } = Palette.Amber;
    public string TrackColor { get; set; } = Palette.CreamWash;
    public string? CenterMain { get; set; }
    public string? CenterSub { get; set; }
    public double MainSize { get; set; } = 38;
    public string MainColor { get; set; } = Palette.Ink;
    public string SubColor { get; set; } = Palette.Muted;

    public ProgressRingControl()
    {
        IsHitTestVisible = false;
    }

    protected override Size MeasureOverride(Size availableSize) => new(RingSize, RingSize);

    public override void Render(DrawingContext context)
    {
        var size = Math.Min(Bounds.Width, Bounds.Height);
        var thickness = StrokeWidth;
        var radius = (size - thickness) / 2;
        var center = new Point(Bounds.Width / 2, Bounds.Height / 2);
        context.DrawEllipse(null, new Pen(Palette.Brush(TrackColor), thickness), center, radius, radius);
        var safe = Math.Clamp(Value, 0, 1);
        if (safe > 0)
        {
            var start = -Math.PI / 2;
            var end = start + Math.PI * 2 * safe;
            var geometry = new StreamGeometry();
            using (var ctx = geometry.Open())
            {
                var p0 = new Point(center.X + radius * Math.Cos(start), center.Y + radius * Math.Sin(start));
                var p1 = new Point(center.X + radius * Math.Cos(end), center.Y + radius * Math.Sin(end));
                ctx.BeginFigure(p0, false);
                ctx.ArcTo(p1, new Size(radius, radius), 0, safe > 0.999, SweepDirection.Clockwise);
                ctx.EndFigure(false);
            }
            context.DrawGeometry(null, new Pen(Palette.Brush(Color), thickness, null, PenLineCap.Round, PenLineJoin.Round), geometry);
        }
        if (!string.IsNullOrEmpty(CenterMain))
        {
            var main = Draw.Text(CenterMain, MainSize, Palette.Brush(MainColor), AppTheme.Display, FontWeight.Medium);
            var sub = string.IsNullOrEmpty(CenterSub) ? null : Draw.Text(CenterSub, 9.5, Palette.Brush(SubColor), AppTheme.Sans, FontWeight.SemiBold);
            var total = main.Height + (sub is null ? 0 : sub.Height + 2);
            var top = center.Y - total / 2;
            context.DrawText(main, new Point(center.X - main.Width / 2, top));
            if (sub is not null)
                context.DrawText(sub, new Point(center.X - sub.Width / 2, top + main.Height + 2));
        }
    }
}

public sealed class CoverArtControl : Control
{
    public string Ink { get; set; } = Palette.Forest;
    public string LineColor { get; set; } = "#33183B2D";
    public string Accent { get; set; } = Palette.Amber;
    public double ArtOpacity { get; set; } = 0.65;
    public double RotationDegrees { get; set; } = -4;

    public CoverArtControl()
    {
        IsHitTestVisible = false;
        ClipToBounds = true;
    }

    public override void Render(DrawingContext context)
    {
        using (context.PushOpacity(ArtOpacity))
        using (context.PushClip(new Rect(Bounds.Size)))
        {
            using (context.PushTransform(Matrix.CreateRotation(RotationDegrees * Math.PI / 180)))
            {
                var cx = Bounds.Width / 2;
                var cy = Bounds.Height / 2;
                var halfW = Bounds.Width * 0.62;
                var halfH = Bounds.Height * 0.6;
                for (var i = 0; i < 6; i += 1)
                {
                    var y = cy - halfH + i * (halfH * 2 / 5);
                    context.DrawLine(new Pen(Palette.Brush(LineColor), 1), new Point(cx - halfW, y), new Point(cx + halfW, y));
                }
                var fretX = cx + halfW * 0.42;
                context.DrawLine(new Pen(Palette.Brush(Accent), 2), new Point(fretX, cy - halfH - 16), new Point(fretX, cy + halfH + 16));
            }
        }
    }
}

public sealed record WeekBar(string Label, double Seconds, bool IsToday);

public sealed class WeekChartControl : Control
{
    public IReadOnlyList<WeekBar> Bars { get; set; } = [];
    public double GoalSeconds { get; set; } = 1200;
    public double ChartHeight { get; set; } = 156;

    public WeekChartControl()
    {
        Height = 170;
        IsHitTestVisible = false;
    }

    protected override Size MeasureOverride(Size availableSize)
    {
        var width = double.IsInfinity(availableSize.Width) ? 260 : availableSize.Width;
        return new Size(width, ChartHeight + 24);
    }

    public override void Render(DrawingContext context)
    {
        if (Bars.Count == 0) return;
        var chartTop = 18.0;
        var chartHeight = Bounds.Height - 42;
        var max = Math.Max(GoalSeconds, Bars.Max(bar => bar.Seconds));
        max = Math.Max(max, 60);
        var goalY = chartTop + chartHeight * (1 - GoalSeconds / max);
        var dashPen = new Pen(Palette.Brush(Palette.LineStrong), 1, new DashStyle([4, 4], 0));
        context.DrawLine(dashPen, new Point(0, goalY), new Point(Bounds.Width, goalY));
        Draw.At(context, "目标", Bounds.Width - 22, Math.Max(0, goalY - 14), 8.5, Palette.Brush(Palette.MutedLight), weight: FontWeight.Bold);
        var slot = Bounds.Width / Bars.Count;
        for (var index = 0; index < Bars.Count; index += 1)
        {
            var bar = Bars[index];
            var cx = slot * index + slot / 2;
            var barWidth = Math.Min(24, slot * 0.48);
            var height = bar.Seconds > 0 ? Math.Max(6, chartHeight * (bar.Seconds / max)) : 2;
            var rect = new Rect(cx - barWidth / 2, chartTop + chartHeight - height, barWidth, height);
            var color = bar.IsToday ? Palette.Amber : bar.Seconds > 0 ? Palette.SageDeep : "#1A183B2D";
            context.DrawRectangle(Palette.Brush(color), null, rect, 7, 7);
            if (bar.Seconds > 0)
                Draw.Centered(context, DateHelpers.MinutesLabel(bar.Seconds), cx, chartTop + chartHeight - height - 10, 8.5, Palette.Brush(Palette.InkSoft), weight: FontWeight.Bold);
            Draw.Centered(context, bar.Label, cx, Bounds.Height - 9, 9, Palette.Brush(bar.IsToday ? Palette.AmberDeep : Palette.MutedLight), weight: FontWeight.Bold);
        }
    }
}
