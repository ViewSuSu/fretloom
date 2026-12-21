using Avalonia;
using Avalonia.Controls;

namespace Fretloom.Controls;

/// <summary>A wrapping flow layout with consistent horizontal and vertical gaps.</summary>
public sealed class FlowPanel : Panel
{
    public double HorizontalSpacing { get; set; } = 8;
    public double VerticalSpacing { get; set; } = 8;

    protected override Size MeasureOverride(Size availableSize)
    {
        var maxWidth = double.IsInfinity(availableSize.Width) ? 10000 : availableSize.Width;
        double x = 0, y = 0, rowHeight = 0, maxX = 0;
        foreach (var child in Children)
        {
            if (!child.IsVisible) continue;
            child.Measure(new Size(maxWidth, double.PositiveInfinity));
            var width = child.DesiredSize.Width;
            var height = child.DesiredSize.Height;
            if (x > 0 && x + width > maxWidth)
            {
                x = 0;
                y += rowHeight + VerticalSpacing;
                rowHeight = 0;
            }
            x += width + HorizontalSpacing;
            rowHeight = Math.Max(rowHeight, height);
            maxX = Math.Max(maxX, x - HorizontalSpacing);
        }
        return new Size(Math.Min(maxWidth, maxX), y + rowHeight);
    }

    protected override Size ArrangeOverride(Size finalSize)
    {
        var widthLimit = double.IsInfinity(finalSize.Width) ? 10000 : finalSize.Width;
        var rows = new List<(List<Control> Items, double Height)>();
        var current = new List<Control>();
        double x = 0, rowHeight = 0;

        foreach (var child in Children)
        {
            if (!child.IsVisible) continue;
            var width = child.DesiredSize.Width;
            var height = child.DesiredSize.Height;
            if (x > 0 && x + width > widthLimit)
            {
                rows.Add((current, rowHeight));
                current = new List<Control>();
                x = 0;
                rowHeight = 0;
            }
            current.Add(child);
            x += width + HorizontalSpacing;
            rowHeight = Math.Max(rowHeight, height);
        }
        if (current.Count > 0) rows.Add((current, rowHeight));

        var y = 0.0;
        foreach (var (items, height) in rows)
        {
            var cx = 0.0;
            foreach (var child in items)
            {
                var w = child.DesiredSize.Width;
                var h = child.DesiredSize.Height;
                var cy = y + (height - h) / 2.0;
                child.Arrange(new Rect(cx, cy, w, h));
                cx += w + HorizontalSpacing;
            }
            y += height + VerticalSpacing;
        }
        return finalSize;
    }
}

/// <summary>Responsive equal-width card grid: columns collapse as the available width shrinks.</summary>
public sealed class AdaptiveGrid : Panel
{
    public double MinItemWidth { get; set; } = 240;
    public double ColumnSpacing { get; set; } = 16;
    public double RowSpacing { get; set; } = 16;
    public int MaxColumns { get; set; } = 4;

    private (int Columns, double ItemWidth) Metrics(double availableWidth, int itemCount)
    {
        var width = double.IsInfinity(availableWidth) ? 1100 : availableWidth;
        var columns = Math.Clamp(
            (int)Math.Floor((width + ColumnSpacing) / (MinItemWidth + ColumnSpacing)),
            1,
            Math.Max(1, MaxColumns));
        if (itemCount == 4 && columns == 3) columns = 2;
        var itemWidth = (width - (columns - 1) * ColumnSpacing) / columns;
        return (columns, Math.Max(0, itemWidth));
    }

