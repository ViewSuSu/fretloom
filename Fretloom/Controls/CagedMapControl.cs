using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Media;
using Avalonia.Rendering;
using Fretloom.Core;
using Fretloom.Core.Data;

namespace Fretloom.Controls;

/// <summary>
/// Whole-neck CAGED map for C major: a 0–15 fretboard with all five shapes placed at
/// their real positions. The selected shape gets an amber wash, larger chord-tone dots
/// with note letters and a filled label pill. Click a pill, a dot or a shape's region
/// to select it; <see cref="ShapeSelected"/> reports the new index.
/// </summary>
public sealed class CagedMapControl : Control, ICustomHitTest
{
    /// <summary>Narrowest layout we draw at; the host scrolls horizontally below this.</summary>
    public const double MinimumWidth = 660;

    private const double Gutter = 50;
    private const double PadX = 10;
    private const double TopPad = 4;
    private const double LabelBand = 28;
    private const double HeaderHeight = 18;
    private const double RowHeight = 30;
    private const double MarkerHeight = 14;
    private const double BottomPad = 2;
    private const double PillHeight = 24;

    private static readonly int[] MarkerFrets = [3, 5, 7, 9, 12, 15];
    private static readonly string[] TuningByRow = ["e", "B", "G", "D", "A", "E"]; // row 0 = string 1 (high e)

    private IReadOnlyList<CagedShape> _shapes = ChordLibrary.CagedCMajor;
    private int _selectedIndex;
    private int _hoverIndex = -1;

    private sealed record PillVisual(Rect Rect, FormattedText Letter, FormattedText Type, FormattedText Span, IBrush Fill, Pen? Border);

    public CagedMapControl()
    {
        Cursor = new Cursor(StandardCursorType.Hand);
        Focusable = false;
        AutomationProperties.SetName(this, "CAGED 五型地图：C 大调五种形状在 0–15 品的位置，点击形状可切换");
    }

    /// <summary>Custom-drawn controls need an explicit hit area so pointer presses reach them.</summary>
    bool ICustomHitTest.HitTest(Point point) => new Rect(Bounds.Size).Contains(point);

    public IReadOnlyList<CagedShape> Shapes
    {
        get => _shapes;
        set
        {
            _shapes = value ?? [];
            _selectedIndex = Math.Clamp(_selectedIndex, 0, Math.Max(0, _shapes.Count - 1));
            _hoverIndex = -1;
            InvalidateVisual();
        }
    }

    public int SelectedIndex
    {
        get => _selectedIndex;
        set
        {
            var next = Math.Clamp(value, 0, Math.Max(0, _shapes.Count - 1));
            if (next == _selectedIndex) return;
            _selectedIndex = next;
            InvalidateVisual();
        }
    }

    /// <summary>Raised with the index of the shape the user clicked.</summary>
    public event Action<int>? ShapeSelected;

    private static double TotalHeight => TopPad + LabelBand + HeaderHeight + 6 * RowHeight + MarkerHeight + BottomPad;
    private double CellWidth => Math.Max(1, (Bounds.Width - Gutter - PadX) / 16.0);
    private double StaffTop => TopPad + LabelBand + HeaderHeight;
    private double StaffBottom => StaffTop + 6 * RowHeight;
    private double PillTop => TopPad + (LabelBand - PillHeight) / 2;
    private double YOfRow(int row) => StaffTop + row * RowHeight + RowHeight / 2;

    /// <summary>X coordinate (in control space) of the centre of a shape's fret span.</summary>
    public double CenterXOf(int index)
    {
        if (index < 0 || index >= _shapes.Count) return 0;
        var span = SpanOf(_shapes[index]);
        var cell = Bounds.Width > 1 ? CellWidth : (MinimumWidth - Gutter - PadX) / 16.0;
        return Gutter + ((span.Min + span.Max) / 2.0 + 0.5) * cell;
    }

    protected override Size MeasureOverride(Size availableSize)
    {
        var width = double.IsInfinity(availableSize.Width) ? MinimumWidth : Math.Max(MinimumWidth, availableSize.Width);
        return new Size(width, TotalHeight);
    }

