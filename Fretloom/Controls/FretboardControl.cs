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
/// Interactive six-string fretboard rendered with a dark ebony-rosewood fingerboard,
/// ivory bone nut, graduated string gauges, mother-of-pearl inlays, and high-contrast
/// copper/ivory note markers across frets 0–15.
/// </summary>
public sealed class FretboardControl : Control, ICustomHitTest
{
    public int FretCount { get; set; } = 15;
    private const double LabelWidth = 56;
    private const double PadX = 14;
    private const double Top = 10;
    private const double HeaderHeight = 28;
    private const double BoardPadY = 6;
    private const double RowHeight = 42;
    private const double BottomPad = 14;
    private const double MinimumBoardWidth = 640;

    private static readonly double[] StringWidths = [0.85, 1.0, 1.2, 1.45, 1.75, 2.1];
    private static readonly string[] StringColors = ["#CFC8BC", "#C7C0B3", "#BEB6A8", "#B3A99A", "#A69B8B", "#9A8E7D"];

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

    public FretboardControl()
    {
        Cursor = new Cursor(StandardCursorType.Hand);
        ClipToBounds = false;
    }

    bool ICustomHitTest.HitTest(Point point) => new Rect(Bounds.Size).Contains(point);

    private static double TotalHeight => Top + HeaderHeight + BoardPadY * 2 + 6 * RowHeight + BottomPad;

    protected override Size MeasureOverride(Size availableSize)
    {
        var width = double.IsInfinity(availableSize.Width) ? MinimumBoardWidth : Math.Max(MinimumBoardWidth, availableSize.Width);
        return new Size(width, TotalHeight);
    }

    private double CellWidth => (Bounds.Width - LabelWidth - PadX) / (FretCount + 1.0);

