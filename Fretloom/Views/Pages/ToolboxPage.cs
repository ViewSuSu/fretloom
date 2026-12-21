using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using Fretloom.Controls;
using Fretloom.Core;
using Fretloom.Services;

namespace Fretloom.Views.Pages;

/// <summary>
/// 练习工具入口网格（移动端 / 快捷启动页）。
/// </summary>
public sealed class ToolboxPage : UserControl
{
    private sealed record Tool(string Id, string Icon, string Title, string Description, string Route, string ActionLabel);

    private static readonly Tool[] Tools =
    [
        new("rhythm", "metronome", "节拍器", "拍号、细分、重音与 Tap 测速。", "/rhythm", "打开节拍器"),
        new("ear", "headphones", "耳力训练", "音程听辨、听音辨名与音阶度数，每轮 10 题。", "/ear?mode=interval", "开始训练"),
        new("caged", "map", "CAGED 系统", "C → A → G → E → D 五种可移动指型与记忆自测。", "/caged", "查看五型"),
        new("licks", "music", "乐句库", "12 句六大风格常用乐句，含六线谱与示范。", "/licks", "浏览乐句"),
        new("transpose", "compass", "转调练习", "半音品数差计算与指板整体平移训练。", "/transpose", "开始练习"),
        new("chords", "chords", "和弦词典", "21 个常用和弦、逐弦指法与扫弦/分解试听。", "/chords", "打开词典"),
    ];

    private readonly AppServices _services;
    private readonly StackPanel _root = new() { Spacing = 16 };

    public ToolboxPage(AppServices services)
    {
        _services = services;
        Content = _root;
        Build();
    }

    private void Build()
    {
        _root.Children.Clear();
        var state = _services.State;
        var today = DateHelpers.TotalSecondsOn(state.Sessions, DateHelpers.ToDateKey());

        _root.Children.Add(Ui.PageTitle(
            string.Empty,
            "工具箱",
            "节拍器、耳力训练、CAGED、乐句库、转调与和弦词典。",
            Ui.Mono($"今日 {DateHelpers.MinutesLabel(today)} / {state.Profile.DailyGoalMin}m", 11, Palette.Muted, FontWeight.Medium)));

        var grid = new AdaptiveGrid { MinItemWidth = 280, MaxColumns = 3, ColumnSpacing = 12, RowSpacing = 12 };
        foreach (var tool in Tools) grid.Children.Add(BuildToolCard(tool));
        _root.Children.Add(grid);

        var footer = new FlowPanel { HorizontalSpacing = 8, VerticalSpacing = 8 };
        footer.Children.Add(Ui.Btn("进阶路径", "secondary", "list", () => _services.Navigate("/plan"), small: true));
        footer.Children.Add(Ui.Btn("学习档案", "secondary", "user", () => _services.Navigate("/profile"), small: true));
        _root.Children.Add(footer);
    }

    private Button BuildToolCard(Tool tool)
    {
        var head = Ui.HStack(9,
            new Border
            {
                Width = 32,
                Height = 32,
                CornerRadius = new CornerRadius(7),
                Background = Palette.Brush(Palette.PaperSoft),
                BorderBrush = Palette.Brush(Palette.Line),
                BorderThickness = new Thickness(1),
                Child = new IconControl(tool.Icon, 16, Palette.InkSoft),
            },
            Ui.T(tool.Title, 15, Palette.Ink, FontWeight.SemiBold, wrap: false));

        var desc = Ui.T(tool.Description, 12, Palette.Muted, lineHeight: 1.55);
        var action = Ui.HStack(4,
            Ui.T(tool.ActionLabel, 11.5, Palette.AmberDeep, FontWeight.SemiBold, wrap: false),
            new IconControl("arrow-right", 13, Palette.AmberDeep));

        var button = new Button
        {
            Background = Palette.Brush(Palette.Surface),
            BorderBrush = Palette.Brush(Palette.Line),
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(10),
            Padding = new Thickness(16),
            HorizontalAlignment = HorizontalAlignment.Stretch,
            HorizontalContentAlignment = HorizontalAlignment.Stretch,
            VerticalContentAlignment = VerticalAlignment.Top,
            Content = Ui.VStack(10, head, desc, action),
            Cursor = new Cursor(StandardCursorType.Hand),
        };
        AutomationProperties.SetAutomationId(button, $"tool-card-{tool.Id}");
        AutomationProperties.SetName(button, $"{tool.Title}：{tool.Description}");
        button.Click += (_, _) => _services.Navigate(tool.Route);
        button.PointerEntered += (_, _) => button.BorderBrush = Palette.Brush(Palette.Amber);
        button.PointerExited += (_, _) => button.BorderBrush = Palette.Brush(Palette.Line);
        return button;
    }
}
