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
/// 进阶路径：四个阶段、十二项核心任务。完成对应练习后自动打勾，也支持手动勾选。
/// </summary>
public sealed class PlanPage : UserControl
{
    private readonly AppServices _services;
    private readonly StackPanel _root = new() { Orientation = Orientation.Vertical, Spacing = 16 };

    public PlanPage(AppServices services)
    {
        _services = services;
        HorizontalContentAlignment = HorizontalAlignment.Stretch;
        VerticalContentAlignment = VerticalAlignment.Top;
        Content = _root;
        Rebuild();
    }

    private static string AccentFor(string? tone) => tone?.Trim().ToLowerInvariant() switch
    {
        "amber" => Palette.Amber,
        "sage" => Palette.SageDeep,
        "clay" => Palette.Clay,
        "forest" => Palette.Forest,
        _ => Palette.InkSoft,
    };

    private void Rebuild()
    {
        var state = _services.Store.State;
        _root.Children.Clear();
        _root.Children.Add(Ui.PageTitle(
            string.Empty,
            "进阶路径",
            "四个阶段共 12 项练习任务，完成对应练习自动记录，点击左侧选框可手动标记。"));
        _root.Children.Add(BuildOverview(state));
        _root.Children.Add(BuildStageGrid(state));
    }

    private Control BuildOverview(AppState state)
    {
        var stages = PlanLibrary.Stages;
        var items = PlanLibrary.Items;
        var total = items.Count;
        var done = items.Count(item => PlanLibrary.IsItemDone(item, state.PlanProgress));
        var ratio = total == 0 ? 0 : (double)done / total;
        var nextItem = items.FirstOrDefault(item => !PlanLibrary.IsItemDone(item, state.PlanProgress));
        var currentStage = stages.FirstOrDefault(stage => stage.Items.Any(item => !PlanLibrary.IsItemDone(item, state.PlanProgress)));

        var countRow = Ui.HStack(8,
            Ui.Mono($"{done} / {total}", 20, Palette.Ink, FontWeight.Bold),
            Ui.T(currentStage is null ? "全部阶段已完成" : $"当前阶段：{currentStage.Index} {currentStage.Title}", 12, Palette.Muted, FontWeight.Medium, wrap: false));

        var nextText = nextItem is null
            ? "已完成全部 12 项核心任务，可前往曲库继续练习。"
            : $"下一项：{nextItem.Title}";

        var left = Ui.VStack(8,
            countRow,
            new LineProgress(ratio, done == total ? Palette.Success : Palette.Amber, Palette.PaperDeep, 5),
            Ui.T(nextText, 12, Palette.InkSoft));

        var continueButton = Ui.Btn(
            nextItem is null ? "回到今日练习" : "继续下一项",
            "amber",
            nextItem is null ? "home" : "arrow-right",
            () => _services.Navigate(nextItem?.Route ?? "/"),
            automationId: "plan-continue");
        AutomationProperties.SetName(continueButton, nextItem is null ? "回到今日练习" : $"继续下一项：{nextItem.Title}");
        continueButton.VerticalAlignment = VerticalAlignment.Center;

        var grid = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto"), ColumnSpacing = 18 };
        Grid.SetColumn(left, 0);
        Grid.SetColumn(continueButton, 1);
        grid.Children.Add(left);
        grid.Children.Add(continueButton);

        return Ui.Card(grid, padding: 18, radius: 10);
    }

    private Control BuildStageGrid(AppState state)
    {
        var grid = new AdaptiveGrid
        {
            MinItemWidth = 330,
            MaxColumns = 2,
            ColumnSpacing = 14,
            RowSpacing = 14,
        };
        foreach (var stage in PlanLibrary.Stages) grid.Children.Add(BuildStageCard(stage, state));
        return grid;
    }

