using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Fretloom.Controls;
using Fretloom.Core;
using Fretloom.Core.Data;
using Fretloom.Core.State;
using Fretloom.Services;

namespace Fretloom.Views.Pages;

/// <summary>
/// 进阶路径：四个阶段、十二个任务。
/// 顶部是总进度卡（已完成数量 / 当前阶段 / 下一项），下面按阶段展示任务行；
/// 任务既可以手动勾选（AppStore.TogglePlanItem），也可以跳到对应练习页完成，
/// 完成练习、寻音挑战或耳力训练后由 AppStore 自动记录里程碑。
/// </summary>
public sealed class PlanPage : UserControl
{
    private sealed record Tone(
        string Soft,
        string Ink,
        string Bar,
        string Track,
        string BadgeBg,
        string BadgeFg);

    private static readonly Tone AmberTone = new(Palette.AmberSoft, Palette.AmberInk, Palette.Amber, "#33C56D2F", Palette.Amber, Palette.Forest);
    private static readonly Tone SageTone = new(Palette.Sage, "#38533E", Palette.SageDeep, "#336F8D76", Palette.SageDeep, Palette.Cream);
    private static readonly Tone ClayTone = new(Palette.ClaySoft, Palette.ClayInk, Palette.Clay, "#33C36A4F", Palette.Clay, Palette.Cream);
    private static readonly Tone ForestTone = new(Palette.ForestSoft, Palette.Forest, Palette.Forest, "#33183B2D", Palette.Forest, Palette.Cream);
    private static readonly Tone NeutralTone = new(Palette.PaperDeep, Palette.Ink, Palette.InkSoft, "#33182B22", Palette.InkSoft, Palette.Cream);

    private readonly AppServices _services;
    private readonly StackPanel _root = new() { Orientation = Orientation.Vertical, Spacing = 22 };

    public PlanPage(AppServices services)
    {
        _services = services;
        HorizontalContentAlignment = HorizontalAlignment.Stretch;
        VerticalContentAlignment = VerticalAlignment.Top;
        Content = _root;
        Rebuild();
    }

    private static Tone ToneFor(string? tone) => tone?.Trim().ToLowerInvariant() switch
    {
        "amber" => AmberTone,
        "sage" => SageTone,
        "clay" => ClayTone,
        "forest" => ForestTone,
        _ => NeutralTone,
    };

    /// <summary>Re-reads the latest store state and rebuilds the page content in place.</summary>
    private void Rebuild()
    {
        var state = _services.Store.State;
        _root.Children.Clear();
        _root.Children.Add(Ui.PageTitle(
            "进阶路径 · YOUR PATH",
            "从找到音，到弹出自己的句子。",
            "四个阶段、十二个小任务。每一步都告诉你下一步该练什么——不用一次做完，按自己的节奏走。"));
        _root.Children.Add(BuildOverview(state));
        _root.Children.Add(Ui.SectionHeader(
            "四个阶段 · FOUR STAGES",
            "一步一阶段，走成自己的路。",
            "每个阶段三个小任务，点左侧方框可手动勾选或取消。"));
        _root.Children.Add(BuildStageGrid(state));
        _root.Children.Add(BuildFooter());
    }

    // ---------------------------------------------------------------- overview

    private Control BuildOverview(AppState state)
    {
        var stages = PlanLibrary.Stages;
        var items = PlanLibrary.Items;
        var total = items.Count;
        var done = items.Count(item => PlanLibrary.IsItemDone(item, state.PlanProgress));
        var remaining = Math.Max(0, total - done);
        var ratio = total == 0 ? 0 : (double)done / total;
        var nextItem = items.FirstOrDefault(item => !PlanLibrary.IsItemDone(item, state.PlanProgress));
        var currentStage = stages.FirstOrDefault(stage => stage.Items.Any(item => !PlanLibrary.IsItemDone(item, state.PlanProgress)));

        var encouragement = done switch
        {
            0 => "第一步总是最难的。先去指板地图上找到 5 个 C，地图就会开始展开。",
            <= 3 => "地图正在展开——你已经找到了几个音，继续把位置和声音连起来。",
            <= 6 => "指板不再是盲区。接下来，把知道的音阶弹成不用想的语言。",
            <= 9 => "你已经开始用琴表达了。再往前一步，就是属于你自己的句子。",
            < 12 => "只差最后几步，就能把学过的音变成自己的话。慢慢来，不着急。",
            _ => "十二步全部走完。现在，去弹那些没有写下来的句子吧。",
        };

        var number = Ui.Display(done.ToString(), 54, Palette.Cream, lineHeight: 1.0);
        number.VerticalAlignment = VerticalAlignment.Bottom;
        var totalText = Ui.T($"/ {total} 项已完成", 14, Palette.Cream, FontWeight.SemiBold, wrap: false);
        totalText.VerticalAlignment = VerticalAlignment.Bottom;
        totalText.Margin = new Thickness(0, 0, 0, 8);
        var countRow = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8 };
        countRow.Children.Add(number);
        countRow.Children.Add(totalText);

