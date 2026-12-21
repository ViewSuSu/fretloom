using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Fretloom.Core;

namespace Fretloom.Controls;

/// <summary>Compact ebony-rosewood fretboard for the practice room: subtle scale dots, crisp active positions.</summary>
public sealed class FocusFretboardControl : Control
{
    private static readonly double[] StringWidths = [0.75, 0.9, 1.05, 1.25, 1.45, 1.7];

    public Exercise? Exercise { get; set; }
    public IReadOnlyList<ExerciseNote> ActiveNotes { get; set; } = [];

    public FocusFretboardControl()
    {
        IsHitTestVisible = false;
        Height = 194;
    }

    protected override Size MeasureOverride(Size availableSize)
    {
        var width = double.IsInfinity(availableSize.Width) ? 300 : availableSize.Width;
        return new Size(width, 194);
    }

    public override void Render(DrawingContext context)
    {
        var exercise = Exercise;
        if (exercise is null) return;
        const double labelWidth = 34;
        const double header = 18;
        const double boardPadY = 5;
        const double rowHeight = 26;
        var width = Bounds.Width;
        var maxFret = Math.Max(12, exercise.Notes.Count == 0 ? 12 : exercise.Notes.Max(note => note.Fret));
        var right = width - 8;
        var cellWidth = (right - labelWidth) / (maxFret + 1.0);
        var nutX = labelWidth + cellWidth;
        var staffHeight = 6 * rowHeight + boardPadY * 2;
        var pcs = MusicTheory.GetScalePcs(exercise.RootPc, exercise.ScaleId).ToHashSet();
        var root = MusicTheory.NormalizePc(exercise.RootPc);
        var tuningLabels = MusicTheory.TuningNotesHighToLow(exercise.Tuning, MusicTheory.KeyUsesFlats(exercise.RootPc, exercise.ScaleId));
        var active = ActiveNotes.Select(note => (note.String, note.Fret)).ToHashSet();

        // Surfaces
        context.DrawRectangle(Palette.Brush(Palette.PaperSoft), null, new Rect(labelWidth, header, cellWidth, staffHeight), 3, 0);
        context.DrawRectangle(Palette.Brush(Palette.FretboardBg), null, new Rect(nutX, header, Math.Max(0, right - nutX), staffHeight), 0, 4);

        // Fret numbers
        foreach (var fret in new[] { 0, 3, 5, 7, 9, 12, 15 })
        {
            if (fret > maxFret) continue;
            var cx = labelWidth + (fret + 0.5) * cellWidth;
            Draw.Centered(context, fret.ToString(), cx, header / 2, 8, Palette.Brush(Palette.Muted), AppTheme.Mono, FontWeight.SemiBold);
        }

        // Fret wires + bone nut
        for (var fret = 1; fret <= maxFret; fret += 1)
        {
            var x = labelWidth + (fret + 1) * cellWidth;
            context.DrawLine(new Pen(Palette.Brush(Palette.FretWire), 1), new Point(x, header + 1), new Point(x, header + staffHeight - 1));
        }
        context.DrawRectangle(Palette.Brush(Palette.BoneNut), null, new Rect(nutX - 1.8, header, 3.6, staffHeight), 1, 1);

        // Strings and notes
        for (var stringNumber = 1; stringNumber <= 6; stringNumber += 1)
        {
            var idx = stringNumber - 1;
            var rowTop = header + boardPadY + idx * rowHeight;
            var cy = rowTop + rowHeight / 2;
            context.DrawLine(new Pen(Palette.Brush("#B8B2A7"), StringWidths[idx]), new Point(labelWidth, cy), new Point(nutX - 1.8, cy));
            context.DrawLine(new Pen(Palette.Brush("#A89E90"), StringWidths[idx]), new Point(nutX + 1.8, cy), new Point(right, cy));
            Draw.Centered(context, stringNumber.ToString(), 8, cy, 8, Palette.Brush(Palette.MutedLight), AppTheme.Mono, FontWeight.SemiBold);
            Draw.At(context, tuningLabels[idx], 17, cy - 6, 9, Palette.Brush(Palette.InkSoft), AppTheme.Mono, FontWeight.Bold);

            for (var fret = 0; fret <= maxFret; fret += 1)
            {
                var cx = labelWidth + (fret + 0.5) * cellWidth;
                var note = MusicTheory.NoteAt(stringNumber, fret, exercise.Tuning, exercise.RootPc, exercise.ScaleId);
                if (active.Contains((stringNumber, fret)))
                {
                    var isRoot = note.Pc == root;
                    context.DrawEllipse(Palette.Brush(isRoot ? Palette.Amber : "#F4F2EC"), new Pen(Palette.Brush("#1A1816"), 1.2), new Point(cx, cy), 9.5, 9.5);
                    Draw.Centered(context, note.Name, cx, cy, note.Name.Length > 2 ? 6.5 : 7.8, Palette.Brush(isRoot ? Palette.White : Palette.Ink), AppTheme.Mono, FontWeight.Bold);
                }
                else if (pcs.Contains(note.Pc))
                {
                    context.DrawEllipse(Palette.Brush(fret == 0 ? "#B8B2A7" : "#6A635B"), null, new Point(cx, cy), 2.0, 2.0);
                }
            }
        }
    }
}