    private Control BuildStageCard(PlanStage stage, AppState state)
    {
        var accent = AccentFor(stage.Tone);
        var items = stage.Items;
        var total = items.Count;
        var done = items.Count(item => PlanLibrary.IsItemDone(item, state.PlanProgress));
        var complete = total > 0 && done == total;

        var accentBar = new Border
        {
            Height = 3,
            Background = Palette.Brush(complete ? Palette.Success : accent),
            HorizontalAlignment = HorizontalAlignment.Stretch,
        };

        var titleRow = Ui.HStack(8,
            Ui.Mono(stage.Index, 13, accent, FontWeight.Bold),
            Ui.T(stage.Title, 16, Palette.Ink, FontWeight.SemiBold, wrap: false),
            Ui.T($"· {stage.Subtitle}", 12, Palette.Muted, FontWeight.Medium, wrap: false));

        var countBadge = Ui.Badge($"{done} / {total}", complete ? "sage" : "outline");
        countBadge.VerticalAlignment = VerticalAlignment.Center;

        var header = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto"), ColumnSpacing = 10 };
        Grid.SetColumn(titleRow, 0);
        Grid.SetColumn(countBadge, 1);
        header.Children.Add(titleRow);
        header.Children.Add(countBadge);

        var headArea = new Border
        {
            Background = Palette.Brush(Palette.PaperSoft),
            BorderBrush = Palette.Brush(Palette.Line),
            BorderThickness = new Thickness(0, 0, 0, 1),
            Padding = new Thickness(16, 13),
            Child = Ui.VStack(7,
                header,
                Ui.T(stage.Description, 11.5, Palette.Muted, lineHeight: 1.55),
                new LineProgress(total == 0 ? 0 : (double)done / total, complete ? Palette.Success : accent, Palette.PaperDeep, 4)),
        };

        var taskList = new StackPanel { Orientation = Orientation.Vertical, Spacing = 0 };
        for (var index = 0; index < items.Count; index++)
        {
            if (index > 0) taskList.Children.Add(Ui.Divider(0, 0));
            taskList.Children.Add(BuildTaskRow(items[index], state));
        }

        return new Border
        {
            Background = Palette.Brush(Palette.Surface),
            BorderBrush = Palette.Brush(Palette.Line),
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(10),
            ClipToBounds = true,
            Child = Ui.VStack(0, accentBar, headArea, new Border { Padding = new Thickness(8, 4), Child = taskList }),
        };
    }

    private Control BuildTaskRow(PlanItem item, AppState state)
    {
        var done = PlanLibrary.IsItemDone(item, state.PlanProgress);

        var toggle = Ui.IconBtn(
            done ? "check" : "square",
            () => ToggleItem(item),
            done ? $"取消完成：{item.Title}" : $"标记完成：{item.Title}",
            done ? "primary" : "secondary",
            28,
            automationId: $"plan-toggle-{item.Id}");
        toggle.VerticalAlignment = VerticalAlignment.Top;
        toggle.Margin = new Thickness(0, 2, 0, 0);

        var goLabel = item.Kind switch
        {
            PlanItemKind.Explore => "去探索",
            PlanItemKind.Quiz => "去挑战",
            _ => "去练习",
        };
        var go = Ui.Btn(goLabel, "ghost", "arrow-right", () => _services.Navigate(item.Route), small: true, automationId: $"plan-go-{item.Id}");
        AutomationProperties.SetName(go, $"{goLabel}：{item.Title}");
        go.VerticalAlignment = VerticalAlignment.Center;

        var title = Ui.T(item.Title, 13, done ? Palette.Muted : Palette.Ink, FontWeight.SemiBold, lineHeight: 1.45);
        var modeText = item.Milestone is not null ? "自动记录" : "手动标记";
        var meta = Ui.Mono($"{item.Meta} · {modeText}", 10.5, Palette.MutedLight, FontWeight.Medium);

        var copy = Ui.VStack(3,
            title,
            Ui.T(item.Description, 11.5, Palette.Muted, lineHeight: 1.55),
            meta);
        copy.VerticalAlignment = VerticalAlignment.Center;

        var grid = new Grid { ColumnDefinitions = new ColumnDefinitions("Auto,*,Auto"), ColumnSpacing = 11 };
        Grid.SetColumn(toggle, 0);
        Grid.SetColumn(copy, 1);
        Grid.SetColumn(go, 2);
        grid.Children.Add(toggle);
        grid.Children.Add(copy);
        grid.Children.Add(go);

        var row = new Border
        {
            Background = Palette.Brush(Palette.Transparent),
            CornerRadius = new CornerRadius(7),
            Padding = new Thickness(8, 10),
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
}
