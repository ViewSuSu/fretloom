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
/// Whole-neck CAGED map for C major on an ebony-rosewood fingerboard (frets 0–15).
/// The selected shape gets a copper spotlight window, high-contrast labeled chord-tone
/// dots, and an active fret-span tag above the neck.
/// </summary>
public sealed class CagedMapControl : Control, ICustomHitTest
{
    public const double MinimumWidth = 620;

    private const double Gutter = 52;
    private const double PadX = 12;
    private const double TopPad = 6;
    private const double LabelBand = 26;
    private const double HeaderHeight = 20;
    private const double RowHeight = 30;
    private const double BottomPad = 8;
    private const double TagHeight = 22;

    private static readonly int[] MarkerFrets = [3, 5, 7, 9, 12, 15];
    private static readonly string[] TuningByRow = ["e", "B", "G", "D", "A", "E"];
    private static readonly double[] StringWidths = [0.85, 1.0, 1.15, 1.35, 1.65, 1.95];
    private static readonly string[] StringColors = ["#CFC8BC", "#C7C0B3", "#BEB6A8", "#B3A99A", "#A69B8B", "#9A8E7D"];

    private IReadOnlyList<CagedShape> _shapes = ChordLibrary.CagedCMajor;
    private int _selectedIndex;
    private int _hoverIndex = -1;

    private sealed record TagVisual(Rect Rect, FormattedText Letter, FormattedText Type, FormattedText Span, IBrush Fill, Pen? Border);

    public CagedMapControl()
    {
        Cursor = new Cursor(StandardCursorType.Hand);
        Focusable = false;
        AutomationProperties.SetName(this, "CAGED 五型地图：C 大调五种形状在 0–15 品的位置，点击形状可切换");
    }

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

    public event Action<int>? ShapeSelected;

    private static double TotalHeight => TopPad + LabelBand + HeaderHeight + 6 * RowHeight + BottomPad;
    private double CellWidth => Math.Max(1, (Bounds.Width - Gutter - PadX) / 16.0);
    private double StaffTop => TopPad + LabelBand + HeaderHeight;
    private double StaffBottom => StaffTop + 6 * RowHeight;
    private double TagTop => TopPad + (LabelBand - TagHeight) / 2;
    private double YOfRow(int row) => StaffTop + row * RowHeight + RowHeight / 2;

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
        var staffHeight = 6 * RowHeight;
        var staffBottom = StaffBottom;
        var nutX = Gutter + cell;

        // 1. Fingerboard surfaces
        context.DrawRectangle(Palette.Brush(Palette.PaperSoft), null, new Rect(Gutter, staffTop, cell, staffHeight), 4, 0);
        context.DrawRectangle(Palette.Brush(Palette.FretboardBg), new Pen(Palette.Brush(Palette.FretboardWell), 1), new Rect(nutX, staffTop, Math.Max(0, right - nutX), staffHeight), 0, 5);

        // 2. Pearl inlays
        var midY = staffTop + staffHeight / 2;
        var doubleY1 = staffTop + 1.5 * RowHeight;
        var doubleY2 = staffTop + 4.5 * RowHeight;
        foreach (var fret in MarkerFrets)
        {
            var cx = Gutter + (fret + 0.5) * cell;
            var inlayBrush = Palette.Brush("#4A453F");
            if (fret is 12 or 15)
            {
                context.DrawEllipse(inlayBrush, null, new Point(cx, doubleY1), 3.4, 3.4);
                context.DrawEllipse(inlayBrush, null, new Point(cx, doubleY2), 3.4, 3.4);
            }
            else
            {
                context.DrawEllipse(inlayBrush, null, new Point(cx, midY), 3.6, 3.6);
            }
        }

        // 3. Shape spotlight washes
        for (var i = 0; i < _shapes.Count; i += 1)
        {
            if (i == _selectedIndex) continue;
            if (i == _hoverIndex) DrawWash(context, _shapes[i], Draw.Alpha(Palette.Amber, 22), null);
        }
        if (_selectedIndex >= 0 && _selectedIndex < _shapes.Count)
            DrawWash(context, _shapes[_selectedIndex], Draw.Alpha(Palette.Amber, 42), new Pen(Palette.Brush(Palette.Amber), 1.4));

        // 4. Fret numbers
        for (var fret = 0; fret <= 15; fret += 1)
        {
            var inSpan = _selectedIndex >= 0 && _selectedIndex < _shapes.Count && InSpan(_shapes[_selectedIndex], fret);
            Draw.Centered(context, fret.ToString(), Gutter + (fret + 0.5) * cell, TopPad + LabelBand + HeaderHeight / 2, 9.5,
                Palette.Brush(inSpan ? Palette.AmberDeep : Palette.Muted), AppTheme.Mono, inSpan ? FontWeight.Bold : FontWeight.Medium);
        }
        Draw.Centered(context, "品", Gutter / 2, TopPad + LabelBand + HeaderHeight / 2, 8.5, Palette.Brush(Palette.MutedLight), weight: FontWeight.SemiBold);

        // 5. Nickel fret wires & bone nut
        for (var fret = 1; fret <= 15; fret += 1)
        {
            var x = Gutter + (fret + 1) * cell;
            context.DrawLine(new Pen(Palette.Brush(Palette.FretWire), 1.1), new Point(x, staffTop + 1), new Point(x, staffBottom - 1));
        }
        context.DrawRectangle(Palette.Brush(Palette.BoneNut), new Pen(Palette.Brush("#ACA496"), 0.8), new Rect(nutX - 2.2, staffTop, 4.4, staffHeight), 1, 1);