    private Point CellCenter(int stringNumber, int fret)
    {
        var x = LabelWidth + (fret + 0.5) * CellWidth;
        var y = Top + HeaderHeight + BoardPadY + (stringNumber - 1) * RowHeight + RowHeight / 2;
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
        var staffHeight = 6 * RowHeight + BoardPadY * 2;
        var staffBottom = staffTop + staffHeight;
        var cellWidth = CellWidth;
        var nutX = LabelWidth + cellWidth;
        var boardRight = Bounds.Width - PadX;

        // 1. Open-string nut gutter (light stone) + dark ebony-rosewood fingerboard plate (frets 1..15)
        var openRect = new Rect(LabelWidth, staffTop, cellWidth, staffHeight);
        context.DrawRectangle(Palette.Brush(Palette.PaperSoft), null, openRect, 4, 0);

        var neckRect = new Rect(nutX, staffTop, Math.Max(0, boardRight - nutX), staffHeight);
        context.DrawRectangle(Palette.Brush(Palette.FretboardBg), new Pen(Palette.Brush(Palette.FretboardWell), 1), neckRect, 0, 5);

        // Subtle inner binding lines along top & bottom of fingerboard
        context.DrawLine(new Pen(Palette.Brush("#34302C"), 1), new Point(nutX, staffTop + 1.5), new Point(boardRight - 2, staffTop + 1.5));
        context.DrawLine(new Pen(Palette.Brush("#171513"), 1), new Point(nutX, staffBottom - 1.5), new Point(boardRight - 2, staffBottom - 1.5));

        // 2. Position range spotlight wash
        if (HasPositionRange)
        {
            var x0 = LabelWidth + Math.Max(0, PositionStart) * cellWidth;
            var x1 = LabelWidth + (Math.Min(FretCount, PositionEnd) + 1) * cellWidth;
            context.DrawRectangle(Draw.Alpha(Palette.Amber, 26), new Pen(Draw.Alpha(Palette.Amber, 110), 1.2), new Rect(x0, staffTop - 2, x1 - x0, staffHeight + 4), 4, 4);
        }

        // 3. Mother-of-pearl inlay markers centered inside the wood fingerboard
        var midY = staffTop + staffHeight / 2;
        var doubleY1 = staffTop + BoardPadY + 1.5 * RowHeight;
        var doubleY2 = staffTop + BoardPadY + 4.5 * RowHeight;
        foreach (var fret in new[] { 3, 5, 7, 9, 12, 15 })
        {
            if (fret > FretCount) continue;
            var cx = LabelWidth + (fret + 0.5) * cellWidth;
            var inlayBrush = Palette.Brush("#4A453F");
            var inlayRim = new Pen(Palette.Brush("#5E5850"), 0.8);
            if (fret == 12 || fret == 15)
            {
                context.DrawEllipse(inlayBrush, inlayRim, new Point(cx, doubleY1), 4.2, 4.2);
                context.DrawEllipse(inlayBrush, inlayRim, new Point(cx, doubleY2), 4.2, 4.2);
            }
            else
            {
                context.DrawEllipse(inlayBrush, inlayRim, new Point(cx, midY), 4.5, 4.5);
            }
        }

        // 4. Fret numbers header (tabular monospace)
        for (var fret = 0; fret <= FretCount; fret += 1)
        {
            var cx = LabelWidth + (fret + 0.5) * cellWidth;
            var inRange = InRange(fret);
            var isMarker = fret is 3 or 5 or 7 or 9 or 12 or 15;
            var color = inRange
                ? (HasPositionRange ? Palette.AmberDeep : isMarker ? Palette.Ink : Palette.Muted)
                : Palette.MutedLight;
            using (context.PushOpacity(inRange ? 1.0 : 0.35))
            {
                Draw.Centered(context, fret.ToString(), cx, Top + HeaderHeight / 2, 10.5, Palette.Brush(color), AppTheme.Mono, isMarker || HasPositionRange ? FontWeight.Bold : FontWeight.Medium);
            }
            if (HasPositionRange && inRange)
                context.DrawLine(new Pen(Palette.Brush(Palette.Amber), 2), new Point(cx - 8, staffTop - 3), new Point(cx + 8, staffTop - 3));
        }
        Draw.Centered(context, "品", LabelWidth / 2, Top + HeaderHeight / 2, 9.5, Palette.Brush(Palette.MutedLight), weight: FontWeight.SemiBold);

        // 5. Nickel fret wires + ivory bone nut
        for (var fret = 1; fret <= FretCount; fret += 1)
        {
            var x = fret == FretCount ? boardRight : LabelWidth + (fret + 1) * cellWidth;
            context.DrawLine(new Pen(Palette.Brush(Palette.FretWire), 1.25), new Point(x, staffTop + 1), new Point(x, staffBottom - 1));
        }
        // Ivory bone nut
        context.DrawRectangle(Palette.Brush(Palette.BoneNut), new Pen(Palette.Brush("#ACA496"), 0.8), new Rect(nutX - 2.5, staffTop, 5, staffHeight), 1, 1);

        // 6. Graduated guitar strings & left gutter tuning labels
        for (var stringNumber = 1; stringNumber <= 6; stringNumber += 1)
        {
            var idx = stringNumber - 1;
            var cy = staffTop + BoardPadY + idx * RowHeight + RowHeight / 2;
            var lineWidth = StringWidths[idx];
            // Light side of string over open gutter
            context.DrawLine(new Pen(Palette.Brush("#B8B2A7"), lineWidth), new Point(LabelWidth, cy), new Point(nutX - 2.5, cy));
            // Metallic phosphor-bronze/steel string across dark fingerboard
            context.DrawLine(new Pen(Palette.Brush(StringColors[idx]), lineWidth), new Point(nutX + 2.5, cy), new Point(boardRight, cy));

            // String number badge + tuning letter
            context.DrawRectangle(Palette.Brush(Palette.PaperDeep), null, new Rect(10, cy - 8, 16, 16), 4, 4);
            Draw.Centered(context, stringNumber.ToString(), 18, cy, 9, Palette.Brush(Palette.Muted), AppTheme.Mono, FontWeight.SemiBold);
            Draw.Centered(context, tuningLabels[idx], 40, cy, 12, Palette.Brush(Palette.Ink), AppTheme.Mono, FontWeight.Bold);
        }

        // 7. Interactive notes
        var dotScale = Math.Clamp(cellWidth / 40.0, 0.84, 1.0);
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
                var isOpen = fret == 0;
                var cellOpacity = dimmed ? 0.25 : 1.0;

                if (QuizMode)
                {
                    var isRevealed = RevealedPc is { } reveal && note.Pc == reveal;
                    var isWrong = WrongCell == key;
                    var opacity = answered && !isRevealed && !isWrong ? 0.34 : cellOpacity;
                    using (context.PushOpacity(opacity))
                    {
                        if (isRevealed)
                        {
                            var rect = new Rect(center.X - 18, center.Y - 13, 36, 26);
                            context.DrawRectangle(Palette.Brush(Palette.Success), new Pen(Palette.Brush("#FFFFFF"), 1.2), rect, 6, 6);
                            Draw.Centered(context, MusicTheory.DisplayPitchClass(note.Pc, RootPc, ScaleId), center.X, center.Y, 10.5, Palette.Brush(Palette.White), AppTheme.Mono, FontWeight.Bold);
                        }
                        else if (isWrong)
                        {
                            context.DrawEllipse(Palette.Brush(Palette.Danger), new Pen(Palette.Brush("#FFFFFF"), 1.2), center, 13.5, 13.5);
                            Draw.Centered(context, "×", center.X, center.Y - 0.5, 13, Palette.Brush(Palette.White), weight: FontWeight.Bold);
                        }
                        else if (isHover && !Disabled)
                        {
                            context.DrawEllipse(Draw.Alpha(Palette.Amber, 70), new Pen(Palette.Brush(Palette.Amber), 1.5), center, 13.5, 13.5);
                            context.DrawEllipse(Palette.Brush(Palette.White), null, center, 2.6, 2.6);
                        }
                        else
                        {
                            var dotColor = isOpen ? "#B9B3A8" : "#565049";
                            context.DrawEllipse(Palette.Brush(dotColor), null, center, 2.8, 2.8);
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
                            var r = 15.5 * dotScale;
                            context.DrawEllipse(Palette.Brush(Palette.Amber), new Pen(Palette.Brush(isOpen ? Palette.Surface : "#1B1917"), 1.4), center, r, r);
                        }
                        else
                        {
                            var r = 15.0 * dotScale;
                            var fill = isOpen ? Palette.Surface : "#F4F2EC";
                            var rim = isOpen ? Palette.LineStrong : "#1B1917";
                            context.DrawEllipse(Palette.Brush(fill), new Pen(Palette.Brush(rim), 1.2), center, r, r);
                        }
                    }
                    else
                    {
                        var r = 13.0 * dotScale;
                        var fill = isHover ? Draw.Alpha(Palette.Amber, 55) : Palette.Brush(isOpen ? "#EFECE5" : "#332F2B");
                        var rim = isOpen ? Palette.LineStrong : "#524C45";
                        context.DrawEllipse(fill, new Pen(Palette.Brush(rim), 1), center, r, r);
                    }

                    if (isHover)
                    {
                        var hr = 18.2 * dotScale;
                        context.DrawEllipse(null, new Pen(Palette.Brush(isRoot ? Palette.White : Palette.Amber), 1.8), center, hr, hr);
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

                    var textColor = inScale
                        ? (isRoot ? Palette.White : Palette.Ink)
                        : (isOpen ? Palette.Muted : "#A49E94");
                    var fontSize = (label.Length > 2 ? 9.5 : inScale ? 11 : 9.8) * Math.Clamp(dotScale + 0.06, 0.9, 1.0);
                    Draw.Centered(context, label, center.X, center.Y, fontSize, Palette.Brush(textColor), AppTheme.Mono, inScale ? FontWeight.Bold : FontWeight.Medium);
                }
            }
        }
    }

    private (int String, int Fret)? HitTest(Point point)
    {
        if (point.X < LabelWidth || point.X > Bounds.Width - PadX) return null;
        var col = (int)Math.Floor((point.X - LabelWidth) / CellWidth);
        var row = (int)Math.Floor((point.Y - Top - HeaderHeight - BoardPadY) / RowHeight);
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