    private static (int Min, int Max) SpanOf(CagedShape shape)
    {
        var min = int.MaxValue;
        var max = int.MinValue;
        foreach (var fret in shape.Frets)
        {
            if (fret < 0) continue;
            if (fret < min) min = fret;
            if (fret > max) max = fret;
        }
        return min == int.MaxValue ? (0, 0) : (min, max);
    }

    private static bool InSpan(CagedShape shape, int fret)
    {
        var span = SpanOf(shape);
        return fret >= span.Min && fret <= span.Max;
    }

    public override void Render(DrawingContext context)
    {
        if (_shapes.Count == 0 || Bounds.Width < 2 || Bounds.Height < 2) return;
        var right = Bounds.Width - PadX;
        var cell = CellWidth;
        var staffTop = StaffTop;
        var staffBottom = StaffBottom;

        // 1. Shape washes, behind the board so strings and wires stay crisp.
        for (var i = 0; i < _shapes.Count; i += 1)
        {
            if (i == _selectedIndex) continue;
            if (i == _hoverIndex) DrawWash(context, _shapes[i], Draw.Alpha(Palette.Amber, 16), null);
        }
        if (_selectedIndex >= 0 && _selectedIndex < _shapes.Count)
            DrawWash(context, _shapes[_selectedIndex], Draw.Alpha(Palette.Amber, 30), new Pen(Palette.Brush(Palette.Amber), 1.2));

        // 2. Fret numbers; the selected shape's frets are highlighted.
        for (var fret = 0; fret <= 15; fret += 1)
        {
            var inSpan = _selectedIndex >= 0 && _selectedIndex < _shapes.Count && InSpan(_shapes[_selectedIndex], fret);
            Draw.Centered(context, fret.ToString(), Gutter + (fret + 0.5) * cell, TopPad + LabelBand + HeaderHeight / 2 + 1, 9.5,
                Palette.Brush(inSpan ? Palette.AmberDeep : Palette.Muted), weight: inSpan ? FontWeight.Bold : FontWeight.SemiBold);
        }
        Draw.Centered(context, "品", Gutter / 2, TopPad + LabelBand + HeaderHeight / 2 + 1, 8.5, Palette.Brush(Palette.MutedLight), weight: FontWeight.Bold);

        // 3. Strings + gutter labels (string 1 / high e on top, matching the atlas fretboard).
        for (var row = 0; row < 6; row += 1)
        {
            var cy = YOfRow(row);
            var lineWidth = row == 5 ? 1.7 : row == 4 ? 1.5 : row == 3 ? 1.25 : 0.95;
            context.DrawLine(new Pen(Palette.Brush("#A79D89"), lineWidth), new Point(Gutter, cy), new Point(right, cy));
            context.DrawEllipse(Palette.Brush(Palette.PaperDeep), null, new Point(13, cy), 7.6, 7.6);
            Draw.Centered(context, (row + 1).ToString(), 13, cy, 8.5, Palette.Brush(Palette.Muted), weight: FontWeight.Bold);
            Draw.Centered(context, TuningByRow[row], 32, cy, 12, Palette.Brush(Palette.InkSoft), AppTheme.Display, FontWeight.SemiBold);
        }

        // 4. Nut + fret wires.
        var nutX = Gutter + cell;
        context.DrawLine(new Pen(Palette.Brush(Palette.InkSoft), 3.2, null, PenLineCap.Round, PenLineJoin.Round), new Point(nutX, staffTop), new Point(nutX, staffBottom));
        for (var fret = 1; fret <= 15; fret += 1)
        {
            var x = Gutter + (fret + 1) * cell;
            context.DrawLine(new Pen(Palette.Brush("#2A183B2D"), 1), new Point(x, staffTop + 3), new Point(x, staffBottom - 3));
        }

        // 5. Marker dots below the board.
        var markerY = staffBottom + 8;
        foreach (var fret in MarkerFrets)
        {
            var cx = Gutter + (fret + 0.5) * cell;
            if (fret is 12 or 15)
            {
                context.DrawEllipse(Palette.Brush(Palette.LineStrong), null, new Point(cx - 6, markerY), 2.4, 2.4);
                context.DrawEllipse(Palette.Brush(Palette.LineStrong), null, new Point(cx + 6, markerY), 2.4, 2.4);
            }
            else
            {
                context.DrawEllipse(Palette.Brush(Palette.LineStrong), null, new Point(cx, markerY), 2.4, 2.4);
            }
        }

        // 6. Chord tones: unselected shapes first, the selected shape on top.
        for (var i = 0; i < _shapes.Count; i += 1)
            if (i != _selectedIndex) DrawShapeDots(context, _shapes[i], false);
        if (_selectedIndex >= 0 && _selectedIndex < _shapes.Count)
            DrawShapeDots(context, _shapes[_selectedIndex], true);

        // 7. Label pills (letter + 型 + fret span).
        for (var i = 0; i < _shapes.Count; i += 1)
        {
            var pill = PillFor(i, i == _selectedIndex, i == _hoverIndex);
            context.DrawRectangle(pill.Fill, pill.Border, pill.Rect, 12, 12);
            context.DrawText(pill.Letter, new Point(pill.Rect.X + 9, pill.Rect.Y + (PillHeight - pill.Letter.Height) / 2));
            context.DrawText(pill.Type, new Point(pill.Rect.X + 9 + pill.Letter.Width, pill.Rect.Y + (PillHeight - pill.Type.Height) / 2 + 1));
            context.DrawText(pill.Span, new Point(pill.Rect.X + 9 + pill.Letter.Width + pill.Type.Width + 5, pill.Rect.Y + (PillHeight - pill.Span.Height) / 2 + 0.5));
        }
    }

