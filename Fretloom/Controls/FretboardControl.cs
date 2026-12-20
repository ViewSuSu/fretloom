using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Media;
using Avalonia.Rendering;
using Fretloom.Core;

namespace Fretloom.Controls;

public enum FretboardLabelMode
{
    Note,
    Degree,
    Interval,
}

/// <summary>
/// Interactive six-string fretboard. Explore mode labels scale tones; quiz mode hides
/// every label until a pitch class is revealed. Coordinates are drawn across the
/// full 0–15 fretboard by default, so the whole neck stays in one view.
/// </summary>
public sealed class FretboardControl : Control, ICustomHitTest
{
    /// <summary>Highest fret shown on the board. The map covers the whole neck by default.</summary>
    public int FretCount { get; set; } = 15;
    private const double LabelWidth = 54;
    private const double PadX = 10;
    private const double Top = 10;
    private const double HeaderHeight = 32;
    private const double RowHeight = 46;
    private const double MarkerHeight = 24;
    private const double MinimumBoardWidth = 760;

    public TuningId Tuning { get; set; } = TuningId.Standard;
    public int RootPc { get; set; }
    public ScaleId ScaleId { get; set; } = ScaleId.Major;
    public FretboardLabelMode LabelMode { get; set; } = FretboardLabelMode.Note;
    public bool ShowOutside { get; set; }
    public int PositionStart { get; set; } = -1;
    public int PositionEnd { get; set; } = -1;
    public bool QuizMode { get; set; }
    public int? RevealedPc { get; set; }
    public string? WrongCell { get; set; }
    public bool Disabled { get; set; }

    public event Action<FretNote>? NoteClicked;

    private (int String, int Fret)? _hover;
    private int _hoverPc = -1;

    public FretboardControl()
    {
        Cursor = new Cursor(StandardCursorType.Hand);
        ClipToBounds = false;
    }

    /// <summary>
    /// A custom-drawn control has no background to hit; without this Avalonia never
    /// routes pointer presses on the cells to <see cref="OnPointerPressed"/>.
    /// </summary>
    bool ICustomHitTest.HitTest(Point point) => new Rect(Bounds.Size).Contains(point);

    private static double TotalHeight => Top + HeaderHeight + 6 * RowHeight + MarkerHeight + 6;

    protected override Size MeasureOverride(Size availableSize)
    {
        var width = double.IsInfinity(availableSize.Width) ? MinimumBoardWidth : Math.Max(MinimumBoardWidth, availableSize.Width);
        return new Size(width, TotalHeight);
    }

    private double CellWidth => (Bounds.Width - LabelWidth - PadX) / (FretCount + 1.0);

    private Point CellCenter(int stringNumber, int fret)
    {
        var x = LabelWidth + (fret + 0.5) * CellWidth;
        var y = Top + HeaderHeight + (stringNumber - 1) * RowHeight + RowHeight / 2;
        return new Point(x, y);
    }

    private bool HasPositionRange => PositionStart >= 0 && PositionEnd >= PositionStart;

    private bool InRange(int fret) => !HasPositionRange || (fret >= PositionStart && fret <= PositionEnd);

