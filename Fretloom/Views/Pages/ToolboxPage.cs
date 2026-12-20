using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Controls.Documents;
using Avalonia.Controls.Shapes;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using Fretloom.Controls;
using Fretloom.Core;
using Fretloom.Core.Data;
using Fretloom.Services;

namespace Fretloom.Views.Pages;

/// <summary>
/// 工具箱：三张大工具卡（节奏 / 耳力 / 和弦）、今日小建议、三条练习组合与进阶路径入口。
/// 所有导航都走 <see cref="AppServices.Navigate"/>，不直接操作页面。
/// </summary>
public sealed class ToolboxPage : UserControl
{
    private readonly AppServices _services;

    private sealed record ToolStep(string Title, string Note, int Minutes, string Route);

    private sealed record ToolCard(
        string Id,
        string Index,
        string Kicker,
        string Title,
        string Description,
        string Route,
        string Icon,
        string[] Tags,
        bool Dark);

    private sealed record PracticeCombo(
        string Id,
        string Index,
        string Kicker,
        string Title,
        string Description,
        string Tip,
        int TotalMinutes,
        string Accent,
        ToolStep[] Steps);

    private sealed record TodayPick(
        string Kicker,
        string TitleLead,
        string TitleAccent,
        string Description,
        string Cta,
        string Route,
        (string Label, int Minutes)[] Steps);

    private static readonly TodayPick[] TodayPicks =
    [
        new("耳朵先行 · EAR FIRST", "先让耳朵认路，", "再让手指跟上。",
            "用三分钟的音程听辨，把注意力从“按对”拉回“听见”，再带着更清楚的耳朵去弹。",
            "从耳力热身开始", "/ear?mode=interval",
            [("音程听辨", 3), ("指板寻音", 2), ("跟练一首", 5)]),
        new("慢速稳拍 · STEADY PULSE", "把速度调慢，", "把拍子放大。",
            "节拍器不是用来追的。把 BPM 降到你完全弹得干净的速度，先让每一次落指都踩在点上。",
            "打开节奏工坊", "/rhythm",
            [("节拍器稳拍", 3), ("跟练一首", 5), ("耳力收尾", 2)]),
        new("一个和弦 · ONE CHORD", "把一个和弦，", "弹出两种表情。",
            "扫弦听整体，分解听细节。挑一个和弦，先用扫弦试听，再拆成单音，感受同一组音的两种说话方式。",
            "打开和弦词典", "/chords",
            [("和弦词典试听", 2), ("跟练一首", 6), ("耳力热身", 2)]),
        new("指板漫游 · MAP FIRST", "先在指板上，", "把音找出来。",
            "不急着弹曲子。用两轮寻音挑战把音名和位置连起来，再回到练习曲里验证这份手感。",
            "开始寻音挑战", "/atlas?mode=quiz",
            [("指板寻音", 2), ("节拍器稳拍", 3), ("跟练一首", 5)]),
    ];

    private static readonly ToolCard[] Tools =
    [
        new("rhythm", "01", "RHYTHM WORKSHOP", "节奏工坊",
            "会呼吸的节拍器：调 BPM、换拍号、Tap Tempo 找速度，慢速也能稳稳落拍。",
            "/rhythm", "metronome", ["BPM", "拍号", "Tap Tempo"], Dark: true),
        new("ear", "02", "EAR LAB", "耳力训练",
            "音程、音名与级数，让耳朵先认出声音，再让手指去验证。",
            "/ear", "ear", ["音程", "音名", "级数"], Dark: false),
        new("chords", "03", "CHORD ATLAS", "和弦词典",
            "21 个常用和弦与 CAGED 五种可移动形状，扫弦、分解都能听。",
            "/chords", "chords", ["21 个和弦", "CAGED 五型", "扫弦 · 分解"], Dark: false),
    ];

    private static readonly PracticeCombo[] Combos =
    [
        new("warmup", "01", "WARM UP", "10 分钟热身",
            "先把手指和耳朵叫醒，再带着拍子弹一段完整的乐句。",
            "节拍器先从 70 BPM 起步，弹稳了每次再加 5。",
            10, Palette.AmberDeep,
            [
                new ToolStep("指板寻音", "10 题 · 音名与位置", 2, "/atlas?mode=quiz"),
                new ToolStep("节拍器稳拍", "慢速起步，稳住每一拍", 3, "/rhythm"),
                new ToolStep("跟练一首", "从曲库挑一首顺手的", 5, "/library"),
            ]),
        new("ear-hand", "02", "EAR → HAND", "耳手联动",
            "先听出音程的距离，再在指板上把它按出来。耳朵先认路，手指才不迷路。",
            "听辨时先哼出两个音，再去指板上找；找不到就回到根音重新出发。",
            6, Palette.Clay,
            [
                new ToolStep("耳力训练 · 音程听辨", "10 题 · 先听再选", 3, "/ear?mode=interval"),
                new ToolStep("指板地图 · 自由探索", "把听到的音按出来", 3, "/atlas"),
            ]),
        new("expression", "03", "TOUCH & TONE", "指弹表达",
            "先听一个和弦的两种弹法，再把这份音色带到一首完整的曲子里。",
            "扫弦与分解各听两遍，留意低音和高音谁先出来。",
            10, Palette.Forest3,
            [
                new ToolStep("和弦词典 · 扫弦与分解", "挑一个和弦，两种弹法各听两遍", 2, "/chords"),
                new ToolStep("练习曲库 · 挑一首指弹", "带着刚听到的音色去弹", 8, "/library"),
            ]),
    ];

