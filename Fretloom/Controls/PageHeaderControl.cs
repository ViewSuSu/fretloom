using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;

namespace Fretloom.Controls;

/// <summary>
/// Editorial page header with responsive type scale and actions that wrap below the
/// title on narrow windows. Shared by every page via <see cref="Ui.PageTitle"/>.
/// </summary>
public sealed class PageHeaderControl : UserControl
{
    private readonly string _title;
    private readonly Grid _layout = new();
    private readonly TextBlock _titleBlock;
    private readonly StackPanel _copy;
    private readonly FlowPanel _actions;
    private bool _stacked = true;
    private double _lastWidth = -1;

    public PageHeaderControl(string eyebrow, string title, string subtitle, IEnumerable<Control> actions)
    {
        _title = title;
        _titleBlock = Ui.Display(title, 44, Palette.Ink, lineHeight: 1.08);
        _copy = Ui.VStack(6,
            Ui.Eyebrow(eyebrow),
            _titleBlock,
            Ui.T(subtitle, 12.5, Palette.Muted, lineHeight: 1.75, maxWidth: 720));
        _copy.HorizontalAlignment = HorizontalAlignment.Stretch;
        _actions = new FlowPanel
        {
            HorizontalSpacing = 8,
            VerticalSpacing = 8,
            HorizontalAlignment = HorizontalAlignment.Right,
            VerticalAlignment = VerticalAlignment.Bottom,
        };
        foreach (var action in actions) _actions.Children.Add(action);
        _actions.IsVisible = _actions.Children.Count > 0;
        Content = _layout;
        SizeChanged += (_, e) => ApplyWidth(e.NewSize.Width);
        ApplyWidth(1200);
    }

    private void ApplyWidth(double width)
    {
        if (width <= 0 || Math.Abs(width - _lastWidth) < 0.5) return;
        _lastWidth = width;
        var stacked = width < 860;
        var titleSize = width < 430 ? 33 : width < 600 ? 35 : width < 900 ? 38 : 44;
        _titleBlock.FontSize = titleSize;
        _titleBlock.LineHeight = AppTheme.FitLineHeight(titleSize * 1.1, titleSize);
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
                _actions.Margin = new Thickness(0, 9, 0, 0);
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
                _actions.VerticalAlignment = VerticalAlignment.Bottom;
                _actions.Margin = new Thickness(0);
                Grid.SetRow(_copy, 0);
                Grid.SetColumn(_copy, 0);
                Grid.SetRow(_actions, 0);
                Grid.SetColumn(_actions, 1);
            }
            _layout.Children.Add(_copy);
            _layout.Children.Add(_actions);
        }
        if (_title.Contains('\n'))
        {
            // Manual line breaks still need enough room; keep the computed size.
        }
    }
}