    public override void Render(DrawingContext context)
    {
        var pcs = MusicTheory.GetScalePcs(RootPc, ScaleId);
        var pcsSet = pcs.ToHashSet();
        var root = MusicTheory.NormalizePc(RootPc);
        var tuningLabels = MusicTheory.TuningNotesHighToLow(Tuning, MusicTheory.KeyUsesFlats(RootPc, ScaleId));
        var staffTop = Top + HeaderHeight;
        var staffBottom = staffTop + 6 * RowHeight;
        var cellWidth = CellWidth;

        // Position range wash.
        if (HasPositionRange)
        {
            var x0 = LabelWidth + Math.Max(0, PositionStart) * cellWidth;
            var x1 = LabelWidth + (Math.Min(FretCount, PositionEnd) + 1) * cellWidth;
            context.DrawRectangle(Draw.Alpha(Palette.Amber, 15), null, new Rect(x0, Top + HeaderHeight - 4, x1 - x0, 6 * RowHeight + 8), 6, 6);
        }

        // Header numbers.
        for (var fret = 0; fret <= FretCount; fret += 1)
        {
            var cx = LabelWidth + (fret + 0.5) * cellWidth;
            var color = InRange(fret) ? (HasPositionRange ? Palette.AmberDeep : Palette.Muted) : Palette.MutedLight;
            if (!InRange(fret)) using (context.PushOpacity(0.4))
                Draw.Centered(context, fret.ToString(), cx, Top + HeaderHeight / 2 + 2, 10.5, Palette.Brush(color), weight: FontWeight.Bold);
            else
                Draw.Centered(context, fret.ToString(), cx, Top + HeaderHeight / 2 + 2, 10.5, Palette.Brush(color), weight: FontWeight.Bold);
            if (HasPositionRange && InRange(fret))
                context.DrawLine(Draw.Line(Palette.Amber, 2), new Point(cx - 10, Top + HeaderHeight - 1), new Point(cx + 10, Top + HeaderHeight - 1));
        }
        Draw.Centered(context, "品", LabelWidth / 2, Top + HeaderHeight / 2 + 2, 9, Palette.Brush(Palette.MutedLight), weight: FontWeight.Bold);

        // String lines, labels and fret wires.
        for (var stringNumber = 1; stringNumber <= 6; stringNumber += 1)
        {
            var cy = staffTop + (stringNumber - 1) * RowHeight + RowHeight / 2;
            var lineWidth = stringNumber >= 5 ? 1.6 : 1.0;
            context.DrawLine(new Pen(Palette.Brush("#A79D89"), lineWidth), new Point(LabelWidth, cy), new Point(Bounds.Width - PadX, cy));
            context.DrawEllipse(Palette.Brush(Palette.PaperDeep), null, new Point(20, cy), 8.5, 8.5);
            Draw.Centered(context, stringNumber.ToString(), 20, cy, 9, Palette.Brush(Palette.Muted), weight: FontWeight.Bold);
            Draw.Centered(context, tuningLabels[stringNumber - 1], 38, cy, 13, Palette.Brush(Palette.InkSoft), AppTheme.Display, FontWeight.SemiBold);
        }
        for (var fret = 0; fret <= FretCount; fret += 1)
        {
            var x = LabelWidth + (fret + 1) * cellWidth;
            if (fret == FretCount) x = Bounds.Width - PadX;
            if (fret == 0)
                context.DrawLine(new Pen(Palette.Brush(Palette.InkSoft), 3), new Point(x, staffTop), new Point(x, staffBottom));
            else
                context.DrawLine(new Pen(Palette.Brush("#2A183B2D"), 1), new Point(x, staffTop + 3), new Point(x, staffBottom - 3));
        }

        // Marker dots.
        var markerY = staffBottom + MarkerHeight / 2 + 1;
        foreach (var fret in new[] { 3, 5, 7, 9, 12, 15 })
        {
            if (fret > FretCount) continue;
            var cx = LabelWidth + (fret + 0.5) * cellWidth;
            if (fret == 12 || fret == 15)
            {
                context.DrawEllipse(Palette.Brush(Palette.LineStrong), null, new Point(cx - 7, markerY), 2.7, 2.7);
                context.DrawEllipse(Palette.Brush(Palette.LineStrong), null, new Point(cx + 7, markerY), 2.7, 2.7);
            }
            else
            {
                context.DrawEllipse(Palette.Brush(Palette.LineStrong), null, new Point(cx, markerY), 2.7, 2.7);
            }
        }

        // Notes.
        var answered = QuizMode && RevealedPc is not null;
        for (var stringNumber = 1; stringNumber <= 6; stringNumber += 1)
        {
            for (var fret = 0; fret <= FretCount; fret += 1)
            {
                var note = MusicTheory.NoteAt(stringNumber, fret, Tuning, RootPc, ScaleId);
                var center = CellCenter(stringNumber, fret);
                var key = $"{stringNumber}-{fret}";
                var inScale = pcsSet.Contains(note.Pc);
                var isRoot = note.Pc == root;
                var isHover = _hover is { } h && h.String == stringNumber && h.Fret == fret;
                var dimmed = !InRange(fret);
                var cellOpacity = dimmed ? 0.28 : 1.0;

                if (QuizMode)
                {
                    var isRevealed = RevealedPc is { } reveal && note.Pc == reveal;
                    var isWrong = WrongCell == key;
                    var opacity = answered && !isRevealed && !isWrong ? 0.36 : cellOpacity;
                    using (context.PushOpacity(opacity))
                    {
                        if (isRevealed)
                        {
                            var rect = new Rect(center.X - 20, center.Y - 15, 40, 30);
                            context.DrawRectangle(Palette.Brush(Palette.Success), null, rect, 15, 15);
                            Draw.Centered(context, MusicTheory.DisplayPitchClass(note.Pc, RootPc, ScaleId), center.X, center.Y, 10.5, Palette.Brush(Palette.Cream), weight: FontWeight.Bold);
                        }
                        else if (isWrong)
                        {
                            var rect = new Rect(center.X - 16, center.Y - 16, 32, 32);
                            context.DrawRectangle(Palette.Brush(Palette.Danger), null, rect, 16, 16);
                            context.DrawEllipse(Palette.Brush(Palette.Cream), null, center, 2.5, 2.5);
                        }
                        else
                        {
                            var pen = new Pen(Palette.Brush("#2E183B2D"), 1, new DashStyle([3, 3], 0));
                            var fill = isHover && !Disabled ? Palette.Brush(Palette.AmberSoft) : Palette.Brush("#0D183B2D");
                            context.DrawEllipse(fill, pen, center, 15.5, 15.5);
                            context.DrawEllipse(Palette.Brush("#59183B2D"), null, center, 2.4, 2.4);
                        }
                    }
                    continue;
                }

                if (!inScale && !ShowOutside) continue;
                using (context.PushOpacity(cellOpacity))
                {
                    if (inScale)
                    {
                        if (isRoot)
                        {
                            context.DrawEllipse(Palette.Brush(Palette.Amber), null, center, 17, 17);
                        }
                        else
                        {
                            context.DrawEllipse(Palette.Brush(Palette.SurfaceStrong), new Pen(Palette.Brush(Palette.LineStrong), 1), center, 17, 17);
                        }
                    }
                    else
                    {
                        var pen = new Pen(Palette.Brush("#2E183B2D"), 1, new DashStyle([3, 3], 0));
                        context.DrawEllipse(isHover ? Palette.Brush(Palette.AmberSoft) : null, pen, center, 14.5, 14.5);
                    }

                    if (isHover)
                    {
                        context.DrawEllipse(null, new Pen(Palette.Brush(isRoot ? Palette.Forest : Palette.AmberDeep), 1.6), center, 20, 20);
                    }

                    string label;
                    if (inScale)
                    {
                        label = LabelMode switch
                        {
                            FretboardLabelMode.Degree => MusicTheory.GetScaleDegreeLabel(note.Pc, RootPc, ScaleId) ?? "",
                            FretboardLabelMode.Interval => MusicTheory.IntervalNames[MusicTheory.NormalizePc(note.Pc - RootPc)].Short,
                            _ => MusicTheory.DisplayPitchClass(note.Pc, RootPc, ScaleId),
                        };
                    }
                    else
                    {
                        label = MusicTheory.DisplayPitchClass(note.Pc, RootPc, ScaleId);
                    }
                    var textColor = inScale ? (isRoot ? Palette.Forest : Palette.Ink) : Palette.MutedLight;
                    var fontSize = label.Length > 2 ? 9.6 : inScale ? 11.5 : 10.2;
                    Draw.Centered(context, label, center.X, center.Y, fontSize, Palette.Brush(textColor), weight: inScale ? FontWeight.Bold : FontWeight.Medium);
                }
            }
        }
    }

