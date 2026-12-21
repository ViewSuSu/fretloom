using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;

namespace Fretloom.Controls;

/// <summary>
/// Compact studio page header: direct title, optional concise subtitle, right-aligned
/// controls, and a subtle hairline rule separating header from workspace.
/// </summary>
public sealed class PageHeaderControl : UserControl
{
    private readonly Grid _layout = new();
    private readonly TextBlock _titleBlock;
    private readonly StackPanel _copy;
    private readonly FlowPanel _actions;
    private bool _stacked = true;
    private double _lastWidth = -1;

    public PageHeaderControl(string eyebrow, string title, string subtitle, IEnumerable<Control> actions)
    {
        _titleBlock = Ui.T(title, 22, Palette.Ink, FontWeight.SemiBold, lineHeight: 1.25);
        _copy = new StackPanel { Orientation = Orientation.Vertical, Spacing = 3, HorizontalAlignment = HorizontalAlignment.Stretch };
        _copy.Children.Add(_titleBlock);
        if (!string.IsNullOrWhiteSpace(subtitle))
            _copy.Children.Add(Ui.T(subtitle, 12.5, Palette.Muted, lineHeight: 1.55, maxWidth: 680));

        _actions = new FlowPanel
        {
            HorizontalSpacing = 8,
            VerticalSpacing = 8,
            HorizontalAlignment = HorizontalAlignment.Right,
            VerticalAlignment = VerticalAlignment.Center,
        };
        foreach (var action in actions) _actions.Children.Add(action);
        _actions.IsVisible = _actions.Children.Count > 0;

        var wrapper = new Border
        {
            BorderBrush = Palette.Brush(Palette.Line),
            BorderThickness = new Thickness(0, 0, 0, 1),
            Padding = new Thickness(0, 0, 0, 14),
            Child = _layout,
        };
        Content = wrapper;
        SizeChanged += (_, e) => ApplyWidth(e.NewSize.Width);
        ApplyWidth(1200);
    }

    private void ApplyWidth(double width)
    {
        if (width <= 0 || Math.Abs(width - _lastWidth) < 0.5) return;
        _lastWidth = width;
        var stacked = width < 660;
        var titleSize = width < 480 ? 20 : 22;
        _titleBlock.FontSize = titleSize;
        _titleBlock.LineHeight = titleSize * 1.25;
        _titleBlock.HorizontalAlignment = HorizontalAlignment.Left;
        _titleBlock.MaxWidth = stacked || _actions.Children.Count == 0
            ? Math.Max(240, width - 2)
            : Math.Max(260, width - 260);
        if (stacked != _stacked)
        {
            _stacked = stacked;
            _layout.Children.Clear();
            _layout.ColumnDefinitions.Clear();
            _layout.RowDefinitions.Clear();
            if (stacked)
            {
                _layout.RowDefinitions.Add(new RowDefinition(GridLength.Auto));
                _layout.RowDefinitions.Add(new RowDefinition(GridLength.Auto));
                _actions.HorizontalAlignment = HorizontalAlignment.Left;
                _actions.VerticalAlignment = VerticalAlignment.Top;
                _actions.Margin = new Thickness(0, 10, 0, 0);
                Grid.SetRow(_copy, 0);
                Grid.SetColumn(_copy, 0);
                Grid.SetRow(_actions, 1);
                Grid.SetColumn(_actions, 0);
            }
            else
            {
                _layout.ColumnDefinitions.Add(new ColumnDefinition(1, GridUnitType.Star));
                _layout.ColumnDefinitions.Add(new ColumnDefinition(GridLength.Auto));
                _layout.RowDefinitions.Add(new RowDefinition(GridLength.Auto));
                _actions.HorizontalAlignment = HorizontalAlignment.Right;
                _actions.VerticalAlignment = VerticalAlignment.Center;
                _actions.Margin = new Thickness(0);
                Grid.SetRow(_copy, 0);
                Grid.SetColumn(_copy, 0);
                Grid.SetRow(_actions, 0);
                Grid.SetColumn(_actions, 1);
            }
            _layout.Children.Add(_copy);
            _layout.Children.Add(_actions);
        }
    }
}
