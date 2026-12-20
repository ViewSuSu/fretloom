using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Fretloom.Core;
using Fretloom.Core.Data;

namespace Fretloom.Controls;

/// <summary>Custom-drawn six-line guitar tablature with rhythm stems, beams and a moving playhead.</summary>
public sealed class TabViewControl : Control
{
    public const double BarWidth = 236;
    public const double TabHeight = 136;
    private const double LeftPad = 24;
    private const double RightPad = 22;
    private const double Top = 32;
    private const double LineGap = 13;
    private const double StaffBottom = Top + 5 * LineGap;
    private const double StemEnd = StaffBottom + 16;

    public Exercise? Exercise { get; set; }
    public double CurrentBeat { get; set; }
    public bool ShowPlayhead { get; set; }
    public int? LoopStartBar { get; set; }
    public int? LoopEndBar { get; set; }

    public TabViewControl()
    {
        IsHitTestVisible = false;
        Height = TabHeight;
    }

    protected override Size MeasureOverride(Size availableSize)
    {
        var bars = Exercise?.Bars ?? 4;
        return new Size(bars * BarWidth + 10, TabHeight);
    }

    private double BeatX(double beat)
    {
        var exercise = Exercise!;
        var barIndex = Math.Clamp((int)Math.Floor(beat / exercise.BeatsPerBar), 0, exercise.Bars - 1);
        var inBar = Math.Clamp(beat - barIndex * exercise.BeatsPerBar, 0, exercise.BeatsPerBar);
        var usable = BarWidth - LeftPad - RightPad;
        return barIndex * BarWidth + LeftPad + inBar / exercise.BeatsPerBar * usable;
    }

    private static string NoteLabel(ExerciseNote note) => note.Technique switch
    {
        Technique.Harmonic => $"〈{note.Fret}〉",
        Technique.Hammer => $"{note.Fret}H",
        Technique.Pull => $"{note.Fret}P",
        Technique.Slide => $"{note.Fret}/",
        _ => note.Fret.ToString(),
    };

