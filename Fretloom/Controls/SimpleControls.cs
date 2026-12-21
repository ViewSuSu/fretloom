using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Fretloom.Core;

namespace Fretloom.Controls;

public sealed class LineProgress : Control
{
    public double Value { get; set; }
    public string TrackColor { get; set; } = Palette.PaperDeep;
    public string FillColor { get; set; } = Palette.Amber;
    public double BarHeight { get; set; } = 5;

    public LineProgress()
    {
        Height = 5;
        BarHeight = 5;
        IsHitTestVisible = false;
    }

    public LineProgress(double value, string fillColor = Palette.Amber, string trackColor = Palette.PaperDeep, double height = 5)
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
        var radius = Math.Min(3, BarHeight / 2);
        var rect = new Rect(0, 0, Bounds.Width, Bounds.Height);
        context.DrawRectangle(Palette.Brush(TrackColor), null, rect, radius, radius);
        var safe = Math.Clamp(Value, 0, 1);
        if (safe <= 0) return;
        var fill = new Rect(0, 0, Math.Max(BarHeight, Bounds.Width * safe), Bounds.Height);
        context.DrawRectangle(Palette.Brush(FillColor), null, fill, radius, radius);
    }
}

public sealed class ProgressRingControl : Control
{
    public double Value { get; set; }
    public double RingSize { get; set; } = 112;
    public double StrokeWidth { get; set; } = 6.5;
    public string Color { get; set; } = Palette.Amber;
    public string TrackColor { get; set; } = Palette.PaperDeep;
    public string? CenterMain { get; set; }
    public string? CenterSub { get; set; }
    public double MainSize { get; set; } = 32;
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
            var end = start + Math.PI * 2 * Math.Min(safe, 0.9999);
            var geometry = new StreamGeometry();
            using (var ctx = geometry.Open())
            {
                var p0 = new Point(center.X + radius * Math.Cos(start), center.Y + radius * Math.Sin(start));
                var p1 = new Point(center.X + radius * Math.Cos(end), center.Y + radius * Math.Sin(end));
                ctx.BeginFigure(p0, false);
                ctx.ArcTo(p1, new Size(radius, radius), 0, safe > 0.5, SweepDirection.Clockwise);
                ctx.EndFigure(false);
            }
            context.DrawGeometry(null, new Pen(Palette.Brush(Color), thickness, null, PenLineCap.Round, PenLineJoin.Round), geometry);
        }
        if (!string.IsNullOrEmpty(CenterMain))
        {
            var main = Draw.Text(CenterMain, MainSize, Palette.Brush(MainColor), AppTheme.Mono, FontWeight.SemiBold);
            var sub = string.IsNullOrEmpty(CenterSub) ? null : Draw.Text(CenterSub, 10, Palette.Brush(SubColor), AppTheme.Sans, FontWeight.Medium);
            var total = main.Height + (sub is null ? 0 : sub.Height + 1);
            var top = center.Y - total / 2;
            context.DrawText(main, new Point(center.X - main.Width / 2, top));
            if (sub is not null)
                context.DrawText(sub, new Point(center.X - sub.Width / 2, top + main.Height + 1));
        }
    }
}

public sealed class CoverArtControl : Control
{
    public string Ink { get; set; } = Palette.Forest;
    public string LineColor { get; set; } = "#221A1917";
    public string Accent { get; set; } = Palette.Amber;
    public double ArtOpacity { get; set; } = 0.45;
    public double RotationDegrees { get; set; } = 0;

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
            var w = Bounds.Width;
            var h = Bounds.Height;
            for (var i = 0; i < 6; i += 1)
            {
                var y = h * 0.18 + i * (h * 0.64 / 5.0);
                context.DrawLine(new Pen(Palette.Brush(LineColor), 1), new Point(0, y), new Point(w, y));
            }
            var fretX = w * 0.78;
            context.DrawLine(new Pen(Palette.Brush(Accent), 1.5), new Point(fretX, 0), new Point(fretX, h));
        }
    }
}

public sealed record WeekBar(string Label, double Seconds, bool IsToday);

public sealed class WeekChartControl : Control
{
    public IReadOnlyList<WeekBar> Bars { get; set; } = [];
    public double GoalSeconds { get; set; } = 1200;
    public double ChartHeight { get; set; } = 136;

    public WeekChartControl()
    {
        Height = 156;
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
        var chartHeight = Bounds.Height - 40;
        var max = Math.Max(GoalSeconds, Bars.Max(bar => bar.Seconds));
        max = Math.Max(max, 60);
        var goalY = chartTop + chartHeight * (1 - GoalSeconds / max);
        var dashPen = new Pen(Palette.Brush(Palette.LineStrong), 1, new DashStyle([3, 3], 0));
        context.DrawLine(dashPen, new Point(0, goalY), new Point(Bounds.Width, goalY));
        Draw.At(context, "目标", Bounds.Width - 22, Math.Max(0, goalY - 14), 9, Palette.Brush(Palette.MutedLight), weight: FontWeight.SemiBold);

        var baselineY = chartTop + chartHeight;
        context.DrawLine(new Pen(Palette.Brush(Palette.Line), 1), new Point(0, baselineY), new Point(Bounds.Width, baselineY));

        var slot = Bounds.Width / Bars.Count;
        for (var index = 0; index < Bars.Count; index += 1)
        {
            var bar = Bars[index];
            var cx = slot * index + slot / 2;
            var barWidth = Math.Min(22, slot * 0.46);
            var height = bar.Seconds > 0 ? Math.Max(4, chartHeight * (bar.Seconds / max)) : 2;
            var rect = new Rect(cx - barWidth / 2, baselineY - height, barWidth, height);
            var color = bar.IsToday ? Palette.Amber : bar.Seconds > 0 ? Palette.Forest2 : Palette.Line;
            context.DrawRectangle(Palette.Brush(color), null, rect, 3, 3);
            if (bar.Seconds > 0)
                Draw.Centered(context, DateHelpers.MinutesLabel(bar.Seconds), cx, baselineY - height - 10, 9, Palette.Brush(Palette.InkSoft), AppTheme.Mono, FontWeight.SemiBold);
            Draw.Centered(context, bar.Label, cx, Bounds.Height - 9, 9.5, Palette.Brush(bar.IsToday ? Palette.AmberDeep : Palette.Muted), weight: bar.IsToday ? FontWeight.SemiBold : FontWeight.Normal);
        }
    }
}