        // 6. Graduated strings + gutter labels
        for (var row = 0; row < 6; row += 1)
        {
            var cy = YOfRow(row);
            var lineWidth = StringWidths[row];
            context.DrawLine(new Pen(Palette.Brush("#B8B2A7"), lineWidth), new Point(Gutter, cy), new Point(nutX - 2.2, cy));
            context.DrawLine(new Pen(Palette.Brush(StringColors[row]), lineWidth), new Point(nutX + 2.2, cy), new Point(right, cy));
            context.DrawRectangle(Palette.Brush(Palette.PaperDeep), null, new Rect(6, cy - 7, 15, 14), 3, 3);
            Draw.Centered(context, (row + 1).ToString(), 13.5, cy, 8.5, Palette.Brush(Palette.Muted), AppTheme.Mono, FontWeight.SemiBold);
            Draw.Centered(context, TuningByRow[row], 34, cy, 11.5, Palette.Brush(Palette.Ink), AppTheme.Mono, FontWeight.Bold);
        }

        // 7. Chord tones
        for (var i = 0; i < _shapes.Count; i += 1)
            if (i != _selectedIndex) DrawShapeDots(context, _shapes[i], false);
        if (_selectedIndex >= 0 && _selectedIndex < _shapes.Count)
            DrawShapeDots(context, _shapes[_selectedIndex], true);

        // 8. Position tags above the neck
        for (var i = 0; i < _shapes.Count; i += 1)
        {
            var tag = TagFor(i, i == _selectedIndex, i == _hoverIndex);
            context.DrawRectangle(tag.Fill, tag.Border, tag.Rect, 5, 5);
            context.DrawText(tag.Letter, new Point(tag.Rect.X + 8, tag.Rect.Y + (TagHeight - tag.Letter.Height) / 2));
            context.DrawText(tag.Type, new Point(tag.Rect.X + 8 + tag.Letter.Width, tag.Rect.Y + (TagHeight - tag.Type.Height) / 2 + 0.5));
            context.DrawText(tag.Span, new Point(tag.Rect.X + 8 + tag.Letter.Width + tag.Type.Width + 5, tag.Rect.Y + (TagHeight - tag.Span.Height) / 2 + 0.5));
        }
    }

    private void DrawWash(DrawingContext context, CagedShape shape, IBrush fill, Pen? border)
    {
        var span = SpanOf(shape);
        var left = Math.Max(Gutter, Gutter + span.Min * CellWidth - 2);
        var right = Math.Min(Bounds.Width - PadX, Gutter + (span.Max + 1) * CellWidth + 2);
        var rect = new Rect(left, StaffTop - 2, Math.Max(0, right - left), StaffBottom - StaffTop + 4);
        context.DrawRectangle(fill, border, rect, 4, 4);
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
            var isOpen = fret == 0;
            if (selected)
            {
                var rim = isOpen ? Palette.LineStrong : "#1A1816";
                context.DrawEllipse(Palette.Brush(isRoot ? Palette.Amber : "#F4F2EC"), new Pen(Palette.Brush(rim), 1.3), center, 9.8, 9.8);
                var label = isRoot ? "C" : MusicTheory.PitchClassName(pc);
                Draw.Centered(context, label, cx, cy, 9.5, Palette.Brush(isRoot ? Palette.White : Palette.Ink), AppTheme.Mono, FontWeight.Bold);
            }
            else
            {
                var fill = isRoot ? Draw.Alpha(Palette.Amber, 165) : Palette.Brush(isOpen ? "#D4D0C6" : "#8E887E");
                context.DrawEllipse(fill, null, center, 5.2, 5.2);
            }
        }
    }

    private TagVisual TagFor(int index, bool selected, bool hovered)
    {
        var shape = _shapes[index];
        var span = SpanOf(shape);
        var cx = Gutter + ((span.Min + span.Max) / 2.0 + 0.5) * CellWidth;
        var letterColor = selected ? Palette.White : Palette.Ink;
        var metaColor = selected ? "#E6FFFFFF" : Palette.Muted;
        var letter = Draw.Text(shape.Shape.Length > 0 ? shape.Shape[..1] : "?", 12, Palette.Brush(letterColor), AppTheme.Mono, FontWeight.Bold);
        var type = Draw.Text(" 型", 9.5, Palette.Brush(metaColor), AppTheme.Sans, FontWeight.SemiBold);
        var spanText = Draw.Text(shape.Position, 9.5, Palette.Brush(metaColor), AppTheme.Mono, FontWeight.Medium);
        var width = 8 + letter.Width + type.Width + 5 + spanText.Width + 8;
        var left = Math.Clamp(cx - width / 2, 2, Math.Max(2, Bounds.Width - PadX - width));
        var rect = new Rect(left, TagTop, width, TagHeight);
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
            fill = Palette.Brush(Palette.Surface);
            border = new Pen(Palette.Brush(Palette.Line), 1);
        }
        return new TagVisual(rect, letter, type, spanText, fill, border);
    }

    private int HitTest(Point point)
    {
        if (_shapes.Count == 0) return -1;

        for (var i = 0; i < _shapes.Count; i += 1)
            if (TagFor(i, false, false).Rect.Contains(point)) return i;

        if (point.Y >= StaffTop - 6 && point.Y <= StaffBottom + 6)
        {
            if (ContainsDot(_selectedIndex, point)) return _selectedIndex;
            for (var i = 0; i < _shapes.Count; i += 1)
                if (i != _selectedIndex && ContainsDot(i, point)) return i;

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
