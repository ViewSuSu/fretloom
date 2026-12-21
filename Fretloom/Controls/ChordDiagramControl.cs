using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Fretloom.Core;
using Fretloom.Core.Data;

namespace Fretloom.Controls;

/// <summary>Clean engraved chord diagram: low E on the left, high e on the right, copper root dots.</summary>
public sealed class ChordDiagramControl : Control
{
    private static readonly double[] StringWidths = [1.8, 1.55, 1.35, 1.15, 1.0, 0.85];

    public int[] Frets { get; set; } = [];
    public int[]? Fingers { get; set; }
    public ChordBarre? Barre { get; set; }
    public int? RootPc { get; set; }
    public TuningId Tuning { get; set; } = TuningId.Standard;
    public bool ShowFingers { get; set; } = true;
    public double DiagramWidth { get; set; } = 112;

    public ChordDiagramControl()
    {
        IsHitTestVisible = false;
    }

    protected override Size MeasureOverride(Size availableSize)
    {
        var width = double.IsInfinity(availableSize.Width) ? DiagramWidth : Math.Min(DiagramWidth, availableSize.Width);
        return new Size(width, width * 1.24);
    }

    public override void Render(DrawingContext context)
    {
        if (Frets.Length < 6) return;
        var width = Bounds.Width;
        var height = Bounds.Height;
        var baseFret = ChordLibrary.ChordBaseFret(Frets);
        var positive = Frets.Where(fret => fret > 0).ToArray();
        var highest = positive.Length > 0 ? positive.Max() : 4;
        var fretCount = Math.Max(4, highest - baseFret + 1);
        var xLeft = width * 0.2;
        var xRight = width * 0.84;
        var gap = (xRight - xLeft) / 5;
        var top = height * 0.25;
        var bottom = height * 0.86;
        var fretGap = (bottom - top) / fretCount;
        double XOfString(int stringNumber) => xLeft + (6 - stringNumber) * gap;

        // Fret wires
        for (var index = 0; index <= fretCount; index += 1)
        {
            var y = top + index * fretGap;
            var isNut = index == 0 && baseFret == 1;
            context.DrawLine(
                new Pen(Palette.Brush(isNut ? Palette.Ink : "#C7C2B8"), isNut ? 3.4 : 1.0, null, PenLineCap.Flat, PenLineJoin.Miter),
                new Point(xLeft - (isNut ? 1 : 0), y),
                new Point(xRight + (isNut ? 1 : 0), y));
        }
        if (baseFret > 1)
            Draw.At(context, $"{baseFret}fr", 2, top + fretGap * 0.5 - 6, 8.5, Palette.Brush(Palette.Muted), AppTheme.Mono, FontWeight.SemiBold);

        // Graduated strings
        for (var index = 0; index < 6; index += 1)
        {
            var x = xLeft + index * gap;
            context.DrawLine(new Pen(Palette.Brush("#8D8880"), StringWidths[index]), new Point(x, top), new Point(x, bottom));
        }

        // Barre
        if (Barre is { } barre)
        {
            var relative = barre.Fret - baseFret + 1;
            if (relative >= 1 && relative <= fretCount)
            {
                var y = top + (relative - 0.5) * fretGap;
                var x1 = XOfString(barre.From) - 6.5;
                var x2 = XOfString(barre.To) + 6.5;
                context.DrawRectangle(Palette.Brush(Palette.Forest), null, new Rect(Math.Min(x1, x2), y - 6, Math.Abs(x2 - x1), 12), 6, 6);
            }
        }

        // Dots and open/muted markers
        var dotRadius = Math.Max(5.5, gap * 0.37);
        for (var index = 0; index < 6; index += 1)
        {
            var fret = Frets[index];
            var stringNumber = 6 - index;
            var x = xLeft + index * gap;
            var markerY = top - height * 0.085;
            if (fret < 0)
            {
                var pen = new Pen(Palette.Brush(Palette.MutedLight), 1.5, null, PenLineCap.Round, PenLineJoin.Round);
                context.DrawLine(pen, new Point(x - 3.3, markerY - 3.3), new Point(x + 3.3, markerY + 3.3));
                context.DrawLine(pen, new Point(x + 3.3, markerY - 3.3), new Point(x - 3.3, markerY + 3.3));
                continue;
            }
            if (fret == 0)
            {
                context.DrawEllipse(null, new Pen(Palette.Brush(Palette.InkSoft), 1.4), new Point(x, markerY), 3.8, 3.8);
                continue;
            }
            var relative = fret - baseFret + 1;
            var y = top + (relative - 0.5) * fretGap;
            var isRoot = RootPc is { } root && MusicTheory.NormalizePc(MusicTheory.FretMidi(stringNumber, fret, Tuning)) == MusicTheory.NormalizePc(root);
            context.DrawEllipse(Palette.Brush(isRoot ? Palette.Amber : Palette.Forest), null, new Point(x, y), dotRadius, dotRadius);
            if (ShowFingers && Fingers is { Length: 6 } && Fingers[index] > 0)
            {
                Draw.Centered(context, Fingers[index].ToString(), x, y, Math.Max(7.5, dotRadius * 0.85), Palette.Brush(Palette.White), AppTheme.Mono, FontWeight.Bold);
            }
        }
    }
}