    public ToolboxPage(AppServices services)
    {
        _services = services;
        var root = new StackPanel { Orientation = Orientation.Vertical, Spacing = 22 };
        root.Children.Add(BuildHeader());
        root.Children.Add(BuildTodayBand());
        root.Children.Add(BuildTools());
        root.Children.Add(BuildCombos());
        root.Children.Add(BuildPathBand());
        Content = root;
    }

    private void Navigate(string route) => _services.Navigate(route);

    // ---------------------------------------------------------------------
    //  Header
    // ---------------------------------------------------------------------

    private static Control BuildHeader()
    {
        var title = new TextBlock
        {
            FontFamily = AppTheme.Display,
            FontSize = 44,
            FontWeight = FontWeight.Medium,
            LineHeight = 44 * 1.08,
            TextWrapping = TextWrapping.Wrap,
        };
        title.Inlines = new InlineCollection
        {
            new Run("随手可用的") { Foreground = Palette.Brush(Palette.Ink) },
            new Run("练习搭档。") { Foreground = Palette.Brush(Palette.AmberDeep), FontStyle = FontStyle.Italic },
        };
        AutomationProperties.SetName(title, "随手可用的练习搭档。");

        var copy = new StackPanel { Orientation = Orientation.Vertical, Spacing = 6 };
        copy.Children.Add(Ui.Eyebrow("工具箱 · TOOLBOX"));
        copy.Children.Add(title);
        copy.Children.Add(Ui.T(
            "卡住的时候，换个工具：节拍器稳住拍子，耳力训练校准耳朵，和弦词典把声音按在指板上。三件小工具，随开随用。",
            12.5, Palette.Muted, lineHeight: 1.75, maxWidth: 720));

        var ticket = new Border
        {
            Width = 218,
            Background = Gradient("#1D4434", "#143125"),
            BorderBrush = Draw.Alpha(Palette.Cream, 28),
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(20),
            Padding = new Thickness(14, 11, 14, 11),
            HorizontalAlignment = HorizontalAlignment.Right,
            VerticalAlignment = VerticalAlignment.Bottom,
        };
        var ticketRow = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 12 };
        ticketRow.Children.Add(Ui.T("03", 40, Palette.Amber, FontWeight.Medium, display: true, wrap: false, lineHeight: 1.0));
        var ticketCopy = new StackPanel { Orientation = Orientation.Vertical, Spacing = 2 };
        ticketCopy.Children.Add(Ui.T("FRETLOOM TOOLBOX", 8.5, Palette.OnDarkMuted, FontWeight.Bold, wrap: false, letterSpacing: 1.2));
        ticketCopy.Children.Add(Ui.T("件随身工具 · 随时开练", 10.5, Palette.Cream, FontWeight.SemiBold, wrap: false));
        ticketCopy.Children.Add(Ui.T("本地运行 · 进度自动保存", 9, Palette.OnDarkFaint, wrap: false));
        ticketRow.Children.Add(ticketCopy);
        ticket.Child = ticketRow;