    private (int String, int Fret)? HitTest(Point point)
    {
        if (point.X < LabelWidth || point.X > Bounds.Width - PadX) return null;
        var col = (int)Math.Floor((point.X - LabelWidth) / CellWidth);
        var row = (int)Math.Floor((point.Y - Top - HeaderHeight) / RowHeight);
        if (col < 0 || col > FretCount || row < 0 || row > 5) return null;
        return (row + 1, col);
    }

    protected override void OnPointerMoved(PointerEventArgs e)
    {
        base.OnPointerMoved(e);
        var point = e.GetPosition(this);
        var hit = HitTest(point);
        if (hit != _hover)
        {
            _hover = hit;
            InvalidateVisual();
        }
        if (hit is { } h)
        {
            var note = MusicTheory.NoteAt(h.String, h.Fret, Tuning, RootPc, ScaleId);
            _hoverPc = note.Pc;
        }
    }

    protected override void OnPointerExited(PointerEventArgs e)
    {
        base.OnPointerExited(e);
        if (_hover is not null)
        {
            _hover = null;
            InvalidateVisual();
        }
    }

    protected override void OnPointerPressed(PointerPressedEventArgs e)
    {
        base.OnPointerPressed(e);
        if (!e.GetCurrentPoint(this).Properties.IsLeftButtonPressed) return;
        if (QuizMode && Disabled) return;
        var hit = HitTest(e.GetPosition(this));
        if (hit is not { } cell) return;
        e.Handled = true;
        if (QuizMode)
        {
            NoteClicked?.Invoke(MusicTheory.NoteAt(cell.String, cell.Fret, Tuning, RootPc, ScaleId));
            return;
        }
        var note = MusicTheory.NoteAt(cell.String, cell.Fret, Tuning, RootPc, ScaleId);
        var inScale = MusicTheory.IsInScale(note.Pc, RootPc, ScaleId);
        if (!inScale && !ShowOutside) return;
        NoteClicked?.Invoke(note);
    }
}
