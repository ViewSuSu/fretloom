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
/// A quiet launchpad for the practice tools. Six cards, one job each — the
/// detailed content lives on the destination pages.
/// </summary>
public sealed class ToolboxPage : UserControl
{
    private sealed record Tool(
        string Id,
        string Icon,
        string IconBg,
        string IconFg,
        string Kicker,
        string Title,
        string Description,
        string Route,
        string ActionLabel);

    private static readonly Tool[] Tools =
    [
        new("rhythm", "metronome", Palette.AmberSoft, Palette.AmberDeep, "RHYTHM", "节奏工坊",
            "节拍器与拍号、细分、重音、Tap 测速。先把身体放进拍子里。", "/rhythm", "打开节拍器"),
        new("ear", "ear", Palette.ClaySoft, Palette.ClayInk, "EAR LAB", "耳力训练",
            "音程听辨、听音辨名、音阶度数。每轮 10 题，先听，再在指板上验证。", "/ear?mode=interval", "开始听辨"),
        new("caged", "map", Palette.Sage, Palette.Forest, "CAGED", "CAGED 记忆",
            "C → A → G → E → D 五张形状图，认清、记住，再顺着琴颈弹上去。", "/caged", "进入记忆"),
        new("licks", "music", Palette.AmberSoft, Palette.AmberDeep, "LICK LIBRARY", "乐句工坊",
            "12 句常用乐句，分布鲁斯、摇滚、乡村、爵士、民谣指弹、放克六种风格。", "/licks", "挑一句"),
        new("transpose", "compass", Palette.ClaySoft, Palette.ClayInk, "TRANSPOSE", "转调练习",
            "换个调，还是同一句话：算清移动几品，再把乐句整体移到新调。", "/transpose", "开始转调"),
        new("chords", "chords", Palette.PaperDeep, Palette.InkSoft, "CHORD ATLAS", "和弦词典",
            "21 个常用和弦、逐弦指法、扫弦与分解试听。", "/chords", "打开词典"),
    ];

    private readonly AppServices _services;
    private readonly StackPanel _root = new() { Spacing = 18 };

    public ToolboxPage(AppServices services)
    {
        _services = services;
        Content = _root;
        Build();
    }

    private void Build()
    {
        _root.Children.Clear();
        _root.Children.Add(Ui.PageTitle(
            "工具箱 · TOOLBOX",
            "随手可用的练习搭档。",
            "节奏、耳力、和弦、CAGED、乐句与转调——卡住的时候，换一个工具。"));

        var grid = new AdaptiveGrid { MinItemWidth = 300, MaxColumns = 3, ColumnSpacing = 16, RowSpacing = 16 };
        foreach (var tool in Tools) grid.Children.Add(BuildToolCard(tool));
        _root.Children.Add(grid);

        var state = _services.State;
        var today = DateHelpers.TotalSecondsOn(state.Sessions, DateHelpers.ToDateKey());
        var footer = new FlowPanel { HorizontalSpacing = 8, VerticalSpacing = 8 };
        footer.Children.Add(Ui.T($"今日已练 {DateHelpers.MinutesLabel(today)} / {state.Profile.DailyGoalMin} 分钟", 11, Palette.Muted, FontWeight.SemiBold, wrap: false));
        footer.Children.Add(Ui.Btn("进阶路径", "ghost", "map", () => _services.Navigate("/plan"), small: true));
        footer.Children.Add(Ui.Btn("学习档案", "ghost", "user", () => _services.Navigate("/profile"), small: true));
        _root.Children.Add(footer);
    }

    private Button BuildToolCard(Tool tool)
    {
        var iconBox = new Border
        {
            Width = 40, Height = 40, CornerRadius = new CornerRadius(12),
            Background = Palette.Brush(tool.IconBg),
            Child = new IconControl(tool.Icon, 20, tool.IconFg),
            VerticalAlignment = VerticalAlignment.Center,
        };
        var top = new Grid { ColumnDefinitions = new ColumnDefinitions("Auto,*,Auto"), ColumnSpacing = 10 };
        top.Children.Add(iconBox);
        var kicker = Ui.T(tool.Kicker, 9, Palette.MutedLight, FontWeight.Bold, wrap: false, letterSpacing: 1.3);
        kicker.VerticalAlignment = VerticalAlignment.Center;
        kicker.HorizontalAlignment = HorizontalAlignment.Right;
        Grid.SetColumn(kicker, 2);
        top.Children.Add(kicker);

        var title = Ui.Display(tool.Title, 24, Palette.Forest, lineHeight: 28);
        var desc = Ui.T(tool.Description, 12, Palette.Muted, lineHeight: 1.7);
        var action = Ui.HStack(6,
            Ui.T(tool.ActionLabel, 11.5, Palette.AmberDeep, FontWeight.Bold, wrap: false),
            new IconControl("arrow-right", 14, Palette.AmberDeep));
        action.Margin = new Thickness(0, 4, 0, 0);

        var content = Ui.VStack(11, top, title, desc, action);
        var button = new Button
        {
            Background = Palette.Brush(Palette.Surface),
            BorderBrush = Palette.Brush(Palette.Line),
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(22),
            Padding = new Thickness(22, 20, 22, 20),
            HorizontalAlignment = HorizontalAlignment.Stretch,
            HorizontalContentAlignment = HorizontalAlignment.Stretch,
            VerticalContentAlignment = VerticalAlignment.Top,
            Content = content,
            Cursor = new Cursor(StandardCursorType.Hand),
        };
        AutomationProperties.SetAutomationId(button, $"tool-card-{tool.Id}");
        AutomationProperties.SetName(button, $"{tool.Title}：{tool.Description}");
        button.Click += (_, _) => _services.Navigate(tool.Route);
        button.PointerEntered += (_, _) =>
        {
            button.BorderBrush = Palette.Brush(Palette.Amber);
            button.Background = Palette.Brush("#FFFAF2");
        };
        button.PointerExited += (_, _) =>
        {
            button.BorderBrush = Palette.Brush(Palette.Line);
            button.Background = Palette.Brush(Palette.Surface);
        };
        return button;
    }
}