        var badges = new FlowPanel { HorizontalSpacing = 6, VerticalSpacing = 6 };
        badges.Children.Add(Ui.BadgeWithIcon(
            currentStage is null ? "全程完成 · 四个阶段" : $"当前阶段 · {currentStage.Index} {currentStage.Title}",
            currentStage is null ? "trophy" : "compass",
            "onDark"));
        badges.Children.Add(Ui.BadgeWithIcon(
            remaining > 0 ? $"还剩 {remaining} 项" : "十二项全部完成",
            remaining > 0 ? "list" : "check",
            "onDark"));

        var nextLine = Ui.T(
            nextItem is null
                ? "下一步：去今日训练，把学到的音放进一段完整的音乐里。"
                : $"下一项：{nextItem.Title}",
            11, Palette.OnDarkMuted, lineHeight: 1.65);

        var continueButton = Ui.Btn(
            nextItem is null ? "回到今日训练" : "继续下一项",
            "amber",
            nextItem is null ? "home" : "arrow-right",
            () => _services.Navigate(nextItem?.Route ?? "/"),
            automationId: "plan-continue");
        AutomationProperties.SetName(continueButton, nextItem is null ? "回到今日训练" : $"继续下一项：{nextItem.Title}");
        continueButton.HorizontalAlignment = HorizontalAlignment.Left;

        var copy = Ui.VStack(12,
            Ui.Eyebrow("总进度 · OVERALL", Palette.Gold),
            countRow,
            Ui.T(encouragement, 12.5, Palette.Cream, lineHeight: 1.75),
            new LineProgress(ratio, Palette.Amber, "#2EF7F2E7", 8),
            badges,
            nextLine,
            continueButton);

        var ring = new ProgressRingControl
        {
            Value = ratio,
            RingSize = 92,
            StrokeWidth = 8,
            Color = Palette.Amber,
            TrackColor = "#2EF7F2E7",
            CenterMain = done.ToString(),
            CenterSub = $"OF {total}",
            MainSize = 30,
            MainColor = Palette.Cream,
            SubColor = Palette.OnDarkMuted,
            HorizontalAlignment = HorizontalAlignment.Right,
            VerticalAlignment = VerticalAlignment.Center,
        };

        var grid = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto"), ColumnSpacing = 18 };
        Grid.SetColumn(copy, 0);
        Grid.SetColumn(ring, 1);
        grid.Children.Add(copy);
        grid.Children.Add(ring);