    private void DrawWash(DrawingContext context, CagedShape shape, IBrush fill, Pen? border)
    {
        var span = SpanOf(shape);
        var left = Math.Max(Gutter, Gutter + span.Min * CellWidth - 4);
        var right = Math.Min(Bounds.Width - PadX, Gutter + (span.Max + 1) * CellWidth + 4);
        var rect = new Rect(left, StaffTop - 5, Math.Max(0, right - left), StaffBottom - StaffTop + 10);
        context.DrawRectangle(fill, border, rect, 10, 10);
    }

    private void DrawShapeDots(DrawingContext context, CagedShape shape, bool selected)
    {
        if (shape.Frets.Length < 6) return;
        for (var index = 0; index < 6; index += 1)
        {
            var fret = shape.Frets[index];
            if (fret < 0) continue;
            var stringNumber = 6 - index;
            var cx = Gutter + (fret + 0.5) * CellWidth;
            var cy = YOfRow(stringNumber - 1);
            var pc = MusicTheory.NoteAt(stringNumber, fret, TuningId.Standard).Pc;
            var isRoot = pc == MusicTheory.NormalizePc(0);
            var center = new Point(cx, cy);
            if (selected)
            {
                // A surface-coloured halo lifts the selected dots above shared boundary notes.
                context.DrawEllipse(Palette.Brush(Palette.SurfaceStrong), null, center, 11.2, 11.2);
                context.DrawEllipse(Palette.Brush(isRoot ? Palette.Amber : Palette.Sage), new Pen(Palette.Brush(isRoot ? Palette.Amber : Palette.SageDeep), 1.4), center, 9.2, 9.2);
                var label = isRoot ? "C" : MusicTheory.PitchClassName(pc);
                Draw.Centered(context, label, cx, cy, 9.5, Palette.Brush(Palette.Forest), weight: FontWeight.Bold);
            }
            else
            {
                var fill = isRoot ? Draw.Alpha(Palette.Amber, 165) : Palette.Brush(Palette.Sage);
                var border = isRoot ? new Pen(Draw.Alpha(Palette.AmberDeep, 90), 1) : new Pen(Palette.Brush(Palette.SageDeep), 1);
                context.DrawEllipse(fill, border, center, 6.4, 6.4);
            }
        }
    }