    public override void Render(DrawingContext context)
    {
        var exercise = Exercise;
        if (exercise is null) return;
        var totalBeats = ExerciseLibrary.LengthBeats(exercise);
        var groups = ExerciseLibrary.GroupByBeat(exercise.Notes);
        var width = Bounds.Width;
        var linePen = new Pen(Palette.Brush("#B8AF9D"), 1);
        var barPen = new Pen(Palette.Brush("#A89F8C"), 1.1);
        var strongBarPen = new Pen(Palette.Brush(Palette.Muted), 1.8);
        var rhythmPen = new Pen(Palette.Brush("#435449"), 1.1);

        // Loop region wash.
        if (LoopStartBar is { } startBar && LoopEndBar is { } endBar)
        {
            for (var bar = Math.Max(1, startBar); bar <= Math.Min(exercise.Bars, endBar); bar += 1)
            {
                var rect = new Rect((bar - 1) * BarWidth + 8, 4, BarWidth - 16, TabHeight - 8);
                context.DrawRectangle(Draw.Alpha(Palette.Amber, 24), null, rect, 10, 10);
            }
        }

        // Staff lines.
        for (var line = 0; line < 6; line += 1)
        {
            var y = Top + line * LineGap;
            context.DrawLine(linePen, new Point(7, y), new Point(width - 8, y));
        }

        // Bar lines, numbers and chord names.
        for (var barIndex = 0; barIndex < exercise.Bars; barIndex += 1)
        {
            var x = barIndex * BarWidth + 6;
            context.DrawLine(barIndex == 0 ? strongBarPen : barPen, new Point(x, 10), new Point(x, TabHeight - 10));
            Draw.At(context, (barIndex + 1).ToString(), barIndex * BarWidth + 11, 4, 9, Palette.Brush(Palette.MutedLight), weight: FontWeight.Bold);
            if (exercise.Chords is { Count: > 0 } chords && barIndex < chords.Count)
                Draw.At(context, chords[barIndex].Name, barIndex * BarWidth + 27, 4, 10.5, Palette.Brush(Palette.AmberDeep), weight: FontWeight.Bold);
        }
        context.DrawLine(strongBarPen, new Point(width - 8, 10), new Point(width - 8, TabHeight - 10));

        // Rhythm stems and beams.
        var beamGroups = new Dictionary<int, List<(double X, double Duration)>>();
        foreach (var group in groups)
        {
            var first = group[0];
            var x = BeatX(first.Beat);
            context.DrawLine(rhythmPen, new Point(x, StaffBottom + 3), new Point(x, StemEnd));
            if (first.Duration >= 2 - 1e-6)
            {
                context.DrawEllipse(Palette.Brush(Palette.Surface), new Pen(Palette.Brush("#435449"), 1.1), new Point(x, StemEnd), 2.6, 2.6);
            }
            else if (first.Duration >= 1 - 1e-6)
            {
                context.DrawEllipse(Palette.Brush("#435449"), null, new Point(x, StemEnd), 1.9, 1.9);
            }
            else
            {
                var key = (int)Math.Floor(first.Beat + 1e-6);
                if (!beamGroups.TryGetValue(key, out var list)) beamGroups[key] = list = new List<(double, double)>();
                list.Add((x, first.Duration));
            }
        }
        foreach (var list in beamGroups.Values)
        {
            if (list.Count < 2)
            {
                var item = list[0];
                var geometry = new StreamGeometry();
                using (var geo = geometry.Open())
                {
                    geo.BeginFigure(new Point(item.X, StemEnd), false);
                    geo.QuadraticBezierTo(new Point(item.X + 7, StemEnd + 3), new Point(item.X + 7, StemEnd + 9));
                    geo.EndFigure(false);
                }
                context.DrawGeometry(null, new Pen(Palette.Brush("#435449"), 1.5, null, PenLineCap.Round, PenLineJoin.Round), geometry);
                continue;
            }
            var firstX = list[0].X;
            var lastX = list[^1].X;
            context.DrawLine(new Pen(Palette.Brush("#435449"), 2.2, null, PenLineCap.Round, PenLineJoin.Round), new Point(firstX, StemEnd), new Point(lastX, StemEnd));
            if (list.Any(item => item.Duration <= 0.25 + 1e-6))
                context.DrawLine(new Pen(Palette.Brush("#435449"), 2, null, PenLineCap.Round, PenLineJoin.Round), new Point(firstX, StemEnd + 5.5), new Point(lastX, StemEnd + 5.5));
        }

        // Active beat group.
        double? activeBeat = null;
        if (CurrentBeat >= -0.0001)
        {
            foreach (var note in exercise.Notes)
            {
                if (note.Beat <= CurrentBeat + 0.0005) activeBeat = note.Beat;
                else break;
            }
        }

        foreach (var group in groups)
        {
            foreach (var item in group)
            {
                var x = BeatX(item.Beat);
                var y = Top + (item.String - 1) * LineGap;
                var active = activeBeat is { } beat && Math.Abs(item.Beat - beat) < 0.002;
                var label = NoteLabel(item);
                var harmonic = item.Technique == Technique.Harmonic;
                var boxWidth = label.Length >= 3 ? 30 : label.Length == 2 ? 23 : 19;
                var rect = new Rect(x - boxWidth / 2.0, y - 9.5, boxWidth, 19);
                context.DrawRectangle(active ? Palette.Brush(Palette.Amber) : Palette.Brush(Palette.Surface), null, rect, 6.5, 6.5);
                Draw.Centered(
                    context,
                    label,
                    x,
                    y,
                    harmonic ? 10.2 : 12.2,
                    Palette.Brush(active ? Palette.Forest : harmonic ? Palette.AmberDeep : Palette.Ink),
                    weight: FontWeight.Bold);
                if (item.Right is { } right)
                {
                    var finger = right switch { RightHand.P => "p", RightHand.I => "i", RightHand.M => "m", RightHand.A => "a", _ => "" };
                    Draw.At(context, finger, x + boxWidth / 2 + 2, y - 9, 7, Palette.Brush(Palette.MutedLight), weight: FontWeight.Bold);
                }
            }
        }

        if (ShowPlayhead)
        {
            var safeBeat = Math.Clamp(CurrentBeat, 0, totalBeats);
            var x = BeatX(safeBeat);
            context.DrawLine(new Pen(Palette.Brush(Palette.AmberDeep), 1.5), new Point(x, 8), new Point(x, TabHeight - 6));
            context.DrawEllipse(Palette.Brush(Palette.Amber), null, new Point(x, 8), 3, 3);
        }
    }
}