    protected override Size MeasureOverride(Size availableSize)
    {
        var visible = Children.Where(child => child.IsVisible).ToList();
        if (visible.Count == 0) return new Size(0, 0);
        var (columns, itemWidth) = Metrics(availableSize.Width, visible.Count);
        var rowHeights = new List<double>();
        for (var index = 0; index < visible.Count; index += 1)
        {
            visible[index].Measure(new Size(itemWidth, double.PositiveInfinity));
            var row = index / columns;
            while (rowHeights.Count <= row) rowHeights.Add(0);
            rowHeights[row] = Math.Max(rowHeights[row], visible[index].DesiredSize.Height);
        }
        var width = double.IsInfinity(availableSize.Width)
            ? columns * MinItemWidth + (columns - 1) * ColumnSpacing
            : availableSize.Width;
        var height = rowHeights.Sum() + Math.Max(0, rowHeights.Count - 1) * RowSpacing;
        return new Size(width, height);
    }

    protected override Size ArrangeOverride(Size finalSize)
    {
        var visible = Children.Where(child => child.IsVisible).ToList();
        if (visible.Count == 0) return finalSize;
        var (columns, itemWidth) = Metrics(finalSize.Width, visible.Count);
        var y = 0.0;
        for (var rowStart = 0; rowStart < visible.Count; rowStart += columns)
        {
            var rowItems = visible.Skip(rowStart).Take(columns).ToList();
            var rowHeight = rowItems.Max(child => child.DesiredSize.Height);
            for (var column = 0; column < rowItems.Count; column += 1)
            {
                rowItems[column].Arrange(new Rect(column * (itemWidth + ColumnSpacing), y, itemWidth, rowHeight));
            }
            y += rowHeight + RowSpacing;
        }
        return finalSize;
    }
}

/// <summary>Main content + fixed-width aside that stacks into one column on narrow windows.</summary>
public sealed class SplitLayout : Panel
{
    public double SideWidth { get; set; } = 330;
    public double Gap { get; set; } = 17;
    public double Breakpoint { get; set; } = 940;

    private bool IsStacked(double width) => !double.IsInfinity(width) && width < Breakpoint;

    protected override Size MeasureOverride(Size availableSize)
    {
        var visible = Children.Where(child => child.IsVisible).ToList();
        if (visible.Count == 0) return new Size(0, 0);
        if (visible.Count == 1)
        {
            visible[0].Measure(availableSize);
            return visible[0].DesiredSize;
        }
        var width = double.IsInfinity(availableSize.Width) ? 1100 : availableSize.Width;
        if (IsStacked(width))
        {
            var height = 0.0;
            var maxWidth = 0.0;
            foreach (var child in visible)
            {
                child.Measure(new Size(width, double.PositiveInfinity));
                height += child.DesiredSize.Height;
                maxWidth = Math.Max(maxWidth, child.DesiredSize.Width);
            }
            return new Size(width, height + Gap * (visible.Count - 1));
        }
        var mainWidth = Math.Max(0, width - SideWidth - Gap);
        visible[0].Measure(new Size(mainWidth, double.PositiveInfinity));
        visible[1].Measure(new Size(SideWidth, double.PositiveInfinity));
        return new Size(width, Math.Max(visible[0].DesiredSize.Height, visible[1].DesiredSize.Height));
    }

    protected override Size ArrangeOverride(Size finalSize)
    {
        var visible = Children.Where(child => child.IsVisible).ToList();
        if (visible.Count == 0) return finalSize;
        if (visible.Count == 1)
        {
            visible[0].Arrange(new Rect(finalSize));
            return finalSize;
        }
        if (IsStacked(finalSize.Width))
        {
            var y = 0.0;
            foreach (var child in visible)
            {
                child.Arrange(new Rect(0, y, finalSize.Width, child.DesiredSize.Height));
                y += child.DesiredSize.Height + Gap;
            }
            return finalSize;
        }
        var mainWidth = Math.Max(0, finalSize.Width - SideWidth - Gap);
        var height = Math.Max(visible[0].DesiredSize.Height, visible[1].DesiredSize.Height);
        visible[0].Arrange(new Rect(0, 0, mainWidth, height));
        visible[1].Arrange(new Rect(mainWidth + Gap, 0, SideWidth, height));
        return finalSize;
    }
}
