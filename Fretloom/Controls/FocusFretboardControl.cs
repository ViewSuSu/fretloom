using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Fretloom.Core;

namespace Fretloom.Controls;

/// <summary>Compact fretboard for the practice room: scale notes are faint dots, active notes glow.</summary>
public sealed class FocusFretboardControl : Control
{
    public Exercise? Exercise { get; set; }
    public IReadOnlyList<ExerciseNote> ActiveNotes { get; set; } = [];

    public FocusFretboardControl()
    {
        IsHitTestVisible = false;
        Height = 198;
    }

    protected override Size MeasureOverride(Size availableSize)
    {
        var width = double.IsInfinity(availableSize.Width) ? 300 : availableSize.Width;
        return new Size(width, 198);
    }

    public override void Render(DrawingContext context)
    {
        var exercise = Exercise;
        if (exercise is null) return;
        const double labelWidth = 32;
        const double header = 16;
        const double rowHeight = 28;
        var width = Bounds.Width;
        // Follow the exercise up the neck instead of cutting off at fret 12.
        var maxFret = Math.Max(12, exercise.Notes.Count == 0 ? 12 : exercise.Notes.Max(note => note.Fret));
        var cellWidth = (width - labelWidth - 12) / (maxFret + 1.0);
        var pcs = MusicTheory.GetScalePcs(exercise.RootPc, exercise.ScaleId).ToHashSet();
        var root = MusicTheory.NormalizePc(exercise.RootPc);
        var tuningLabels = MusicTheory.TuningNotesHighToLow(exercise.Tuning, MusicTheory.KeyUsesFlats(exercise.RootPc, exercise.ScaleId));
        var active = ActiveNotes.Select(note => (note.String, note.Fret)).ToHashSet();

        // Header.
        foreach (var fret in new[] { 0, 3, 5, 7, 9, 12, 15 })
        {
            if (fret > maxFret) continue;
            var cx = labelWidth + (fret + 0.5) * cellWidth;
            Draw.Centered(context, fret.ToString(), cx, header / 2 + 1, 7.5, Palette.Brush(Palette.MutedLight), weight: FontWeight.Bold);
        }
        for (var stringNumber = 1; stringNumber <= 6; stringNumber += 1)
        {
            var rowTop = header + (stringNumber - 1) * rowHeight;
            var cy = rowTop + rowHeight / 2;
            context.DrawLine(new Pen(Palette.Brush(Palette.Line), 1), new Point(labelWidth, cy), new Point(width - 12, cy));
            context.DrawEllipse(Palette.Brush(Palette.PaperDeep), null, new Point(8, cy), 6, 6);
            Draw.Centered(context, stringNumber.ToString(), 8, cy, 7.5, Palette.Brush(Palette.Muted), weight: FontWeight.Bold);
            Draw.At(context, tuningLabels[stringNumber - 1], 17, cy - 6, 8.5, Palette.Brush(Palette.Muted), weight: FontWeight.Bold);
            for (var fret = 0; fret <= maxFret; fret += 1)
            {
                var cx = labelWidth + (fret + 0.5) * cellWidth;
                if (fret < maxFret)
                    context.DrawLine(new Pen(Palette.Brush("#14183B2D"), 1), new Point(cx + cellWidth / 2, rowTop + 4), new Point(cx + cellWidth / 2, rowTop + rowHeight - 4));
                var note = MusicTheory.NoteAt(stringNumber, fret, exercise.Tuning, exercise.RootPc, exercise.ScaleId);
                if (active.Contains((stringNumber, fret)))
                {
                    var isRoot = note.Pc == root;
                    context.DrawEllipse(Palette.Brush(isRoot ? Palette.Forest : Palette.Amber), null, new Point(cx, cy), 10.5, 10.5);
                    Draw.Centered(context, note.Name, cx, cy, note.Name.Length > 2 ? 6.2 : 7.4, Palette.Brush(isRoot ? Palette.Cream : Palette.Forest), weight: FontWeight.Bold);
                }
                else if (pcs.Contains(note.Pc))
                {
                    context.DrawEllipse(Palette.Brush("#3D183B2D"), null, new Point(cx, cy), 1.6, 1.6);
                }
            }
        }
    }
}