    private PillVisual PillFor(int index, bool selected, bool hovered)
    {
        var shape = _shapes[index];
        var span = SpanOf(shape);
        var cx = Gutter + ((span.Min + span.Max) / 2.0 + 0.5) * CellWidth;
        var letterColor = selected ? Palette.Forest : Palette.Ink;
        var metaColor = selected ? Palette.Forest : Palette.Muted;
        var letter = Draw.Text(shape.Shape.Length > 0 ? shape.Shape[..1] : "?", 14, Palette.Brush(letterColor), AppTheme.Display, FontWeight.Bold);
        var type = Draw.Text(" 型", 10, Palette.Brush(metaColor), AppTheme.Sans, FontWeight.Bold);
        var spanText = Draw.Text(shape.Position, 9.5, Palette.Brush(metaColor), AppTheme.Sans, FontWeight.SemiBold);
        var width = 9 + letter.Width + type.Width + 5 + spanText.Width + 9;
        var left = Math.Clamp(cx - width / 2, 2, Math.Max(2, Bounds.Width - PadX - width));
        var rect = new Rect(left, PillTop, width, PillHeight);
        IBrush fill;
        Pen? border;
        if (selected)
        {
            fill = Palette.Brush(Palette.Amber);
            border = null;
        }
        else if (hovered)
        {
            fill = Palette.Brush(Palette.AmberSoft);
            border = new Pen(Palette.Brush(Palette.Amber), 1);
        }
        else
        {
            fill = Palette.Brush(Palette.SurfaceStrong);
            border = new Pen(Palette.Brush(Palette.Line), 1);
        }
        return new PillVisual(rect, letter, type, spanText, fill, border);
    }

    private int HitTest(Point point)
    {
        if (_shapes.Count == 0) return -1;

        // Label pills first: they are the most explicit target.
        for (var i = 0; i < _shapes.Count; i += 1)
            if (PillFor(i, false, false).Rect.Contains(point)) return i;

        if (point.Y >= StaffTop - 6 && point.Y <= StaffBottom + 6)
        {
            // Prefer the currently selected shape's dots so shared boundary notes stay put.
            if (ContainsDot(_selectedIndex, point)) return _selectedIndex;
            for (var i = 0; i < _shapes.Count; i += 1)
                if (i != _selectedIndex && ContainsDot(i, point)) return i;

            // Anywhere else on the board: the nearest shape span wins.
            var fretPos = (point.X - Gutter) / CellWidth - 0.5;
            var best = -1;
            var bestDistance = double.MaxValue;
            for (var i = 0; i < _shapes.Count; i += 1)
            {
                var span = SpanOf(_shapes[i]);
                var distance = Math.Abs(fretPos - (span.Min + span.Max) / 2.0);
                if (distance < bestDistance)
                {
                    bestDistance = distance;
                    best = i;
                }
            }
            return best;
        }
        return -1;
    }

    private bool ContainsDot(int shapeIndex, Point point)
    {
        if (shapeIndex < 0 || shapeIndex >= _shapes.Count) return false;
        var shape = _shapes[shapeIndex];
        if (shape.Frets.Length < 6) return false;
        for (var index = 0; index < 6; index += 1)
        {
            var fret = shape.Frets[index];
            if (fret < 0) continue;
            var cx = Gutter + (fret + 0.5) * CellWidth;
            var cy = YOfRow(5 - index);
            if (Math.Abs(point.X - cx) <= 10 && Math.Abs(point.Y - cy) <= 10) return true;
        }
        return false;
    }

    protected override void OnPointerMoved(PointerEventArgs e)
    {
        base.OnPointerMoved(e);
        var hit = HitTest(e.GetPosition(this));
        if (hit == _hoverIndex) return;
        _hoverIndex = hit;
        InvalidateVisual();
    }

    protected override void OnPointerExited(PointerEventArgs e)
    {
        base.OnPointerExited(e);
        if (_hoverIndex == -1) return;
        _hoverIndex = -1;
        InvalidateVisual();
    }

    protected override void OnPointerPressed(PointerPressedEventArgs e)
    {
        base.OnPointerPressed(e);
        if (!e.GetCurrentPoint(this).Properties.IsLeftButtonPressed) return;
        var hit = HitTest(e.GetPosition(this));
        if (hit < 0) return;
        e.Handled = true;
        if (hit == _selectedIndex) return;
        SelectedIndex = hit;
        ShapeSelected?.Invoke(hit);
    }
}