        var row = new AdaptiveRowPanel { Breakpoint = 900, Gap = 20, SideMaxWidth = 240 };
        row.Children.Add(copy);
        row.Children.Add(ticket);
        return row;
    }

    // ---------------------------------------------------------------------
    //  Today's pick band
    // ---------------------------------------------------------------------

    private Control BuildTodayBand()
    {
        var pick = TodayPicks[(int)DateTime.Now.DayOfWeek % TodayPicks.Length];

        var copy = new StackPanel { Orientation = Orientation.Vertical, Spacing = 7 };
        copy.Children.Add(Ui.Eyebrow($"今日小建议 · {pick.Kicker}", Palette.OnDarkMuted));

        var title = new TextBlock
        {
            FontFamily = AppTheme.Display,
            FontSize = 34,
            FontWeight = FontWeight.Medium,
            LineHeight = 34 * 1.16,
            TextWrapping = TextWrapping.Wrap,
        };
        title.Inlines = new InlineCollection
        {
            new Run(pick.TitleLead) { Foreground = Palette.Brush(Palette.Cream) },
            new Run(pick.TitleAccent) { Foreground = Palette.Brush(Palette.Amber), FontStyle = FontStyle.Italic },
        };
        AutomationProperties.SetName(title, pick.TitleLead + pick.TitleAccent);
        copy.Children.Add(title);
        copy.Children.Add(Ui.T(pick.Description, 12.5, Palette.OnDarkMuted, lineHeight: 1.85, maxWidth: 560));

        var actions = new FlowPanel { HorizontalSpacing = 8, VerticalSpacing = 8, Margin = new Thickness(0, 8, 0, 0) };
        var start = Ui.Btn(pick.Cta, "amber", icon: "play", onClick: () => Navigate(pick.Route), large: true, automationId: "toolbox-today-start");
        var home = Ui.Btn("回到今日练习", "onDark", icon: "home", onClick: () => Navigate("/"), automationId: "toolbox-today-home");
        actions.Children.Add(start);
        actions.Children.Add(home);
        copy.Children.Add(actions);

        var row = new AdaptiveRowPanel { Breakpoint = 880, Gap = 26, SideMaxWidth = 330 };
        row.Children.Add(copy);
        row.Children.Add(BuildTodayRecipeCard(pick));

        var layer = new Grid();
        layer.Children.Add(new Ellipse
        {
            Width = 360,
            Height = 360,
            Fill = Draw.Alpha(Palette.Amber, 26),
            HorizontalAlignment = HorizontalAlignment.Right,
            VerticalAlignment = VerticalAlignment.Top,
            Margin = new Thickness(0, -200, -110, 0),
            IsHitTestVisible = false,
        });
        layer.Children.Add(new WatermarkControl { Text = "PLAY", FontSize = 132, OffsetRight = 8, OffsetBottom = -30, OpacityValue = 0.04 });
        layer.Children.Add(row);

        return new Border
        {
            Background = Gradient("#1D4434", "#0F291E"),
            BorderBrush = Draw.Alpha(Palette.Cream, 20),
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(26),
            Padding = new Thickness(24, 24, 24, 22),
            ClipToBounds = true,
            Child = layer,
        };
    }

    private Control BuildTodayRecipeCard(TodayPick pick)
    {
        var total = pick.Steps.Sum(step => step.Minutes);
        var head = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto"), ColumnSpacing = 8 };
        head.Children.Add(Ui.T("今日小流程", 12.5, Palette.Ink, FontWeight.Bold, wrap: false));
        var totalBadge = Ui.BadgeWithIcon($"约 {total} 分钟", "clock", "amber");
        totalBadge.HorizontalAlignment = HorizontalAlignment.Right;
        Grid.SetColumn(totalBadge, 1);
        head.Children.Add(totalBadge);

        var stack = new StackPanel { Orientation = Orientation.Vertical, Spacing = 8 };
        stack.Children.Add(head);
        for (var index = 0; index < pick.Steps.Length; index += 1)
        {
            var step = pick.Steps[index];
            var number = new Border
            {
                Width = 22,
                Height = 22,
                CornerRadius = new CornerRadius(11),
                Background = Palette.Brush(Palette.AmberSoft),
                Child = Ui.T($"{index + 1}", 10, Palette.AmberInk, FontWeight.Bold, wrap: false, alignment: TextAlignment.Center),
            };
            var label = Ui.T(step.Label, 12, Palette.Ink, FontWeight.SemiBold, wrap: false);
            var minutes = Ui.HStack(3,
                Ui.T($"{step.Minutes}", 15, Palette.Ink, FontWeight.Medium, display: true, wrap: false),
                Ui.T("分钟", 9, Palette.Muted, wrap: false));
            minutes.HorizontalAlignment = HorizontalAlignment.Right;
            var row = new Grid { ColumnDefinitions = new ColumnDefinitions("Auto,*,Auto"), ColumnSpacing = 8 };
            row.Children.Add(number);
            Grid.SetColumn(label, 1);
            row.Children.Add(label);
            Grid.SetColumn(minutes, 2);
            row.Children.Add(minutes);
            stack.Children.Add(row);
        }

        stack.Children.Add(Ui.Divider(2, 1));

        var todaySeconds = DateHelpers.TotalSecondsOn(_services.State.Sessions, DateHelpers.ToDateKey());
        var goalMin = Math.Max(1, _services.State.Profile.DailyGoalMin);
        var goalSeconds = goalMin * 60.0;
        var progress = Math.Clamp(todaySeconds / goalSeconds, 0, 1);

        var progressHead = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto") };
        progressHead.Children.Add(Ui.T("今日已练", 10.5, Palette.Muted, FontWeight.SemiBold, wrap: false));
        var progressValue = Ui.T($"{DateHelpers.MinutesLabel(todaySeconds)} / {goalMin} 分钟", 11, Palette.Ink, FontWeight.Bold, wrap: false);
        progressValue.HorizontalAlignment = HorizontalAlignment.Right;
        Grid.SetColumn(progressValue, 1);
        progressHead.Children.Add(progressValue);
        stack.Children.Add(progressHead);
        stack.Children.Add(new LineProgress(progress, Palette.Amber, Palette.PaperDeep, 6) { HorizontalAlignment = HorizontalAlignment.Stretch });

        var note = progress >= 1
            ? "今日目标已达成，去试试组合练习吧。"
            : todaySeconds > 0
                ? $"再练 {Math.Max(1, (int)Math.Ceiling((goalSeconds - todaySeconds) / 60))} 分钟就达标。"
                : "还没有开始？从左边的小建议开始第一遍。";
        stack.Children.Add(Ui.T(note, 10.5, Palette.Muted, lineHeight: 1.55));

        return new Border
        {
            Background = Palette.Brush(Palette.SurfaceStrong),
            CornerRadius = new CornerRadius(20),
            Padding = new Thickness(16, 14, 16, 13),
            BoxShadow = BoxShadows.Parse("0 16 36 0 #26101820"),
            HorizontalAlignment = HorizontalAlignment.Right,
            VerticalAlignment = VerticalAlignment.Center,
            Child = stack,
        };
    }

    // ---------------------------------------------------------------------
    //  Tool cards
    // ---------------------------------------------------------------------

    private Control BuildTools()
    {
        var head = new AdaptiveRowPanel { Breakpoint = 720, Gap = 12, SideMaxWidth = 260 };
        var copy = new StackPanel { Orientation = Orientation.Vertical, Spacing = 4 };
        copy.Children.Add(Ui.Eyebrow("PICK A TOOL"));
        copy.Children.Add(Ui.Display("三件趁手的工具", 24, lineHeight: 1.22));
        copy.Children.Add(Ui.T("不用注册，不用准备。打开就能练，练完自动记下。", 11.5, Palette.Muted, lineHeight: 1.6));
        head.Children.Add(copy);
        var note = Ui.T("无需登录 · 进度只存在本机", 10.5, Palette.Muted, FontWeight.SemiBold, wrap: false);
        note.HorizontalAlignment = HorizontalAlignment.Right;
        note.VerticalAlignment = VerticalAlignment.Bottom;
        head.Children.Add(note);

        var grid = new AdaptiveGrid { MinItemWidth = 290, MaxColumns = 3, ColumnSpacing = 16, RowSpacing = 16 };
        foreach (var tool in Tools) grid.Children.Add(BuildToolCard(tool));

        var stack = new StackPanel { Orientation = Orientation.Vertical, Spacing = 12 };
        stack.Children.Add(head);
        stack.Children.Add(grid);
        return stack;
    }

    private Button BuildToolCard(ToolCard tool)
    {
        var dark = tool.Dark;
        var primary = dark ? Palette.Cream : Palette.Ink;
        var muted = dark ? Palette.OnDarkMuted : Palette.Muted;
        var kicker = dark ? Palette.Amber : Palette.AmberDeep;
        var normalBackground = dark ? Gradient("#214A39", "#122E23") : Palette.Brush(Palette.Surface);
        var hoverBackground = dark ? Gradient("#26523F", "#173528") : Palette.Brush(Palette.SurfaceStrong);
        var normalBorder = dark ? Draw.Alpha(Palette.Cream, 24) : Palette.Brush(Palette.Line);
        var hoverBorder = dark ? Draw.Alpha(Palette.Amber, 150) : Palette.Brush(Palette.LineStrong);

        // Top row: index + icon tile.
        var top = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto") };
        top.Children.Add(Ui.T(tool.Index, 13, dark ? Palette.OnDarkMuted : Palette.MutedLight, FontWeight.SemiBold, display: true, wrap: false, letterSpacing: 0.8));
        var iconTile = new Border
        {
            Width = 44,
            Height = 44,
            CornerRadius = new CornerRadius(14),
            Background = dark ? Palette.Brush(Palette.CreamWash) : Palette.Brush(tool.Id == "chords" ? Palette.AmberSoft : Palette.ClaySoft),
            BorderBrush = dark ? Palette.Brush(Palette.CreamWashStrong) : null,
            BorderThickness = dark ? new Thickness(1) : new Thickness(0),
            Child = new IconControl(tool.Icon, 22, dark ? Palette.Cream : tool.Id == "chords" ? Palette.AmberInk : Palette.ClayInk, false, 1.8),
        };
        Grid.SetColumn(iconTile, 1);
        top.Children.Add(iconTile);

        // Art area.
        var art = BuildToolArt(tool);

        // Copy block.
        var body = new StackPanel { Orientation = Orientation.Vertical, Spacing = 4 };
        body.Children.Add(Ui.T(tool.Kicker, 9, kicker, FontWeight.Bold, wrap: false, letterSpacing: 1.3));
        body.Children.Add(Ui.Display(tool.Title, 30, primary, lineHeight: 1.16));
        body.Children.Add(Ui.T(tool.Description, 12.5, muted, lineHeight: 1.75));
        var tags = new FlowPanel { HorizontalSpacing = 6, VerticalSpacing = 6, Margin = new Thickness(0, 6, 0, 0) };
        foreach (var tag in tool.Tags)
        {
            tags.Children.Add(new Border
            {
                Background = dark ? Palette.Brush(Palette.CreamWash) : Palette.Brush(Palette.PaperDeep),
                BorderBrush = dark ? Palette.Brush(Palette.CreamWashStrong) : null,
                BorderThickness = dark ? new Thickness(1) : new Thickness(0),
                CornerRadius = new CornerRadius(99),
                Padding = new Thickness(9, 4),
                Child = Ui.T(tag, 10, dark ? Palette.Cream : Palette.InkSoft, FontWeight.Bold, wrap: false),
            });
        }
        body.Children.Add(tags);

        // Footer: open cue + arrow.
        var openText = Ui.T("打开工具", 12.5, primary, FontWeight.Bold, wrap: false);
        var arrow = new IconControl("arrow-right", 15, dark ? Palette.Amber : Palette.AmberDeep);
        var open = Ui.HStack(6, openText, arrow);
        open.HorizontalAlignment = HorizontalAlignment.Left;
        var foot = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto"), ColumnSpacing = 8 };
        foot.Children.Add(open);
        var meta = Ui.T("即开即用", 10.5, dark ? Palette.OnDarkFaint : Palette.MutedLight, FontWeight.SemiBold, wrap: false);
        meta.HorizontalAlignment = HorizontalAlignment.Right;
        Grid.SetColumn(meta, 1);
        foot.Children.Add(meta);

        // Rows: top / art / copy / flexible gap / footer.
        var content = new Grid
        {
            RowDefinitions = new RowDefinitions("Auto,Auto,Auto,*,Auto"),
            RowSpacing = 10,
        };
        Grid.SetRow(top, 0);
        content.Children.Add(top);
        Grid.SetRow(art, 1);
        content.Children.Add(art);
        Grid.SetRow(body, 2);
        content.Children.Add(body);
        Grid.SetRow(foot, 4);
        content.Children.Add(foot);

        var button = new Button
        {
            Content = content,
            Background = normalBackground,
            BorderBrush = normalBorder,
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(22),
            Padding = new Thickness(20, 18, 20, 16),
            HorizontalContentAlignment = HorizontalAlignment.Stretch,
            VerticalContentAlignment = VerticalAlignment.Stretch,
            HorizontalAlignment = HorizontalAlignment.Stretch,
            VerticalAlignment = VerticalAlignment.Stretch,
            MinHeight = 0,
            Cursor = new Cursor(StandardCursorType.Hand),
        };
        AutomationProperties.SetAutomationId(button, $"tool-card-{tool.Id}");
        AutomationProperties.SetName(button, $"打开{tool.Title}：{string.Join("、", tool.Tags)}");

        button.Click += (_, _) => Navigate(tool.Route);
        button.PointerEntered += (_, _) =>
        {
            button.Background = hoverBackground;
            button.BorderBrush = hoverBorder;
            openText.Foreground = Palette.Brush(dark ? Palette.Amber : Palette.AmberDeep);
            arrow.Color = dark ? Palette.Amber : Palette.AmberDeep;
            arrow.InvalidateVisual();
        };
        button.PointerExited += (_, _) =>
        {
            button.Background = normalBackground;
            button.BorderBrush = normalBorder;
            openText.Foreground = Palette.Brush(primary);
            arrow.Color = dark ? Palette.Amber : Palette.AmberDeep;
            arrow.InvalidateVisual();
        };
        return button;
    }

    private static Control BuildToolArt(ToolCard tool)
    {
        var art = new Grid { Height = 148, ClipToBounds = true };
        switch (tool.Id)
        {
            case "rhythm":
                art.Children.Add(new Ellipse
                {
                    Width = 184,
                    Height = 184,
                    Stroke = Draw.Alpha(Palette.Cream, 26),
                    StrokeThickness = 1.5,
                    HorizontalAlignment = HorizontalAlignment.Right,
                    VerticalAlignment = VerticalAlignment.Top,
                    Margin = new Thickness(0, -64, -46, 0),
                    IsHitTestVisible = false,
                });

                var tempo = new StackPanel { Orientation = Orientation.Vertical, Spacing = 0, VerticalAlignment = VerticalAlignment.Bottom, HorizontalAlignment = HorizontalAlignment.Left };
                var tempoRow = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 6 };
                tempoRow.Children.Add(Ui.T("72", 52, Palette.Cream, FontWeight.Medium, display: true, wrap: false, lineHeight: 1.0));
                var bpm = Ui.T("BPM", 10, Palette.Amber, FontWeight.Bold, wrap: false, letterSpacing: 1.4);
                bpm.VerticalAlignment = VerticalAlignment.Bottom;
                bpm.Margin = new Thickness(0, 0, 0, 10);
                tempoRow.Children.Add(bpm);
                tempo.Children.Add(tempoRow);
                tempo.Children.Add(Ui.T("慢速稳拍 · 4 / 4", 10, Palette.OnDarkFaint, FontWeight.SemiBold, wrap: false));
                art.Children.Add(tempo);

                var beats = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 6, VerticalAlignment = VerticalAlignment.Bottom, HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0, 0, 2, 14) };
                var bars = new (double Height, string Color)[] { (20, "#66F7F2E7"), (32, "#B3F7F2E7"), (24, "#66F7F2E7"), (42, Palette.Amber) };
                foreach (var (height, color) in bars)
                {
                    beats.Children.Add(new Border
                    {
                        Width = 7,
                        Height = height,
                        CornerRadius = new CornerRadius(4),
                        Background = Palette.Brush(color),
                        VerticalAlignment = VerticalAlignment.Bottom,
                    });
                }
                art.Children.Add(beats);
                break;

            case "ear":
                art.Children.Add(new Ellipse
                {
                    Width = 150,
                    Height = 150,
                    Stroke = Draw.Alpha(Palette.SageDeep, 95),
                    StrokeThickness = 1.5,
                    HorizontalAlignment = HorizontalAlignment.Center,
                    VerticalAlignment = VerticalAlignment.Center,
                    IsHitTestVisible = false,
                });
                art.Children.Add(new Ellipse
                {
                    Width = 108,
                    Height = 108,
                    Stroke = Draw.Alpha(Palette.Clay, 105),
                    StrokeThickness = 1.5,
                    HorizontalAlignment = HorizontalAlignment.Center,
                    VerticalAlignment = VerticalAlignment.Center,
                    IsHitTestVisible = false,
                });
                art.Children.Add(new Ellipse
                {
                    Width = 66,
                    Height = 66,
                    Stroke = Draw.Alpha(Palette.Amber, 170),
                    StrokeThickness = 1.5,
                    HorizontalAlignment = HorizontalAlignment.Center,
                    VerticalAlignment = VerticalAlignment.Center,
                    IsHitTestVisible = false,
                });
                art.Children.Add(new Border
                {
                    Width = 42,
                    Height = 42,
                    CornerRadius = new CornerRadius(21),
                    Background = Palette.Brush(Palette.Amber),
                    HorizontalAlignment = HorizontalAlignment.Center,
                    VerticalAlignment = VerticalAlignment.Center,
                    Child = new IconControl("ear", 20, Palette.Forest, false, 1.9),
                });
                var chipOne = FloatingChip("M3 · 大三度");
                chipOne.HorizontalAlignment = HorizontalAlignment.Right;
                chipOne.VerticalAlignment = VerticalAlignment.Top;
                chipOne.Margin = new Thickness(0, 6, 0, 0);
                art.Children.Add(chipOne);
                var chipTwo = FloatingChip("P5 · 纯五度");
                chipTwo.HorizontalAlignment = HorizontalAlignment.Left;
                chipTwo.VerticalAlignment = VerticalAlignment.Bottom;
                chipTwo.Margin = new Thickness(0, 0, 0, 8);
                art.Children.Add(chipTwo);
                break;

            default:
                var plate = new Border
                {
                    Width = 100,
                    Background = Palette.Brush(Palette.SurfaceStrong),
                    BorderBrush = Palette.Brush(Palette.Line),
                    BorderThickness = new Thickness(1),
                    CornerRadius = new CornerRadius(15),
                    Padding = new Thickness(6, 8, 6, 6),
                    BoxShadow = BoxShadows.Parse("0 10 24 0 #1A183B2D"),
                    HorizontalAlignment = HorizontalAlignment.Center,
                    VerticalAlignment = VerticalAlignment.Center,
                    RenderTransform = new RotateTransform(-5),
                    RenderTransformOrigin = new RelativePoint(0.5, 0.5, RelativeUnit.Relative),
                    Child = new ChordDiagramControl
                    {
                        Frets = [-1, 3, 2, 0, 1, 0],
                        Fingers = [0, 3, 2, 0, 1, 0],
                        RootPc = 0,
                        Tuning = TuningId.Standard,
                        ShowFingers = true,
                        DiagramWidth = 86,
                        HorizontalAlignment = HorizontalAlignment.Center,
                    },
                };
                art.Children.Add(plate);

                var chordBadge = new Border
                {
                    Width = 36,
                    Height = 36,
                    CornerRadius = new CornerRadius(18),
                    Background = Palette.Brush(Palette.Amber),
                    HorizontalAlignment = HorizontalAlignment.Right,
                    VerticalAlignment = VerticalAlignment.Top,
                    Margin = new Thickness(0, 12, 46, 0),
                    Child = Ui.T("C", 18, Palette.Forest, FontWeight.Medium, display: true, wrap: false, alignment: TextAlignment.Center),
                };
                art.Children.Add(chordBadge);

                var caged = new Border
                {
                    Background = Palette.Brush(Palette.SurfaceStrong),
                    BorderBrush = Palette.Brush(Palette.Line),
                    BorderThickness = new Thickness(1),
                    CornerRadius = new CornerRadius(99),
                    Padding = new Thickness(9, 4),
                    HorizontalAlignment = HorizontalAlignment.Left,
                    VerticalAlignment = VerticalAlignment.Bottom,
                    Margin = new Thickness(0, 0, 0, 10),
                    Child = Ui.T("CAGED · C 型", 9.5, Palette.InkSoft, FontWeight.Bold, wrap: false),
                };
                art.Children.Add(caged);
                break;
        }
        return art;
    }

    private static Border FloatingChip(string text)
    {
        return new Border
        {
            Background = Palette.Brush(Palette.SurfaceStrong),
            BorderBrush = Palette.Brush(Palette.Line),
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(99),
            Padding = new Thickness(9, 4),
            BoxShadow = BoxShadows.Parse("0 4 10 0 #0D183B2D"),
            Child = Ui.T(text, 9.5, Palette.InkSoft, FontWeight.Bold, wrap: false),
        };
    }

    // ---------------------------------------------------------------------
    //  Practice combos
    // ---------------------------------------------------------------------

    private Control BuildCombos()
    {
        var head = new AdaptiveRowPanel { Breakpoint = 720, Gap = 12, SideMaxWidth = 240 };
        var copy = new StackPanel { Orientation = Orientation.Vertical, Spacing = 4 };
        copy.Children.Add(Ui.Eyebrow("PRACTICE RECIPES"));
        copy.Children.Add(Ui.Display("练习组合建议", 24, lineHeight: 1.22));
        copy.Children.Add(Ui.T("不知道练什么的时候，照着这三条路线走一遍。每一步都能点开对应工具。", 11.5, Palette.Muted, lineHeight: 1.6));
        head.Children.Add(copy);
        var note = Ui.BadgeWithIcon("每套 6–10 分钟", "clock", "outline");
        note.HorizontalAlignment = HorizontalAlignment.Right;
        note.VerticalAlignment = VerticalAlignment.Bottom;
        head.Children.Add(note);

        var grid = new AdaptiveGrid { MinItemWidth = 300, MaxColumns = 3, ColumnSpacing = 16, RowSpacing = 16 };
        foreach (var combo in Combos) grid.Children.Add(BuildComboCard(combo));

        var stack = new StackPanel { Orientation = Orientation.Vertical, Spacing = 12 };
        stack.Children.Add(head);
        stack.Children.Add(grid);
        return stack;
    }

    private Control BuildComboCard(PracticeCombo combo)
    {
        var head = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto"), ColumnSpacing = 8 };
        var indexRow = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8, VerticalAlignment = VerticalAlignment.Center };
        indexRow.Children.Add(Ui.Display(combo.Index, 28, combo.Accent, lineHeight: 1.0));
        var kicker = Ui.T(combo.Kicker, 9, Palette.MutedLight, FontWeight.Bold, wrap: false, letterSpacing: 1.2);
        kicker.VerticalAlignment = VerticalAlignment.Center;
        indexRow.Children.Add(kicker);
        head.Children.Add(indexRow);
        var total = Ui.BadgeWithIcon($"约 {combo.TotalMinutes} 分钟", "clock", "outline");
        total.HorizontalAlignment = HorizontalAlignment.Right;
        Grid.SetColumn(total, 1);
        head.Children.Add(total);

        var intro = new StackPanel { Orientation = Orientation.Vertical, Spacing = 5 };
        intro.Children.Add(Ui.Display(combo.Title, 25, lineHeight: 1.2));
        intro.Children.Add(Ui.T(combo.Description, 12.5, Palette.Muted, lineHeight: 1.75));

        var steps = new StackPanel { Orientation = Orientation.Vertical, Spacing = 6 };
        for (var index = 0; index < combo.Steps.Length; index += 1)
            steps.Children.Add(BuildComboStep(combo, combo.Steps[index], index));

        var tip = new Grid { ColumnDefinitions = new ColumnDefinitions("Auto,*"), ColumnSpacing = 6 };
        var tipIcon = new IconControl("sparkles", 13, Palette.AmberDeep) { VerticalAlignment = VerticalAlignment.Top, Margin = new Thickness(0, 3, 0, 0) };
        tip.Children.Add(tipIcon);
        var tipText = Ui.T(combo.Tip, 10.5, Palette.Muted, lineHeight: 1.65);
        Grid.SetColumn(tipText, 1);
        tip.Children.Add(tipText);

        var content = new Grid
        {
            RowDefinitions = new RowDefinitions("Auto,Auto,Auto,*,Auto"),
            RowSpacing = 9,
        };
        Grid.SetRow(head, 0);
        content.Children.Add(head);
        Grid.SetRow(intro, 1);
        content.Children.Add(intro);
        Grid.SetRow(steps, 2);
        content.Children.Add(steps);
        var rule = Ui.Divider();
        Grid.SetRow(rule, 3);
        rule.VerticalAlignment = VerticalAlignment.Bottom;
        rule.Margin = new Thickness(0, 4, 0, 9);
        content.Children.Add(rule);
        Grid.SetRow(tip, 4);
        content.Children.Add(tip);

        var card = Ui.Card(content, padding: 20, radius: 22);
        card.HorizontalAlignment = HorizontalAlignment.Stretch;
        card.VerticalAlignment = VerticalAlignment.Stretch;
        AutomationProperties.SetAutomationId(card, $"toolbox-combo-{combo.Id}");
        return card;
    }

    private Button BuildComboStep(PracticeCombo combo, ToolStep step, int order)
    {
        var numberText = Ui.T($"{order + 1}", 10, Palette.InkSoft, FontWeight.Bold, wrap: false, alignment: TextAlignment.Center);
        var number = new Border
        {
            Width = 22,
            Height = 22,
            CornerRadius = new CornerRadius(11),
            Background = Palette.Brush(Palette.SurfaceStrong),
            BorderBrush = Palette.Brush(Palette.Line),
            BorderThickness = new Thickness(1),
            Child = numberText,
        };

        var copy = new StackPanel { Orientation = Orientation.Vertical, Spacing = 1 };
        copy.Children.Add(Ui.T(step.Title, 12.5, Palette.Ink, FontWeight.Bold, lineHeight: 1.4));
        copy.Children.Add(Ui.T(step.Note, 10.5, Palette.Muted, lineHeight: 1.5));

        var minutes = Ui.HStack(3,
            Ui.T($"{step.Minutes}", 15, Palette.Ink, FontWeight.Medium, display: true, wrap: false),
            Ui.T("分钟", 9, Palette.Muted, wrap: false));
        minutes.VerticalAlignment = VerticalAlignment.Center;

        var chevron = new IconControl("chevron-right", 14, Palette.MutedLight);

        var row = new Grid { ColumnDefinitions = new ColumnDefinitions("Auto,*,Auto,Auto"), ColumnSpacing = 8 };
        row.Children.Add(number);
        Grid.SetColumn(copy, 1);
        row.Children.Add(copy);
        Grid.SetColumn(minutes, 2);
        row.Children.Add(minutes);
        Grid.SetColumn(chevron, 3);
        row.Children.Add(chevron);

        var button = new Button
        {
            Content = row,
            Background = Palette.Brush(Palette.PaperSoft),
            BorderThickness = new Thickness(0),
            CornerRadius = new CornerRadius(13),
            Padding = new Thickness(9, 8, 8, 8),
            HorizontalContentAlignment = HorizontalAlignment.Stretch,
            VerticalContentAlignment = VerticalAlignment.Center,
            HorizontalAlignment = HorizontalAlignment.Stretch,
            MinHeight = 0,
            Cursor = new Cursor(StandardCursorType.Hand),
        };
        AutomationProperties.SetAutomationId(button, $"toolbox-combo-{combo.Id}-step-{order + 1}");
        AutomationProperties.SetName(button, $"{step.Title}，{step.Minutes} 分钟，{step.Note}");

        button.Click += (_, _) => Navigate(step.Route);
        button.PointerEntered += (_, _) =>
        {
            button.Background = Palette.Brush(Palette.SurfaceStrong);
            number.BorderBrush = Palette.Brush(Palette.Amber);
            chevron.Color = Palette.AmberDeep;
            chevron.InvalidateVisual();
        };
        button.PointerExited += (_, _) =>
        {
            button.Background = Palette.Brush(Palette.PaperSoft);
            number.BorderBrush = Palette.Brush(Palette.Line);
            chevron.Color = Palette.MutedLight;
            chevron.InvalidateVisual();
        };
        return button;
    }

    // ---------------------------------------------------------------------
    //  Bottom path band
    // ---------------------------------------------------------------------

    private Control BuildPathBand()
    {
        var copy = new StackPanel { Orientation = Orientation.Vertical, Spacing = 5 };
        copy.Children.Add(Ui.Eyebrow("KEEP GOING", Palette.OnDarkMuted));
        copy.Children.Add(Ui.Display("把零散的工具，连成一条路。", 27, Palette.Cream, lineHeight: 1.2));
        copy.Children.Add(Ui.T(
            "工具帮你解决眼前的小问题；进阶路径把每天的练习串成四个阶段，从定位一路走到自由表达。",
            12, Palette.OnDarkMuted, lineHeight: 1.8, maxWidth: 560));

        var buttons = new FlowPanel
        {
            HorizontalSpacing = 8,
            VerticalSpacing = 8,
            HorizontalAlignment = HorizontalAlignment.Right,
            VerticalAlignment = VerticalAlignment.Bottom,
        };
        buttons.Children.Add(Ui.Btn("查看进阶路径", "amber", icon: "map", onClick: () => Navigate("/plan"), automationId: "toolbox-link-plan"));
        buttons.Children.Add(Ui.Btn("回到今日练习", "onDark", icon: "home", onClick: () => Navigate("/"), automationId: "toolbox-link-home"));
        buttons.Children.Add(Ui.Btn("学习档案", "darkGhost", icon: "user", onClick: () => Navigate("/profile"), automationId: "toolbox-link-profile"));

        var row = new AdaptiveRowPanel { Breakpoint = 880, Gap = 20, SideMaxWidth = 420 };
        row.Children.Add(copy);
        row.Children.Add(buttons);

        var layer = new Grid();
        layer.Children.Add(new Ellipse
        {
            Width = 300,
            Height = 300,
            Fill = Draw.Alpha(Palette.Amber, 20),
            HorizontalAlignment = HorizontalAlignment.Right,
            VerticalAlignment = VerticalAlignment.Top,
            Margin = new Thickness(0, -180, -90, 0),
            IsHitTestVisible = false,
        });
        layer.Children.Add(row);

        return new Border
        {
            Background = Gradient("#1B4031", "#102B20"),
            BorderBrush = Draw.Alpha(Palette.Cream, 20),
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(24),
            Padding = new Thickness(24, 22, 24, 22),
            ClipToBounds = true,
            Child = layer,
        };
    }

    // ---------------------------------------------------------------------
    //  Helpers
    // ---------------------------------------------------------------------

    private static IBrush Gradient(string from, string to)
    {
        return new LinearGradientBrush
        {
            StartPoint = new RelativePoint(0, 0, RelativeUnit.Relative),
            EndPoint = new RelativePoint(1, 1, RelativeUnit.Relative),
            GradientStops = new GradientStops
            {
                new GradientStop(Color.Parse(from), 0),
                new GradientStop(Color.Parse(to), 1),
            },
        };
    }

    /// <summary>
    /// Two-child row: the main child takes the remaining width, the side child keeps its
    /// natural width (capped by <see cref="SideMaxWidth"/>) and is aligned to the right.
    /// Below <see cref="Breakpoint"/> the children stack vertically instead.
    /// </summary>
    private sealed class AdaptiveRowPanel : Panel
    {
        public double Breakpoint { get; set; } = 760;
        public double Gap { get; set; } = 16;
        public double SideMaxWidth { get; set; } = 320;

        protected override Size MeasureOverride(Size availableSize)
        {
            if (Children.Count == 0) return new Size(0, 0);
            var width = double.IsInfinity(availableSize.Width) ? 1100 : availableSize.Width;
            if (Children.Count == 1)
            {
                Children[0].Measure(availableSize);
                return Children[0].DesiredSize;
            }

            var main = Children[0];
            var side = Children[1];
            if (width >= Breakpoint)
            {
                side.Measure(new Size(Math.Min(width, SideMaxWidth), double.PositiveInfinity));
                var sideWidth = Math.Min(side.DesiredSize.Width, SideMaxWidth);
                main.Measure(new Size(Math.Max(0, width - sideWidth - Gap), double.PositiveInfinity));
                return new Size(width, Math.Max(main.DesiredSize.Height, side.DesiredSize.Height));
            }

            var height = 0.0;
            var maxWidth = 0.0;
            foreach (var child in Children)
            {
                child.Measure(new Size(width, double.PositiveInfinity));
                height += child.DesiredSize.Height;
                maxWidth = Math.Max(maxWidth, child.DesiredSize.Width);
            }
            return new Size(Math.Min(width, maxWidth), height + Gap * (Children.Count - 1));
        }

        protected override Size ArrangeOverride(Size finalSize)
        {
            if (Children.Count == 0) return finalSize;
            if (Children.Count == 1)
            {
                Children[0].Arrange(new Rect(finalSize));
                return finalSize;
            }

            var main = Children[0];
            var side = Children[1];
            if (finalSize.Width >= Breakpoint)
            {
                var sideWidth = Math.Min(side.DesiredSize.Width, SideMaxWidth);
                var mainWidth = Math.Max(0, finalSize.Width - sideWidth - Gap);
                main.Arrange(new Rect(0, 0, mainWidth, finalSize.Height));
                side.Arrange(new Rect(mainWidth + Gap, 0, sideWidth, finalSize.Height));
                return finalSize;
            }

            var y = 0.0;
            foreach (var child in Children)
            {
                child.Arrange(new Rect(0, y, finalSize.Width, child.DesiredSize.Height));
                y += child.DesiredSize.Height + Gap;
            }
            return finalSize;
        }
    }

    /// <summary>Decorative oversized word painted in the corner without affecting layout.</summary>
    private sealed class WatermarkControl : Control
    {
        public string Text { get; set; } = string.Empty;
        public double FontSize { get; set; } = 132;
        public double OffsetRight { get; set; }
        public double OffsetBottom { get; set; }
        public double OpacityValue { get; set; } = 0.04;

        public WatermarkControl()
        {
            IsHitTestVisible = false;
        }

        public override void Render(DrawingContext context)
        {
            if (string.IsNullOrEmpty(Text)) return;
            var text = Draw.Text(Text, FontSize, Palette.Brush(Palette.Cream), AppTheme.Display, FontWeight.SemiBold);
            using (context.PushOpacity(OpacityValue))
            {
                context.DrawText(text, new Point(Bounds.Width - text.Width - OffsetRight, Bounds.Height - text.Height - OffsetBottom));
            }
        }
    }
}
