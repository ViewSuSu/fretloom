using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Fretloom.Core;
using Fretloom.Core.Data;

namespace Fretloom.Controls;

/// <summary>SVG-style chord box: low E on the left, high e on the right, amber root dots.</summary>
public sealed class ChordDiagramControl : Control
{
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

        // Fret wires.
        for (var index = 0; index <= fretCount; index += 1)
        {
            var y = top + index * fretGap;
            var isNut = index == 0 && baseFret == 1;
            context.DrawLine(
                new Pen(Palette.Brush(isNut ? Palette.Ink : "#B9B09C"), isNut ? 3.2 : 1.1, null, PenLineCap.Round, PenLineJoin.Round),
                new Point(xLeft - 4, y),
                new Point(xRight + 4, y));
        }
        if (baseFret > 1)
            Draw.At(context, $"{baseFret}fr", 2, top + fretGap - 13, 8.5, Palette.Brush(Palette.Muted), weight: FontWeight.Bold);

        // Strings.
        for (var index = 0; index < 6; index += 1)
        {
            var x = xLeft + index * gap;
            context.DrawLine(new Pen(Palette.Brush(Palette.Muted), index is 0 or 5 ? 1.6 : 1.15), new Point(x, top), new Point(x, bottom));
        }

        // Barre.
        if (Barre is { } barre)
        {
            var relative = barre.Fret - baseFret + 1;
            if (relative >= 1 && relative <= fretCount)
            {
                var y = top + (relative - 0.5) * fretGap;
                var x1 = XOfString(barre.From) - 6.5;
                var x2 = XOfString(barre.To) + 6.5;
                context.DrawRectangle(Palette.Brush(Palette.Forest2), null, new Rect(Math.Min(x1, x2), y - 6.5, Math.Abs(x2 - x1), 13), 6.5, 6.5);
            }
        }

        // Dots and open/muted markers.
        var dotRadius = Math.Max(5.5, gap * 0.38);
        for (var index = 0; index < 6; index += 1)
        {
            var fret = Frets[index];
            var stringNumber = 6 - index;
            var x = xLeft + index * gap;
            var markerY = top - height * 0.085;
            if (fret < 0)
            {
                var pen = new Pen(Palette.Brush(Palette.Muted), 1.6, null, PenLineCap.Round, PenLineJoin.Round);
                context.DrawLine(pen, new Point(x - 3.5, markerY - 3.5), new Point(x + 3.5, markerY + 3.5));
                context.DrawLine(pen, new Point(x + 3.5, markerY - 3.5), new Point(x - 3.5, markerY + 3.5));
                continue;
            }
            if (fret == 0)
            {
                context.DrawEllipse(null, new Pen(Palette.Brush(Palette.Forest2), 1.5), new Point(x, markerY), 4, 4);
                continue;
            }
            var relative = fret - baseFret + 1;
            var y = top + (relative - 0.5) * fretGap;
            var isRoot = RootPc is { } root && MusicTheory.NormalizePc(MusicTheory.FretMidi(stringNumber, fret, Tuning)) == MusicTheory.NormalizePc(root);
            context.DrawEllipse(Palette.Brush(isRoot ? Palette.Amber : Palette.Forest2), null, new Point(x, y), dotRadius, dotRadius);
            if (ShowFingers && Fingers is { Length: 6 } && Fingers[index] > 0)
            {
                Draw.Centered(context, Fingers[index].ToString(), x, y, Math.Max(7.5, dotRadius * 0.85), Palette.Brush(isRoot ? Palette.Forest : Palette.Surface), weight: FontWeight.Bold);
            }
        }
    }
}