        return new Border
        {
            Background = Palette.Brush(Palette.Forest),
            CornerRadius = new CornerRadius(26),
            Padding = new Thickness(24),
            Child = grid,
            BoxShadow = BoxShadows.Parse("0 14 30 0 #12183B2D"),
        };
    }

    // ---------------------------------------------------------------- stages

    private Control BuildStageGrid(AppState state)
    {
        var grid = new AdaptiveGrid
        {
            MinItemWidth = 420,
            MaxColumns = 2,
            ColumnSpacing = 18,
            RowSpacing = 18,
        };
        foreach (var stage in PlanLibrary.Stages) grid.Children.Add(BuildStageCard(stage, state));
        return grid;
    }

    private Control BuildStageCard(PlanStage stage, AppState state)
    {
        var tone = ToneFor(stage.Tone);
        var items = stage.Items;
        var total = items.Count;
        var done = items.Count(item => PlanLibrary.IsItemDone(item, state.PlanProgress));
        var complete = total > 0 && done == total;

        var numberText = Ui.Display(stage.Index, 20, tone.BadgeFg);
        numberText.HorizontalAlignment = HorizontalAlignment.Center;
        var numberBadge = new Border
        {
            Width = 52,
            Height = 52,
            CornerRadius = new CornerRadius(16),
            Background = Palette.Brush(tone.BadgeBg),
            Child = numberText,
            VerticalAlignment = VerticalAlignment.Top,
        };

        var countPillText = Ui.T($"{done} / {total}", 10.5, tone.Ink, FontWeight.Bold, wrap: false);
        var countPillContent = complete
            ? (Control)Ui.HStack(4, new IconControl("check", 11, tone.Ink, false, 2.4), countPillText)
            : countPillText;
        var countPill = new Border
        {
            Background = Palette.Brush(Palette.SurfaceStrong),
            CornerRadius = new CornerRadius(99),
            Padding = new Thickness(10, 5),
            VerticalAlignment = VerticalAlignment.Top,
            Margin = new Thickness(0, 4, 0, 0),
            Child = countPillContent,
        };

        var heading = new StackPanel { Orientation = Orientation.Vertical, Spacing = 2 };
        heading.Children.Add(Ui.T($"阶段 {stage.Index} · STAGE {stage.Index}", 9.5, tone.Ink, FontWeight.Bold, wrap: false, letterSpacing: 1.4));
        heading.Children.Add(Ui.Display(stage.Title, 28, tone.Ink));
        heading.Children.Add(Ui.T(stage.Subtitle, 14.5, tone.Ink, FontWeight.Medium, display: true, lineHeight: 1.35));

        var header = new Grid { ColumnDefinitions = new ColumnDefinitions("Auto,*,Auto"), ColumnSpacing = 12 };
        Grid.SetColumn(numberBadge, 0);
        Grid.SetColumn(heading, 1);
        Grid.SetColumn(countPill, 2);
        header.Children.Add(numberBadge);
        header.Children.Add(heading);
        header.Children.Add(countPill);

        var barRow = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto"), ColumnSpacing = 10 };
        var bar = new LineProgress(total == 0 ? 0 : (double)done / total, tone.Bar, tone.Track, 5) { VerticalAlignment = VerticalAlignment.Center };
        var barCaption = Ui.T(complete ? "阶段完成" : "阶段进度", 9.5, tone.Ink, FontWeight.Bold, wrap: false);
        Grid.SetColumn(bar, 0);
        Grid.SetColumn(barCaption, 1);
        barRow.Children.Add(bar);
        barRow.Children.Add(barCaption);

        var band = new Border
        {
            Background = Palette.Brush(tone.Soft),
            CornerRadius = new CornerRadius(21, 21, 0, 0),
            Padding = new Thickness(18, 18, 18, 16),
            Child = Ui.VStack(10,
                header,
                Ui.T(stage.Description, 11.5, Palette.InkSoft, lineHeight: 1.7),
                barRow),
        };

        var taskList = new StackPanel { Orientation = Orientation.Vertical, Spacing = 0 };
        for (var index = 0; index < items.Count; index++)
        {
            if (index > 0) taskList.Children.Add(BuildRowDivider());
            taskList.Children.Add(BuildTaskRow(items[index], state, tone));
        }
        var taskArea = new Border { Padding = new Thickness(8, 8, 8, 8), Child = taskList };

        return new Border
        {
            Background = Palette.Brush(Palette.Surface),
            BorderBrush = Palette.Brush(Palette.Line),
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(22),
            ClipToBounds = true,
            Child = Ui.VStack(0, band, taskArea),
        };
    }

    private static Control BuildRowDivider() => new Border
    {
        Height = 1,
        Background = Palette.Brush(Palette.Line),
        Opacity = 0.65,
        Margin = new Thickness(8, 2, 8, 2),
        HorizontalAlignment = HorizontalAlignment.Stretch,
    };

    private Control BuildTaskRow(PlanItem item, AppState state, Tone tone)
    {
        var done = PlanLibrary.IsItemDone(item, state.PlanProgress);

        // Checkbox-style toggle: separate from the "go practice" button so one click never does two things.
        var toggle = Ui.IconBtn(
            done ? "check" : "square",
            () => ToggleItem(item),
            done ? $"取消完成：{item.Title}" : $"标记完成：{item.Title}",
            done ? "primary" : "secondary",
            30,
            automationId: $"plan-toggle-{item.Id}");
        toggle.VerticalAlignment = VerticalAlignment.Top;
        toggle.Margin = new Thickness(0, 1, 0, 0);

        var goLabel = item.Kind switch
        {
            PlanItemKind.Explore => "去探索",
            PlanItemKind.Quiz => "去挑战",
            _ => "去练习",
        };
        var go = Ui.Btn(
            goLabel,
            "ghost",
            "arrow-right",
            () => _services.Navigate(item.Route),
            small: true,
            automationId: $"plan-go-{item.Id}");
        AutomationProperties.SetName(go, $"{goLabel}：{item.Title}");
        go.VerticalAlignment = VerticalAlignment.Center;
        go.Margin = new Thickness(0, 0, -4, 0);

        var title = Ui.T(item.Title, 12.5, done ? Palette.Muted : Palette.Ink, FontWeight.SemiBold, lineHeight: 1.5);

        var metaRow = Ui.HStack(5,
            new IconControl(KindIcon(item.Kind), 11, tone.Ink, false, 2),
            Ui.T(item.Meta, 10.5, Palette.Muted, wrap: false));

        var facts = new FlowPanel { HorizontalSpacing = 6, VerticalSpacing = 6 };
        facts.Children.Add(metaRow);
        facts.Children.Add(done ? Ui.BadgeWithIcon("已完成", "check", "sage") : Ui.Badge("待完成", "outline"));
        facts.Children.Add(item.Milestone is not null
            ? Ui.BadgeWithIcon("自动记录", "sparkles", "amber")
            : Ui.Badge("手动标记", "default"));

        var copy = Ui.VStack(4,
            title,
            Ui.T(item.Description, 11, Palette.Muted, lineHeight: 1.65),
            facts);
        copy.VerticalAlignment = VerticalAlignment.Center;

        var grid = new Grid { ColumnDefinitions = new ColumnDefinitions("Auto,*,Auto"), ColumnSpacing = 10 };
        Grid.SetColumn(toggle, 0);
        Grid.SetColumn(copy, 1);
        Grid.SetColumn(go, 2);
        grid.Children.Add(toggle);
        grid.Children.Add(copy);
        grid.Children.Add(go);

        var row = new Border
        {
            Background = Palette.Brush(Palette.Transparent),
            CornerRadius = new CornerRadius(14),
            Padding = new Thickness(8, 11, 8, 11),
            Child = grid,
        };
        row.PointerEntered += (_, _) => row.Background = Palette.Brush(Palette.PaperSoft);
        row.PointerExited += (_, _) => row.Background = Palette.Brush(Palette.Transparent);
        return row;
    }

    private void ToggleItem(PlanItem item)
    {
        var wasDone = PlanLibrary.IsItemDone(item, _services.Store.State.PlanProgress);
        _services.Store.TogglePlanItem(item.Id);
        _services.Toast(wasDone ? "已取消完成" : "已标记完成", wasDone ? "info" : "success");
        Rebuild();
    }

    private static string KindIcon(PlanItemKind kind) => kind switch
    {
        PlanItemKind.Explore => "compass",
        PlanItemKind.Quiz => "target",
        PlanItemKind.Exercise => "music",
        PlanItemKind.Ear => "ear",
        PlanItemKind.Practice => "sparkles",
        _ => "music",
    };

    // ---------------------------------------------------------------- footer

    private Control BuildFooter()
    {
        var buttons = new FlowPanel { HorizontalSpacing = 8, VerticalSpacing = 8 };
        buttons.Children.Add(Ui.Btn("今日训练", "primary", "home", () => _services.Navigate("/"), automationId: "plan-go-today"));
        buttons.Children.Add(Ui.Btn("去曲库看看", "secondary", "library", () => _services.Navigate("/library"), automationId: "plan-go-library"));

        var note = Ui.T(
            "完成练习、寻音挑战或耳力训练后，对应任务会自动打勾；其余任务可以点左侧方框手动标记，再点一次即可取消。不用按顺序来，挑今天想练的那一项就好。",
            11.5, Palette.Muted, lineHeight: 1.75, maxWidth: 660);
        note.HorizontalAlignment = HorizontalAlignment.Left; // keep the capped paragraph flush with the title

        var body = Ui.VStack(12,
            Ui.Eyebrow("小提示 · GOOD TO KNOW", Palette.AmberDeep),
            Ui.Display("自动记录，也可以手动补记。", 22),
            note,
            buttons);

        return Ui.Card(body, padding: 22, radius: 22, background: Palette.PaperSoft, border: Palette.Line);
    }
}
