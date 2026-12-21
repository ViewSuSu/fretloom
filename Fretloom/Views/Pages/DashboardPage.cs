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

public sealed class DashboardPage : UserControl
{
    private readonly AppServices _services;
    private readonly StackPanel _root = new() { Spacing = 18 };

    public DashboardPage(AppServices services)
    {
        _services = services;
        Content = _root;
        Build();
    }

    private void Build()
    {
        _root.Children.Clear();
        var state = _services.State;
        var now = DateTime.Now;
        var todayKey = DateHelpers.ToDateKey(now);
        var todaySeconds = DateHelpers.TotalSecondsOn(state.Sessions, todayKey);
        var goalSeconds = state.Profile.DailyGoalMin * 60.0;
        var goalProgress = Math.Clamp(todaySeconds / Math.Max(1, goalSeconds), 0, 1);
        var todaySessions = state.Sessions.Where(session => session.Date == todayKey).ToList();
        var streak = DateHelpers.CalculateStreak(state.Sessions, now);
        var week = DateHelpers.LastNDays(7, now);
        var secondsByDate = DateHelpers.SecondsByDate(state.Sessions);
        var weekSeconds = week.Sum(day => secondsByDate.GetValueOrDefault(day.Key));
        var weekBars = week.Select(day => new WeekBar(day.IsToday ? "今天" : day.Weekday.Replace("周", ""), secondsByDate.GetValueOrDefault(day.Key), day.IsToday)).ToList();

        var stageProgress = PlanLibrary.Stages.Select(stage =>
        {
            var done = stage.Items.Count(item => PlanLibrary.IsItemDone(item, state.PlanProgress));
            return (Stage: stage, Done: done, Total: stage.Items.Count, Complete: done == stage.Items.Count);
        }).ToList();
        var completedPlan = stageProgress.Sum(entry => entry.Done);
        var totalPlan = PlanLibrary.Items.Count;
        var allPlanDone = stageProgress.All(entry => entry.Complete);
        var currentStageInfo = stageProgress.FirstOrDefault(entry => !entry.Complete);
        if (currentStageInfo.Stage is null) currentStageInfo = stageProgress[^1];
        var nextItem = currentStageInfo.Stage.Items.FirstOrDefault(item => !PlanLibrary.IsItemDone(item, state.PlanProgress)) ?? currentStageInfo.Stage.Items[0];

        var exerciseItems = PlanLibrary.Items.Where(item => item.Kind == PlanItemKind.Exercise).ToList();
        string ExerciseIdOf(PlanItem item) => item.Milestone?.Replace("exercise:", "") ?? "";
        var dailyExerciseItem =
            exerciseItems.FirstOrDefault(item => !PlanLibrary.IsItemDone(item, state.PlanProgress) && !todaySessions.Any(session => session.Type == SessionType.Exercise && session.RefId == ExerciseIdOf(item)))
            ?? exerciseItems.FirstOrDefault(item => !todaySessions.Any(session => session.Type == SessionType.Exercise && session.RefId == ExerciseIdOf(item)))
            ?? exerciseItems.FirstOrDefault();
        var dailyExercise = ExerciseLibrary.Get(dailyExerciseItem is null ? null : ExerciseIdOf(dailyExerciseItem)) ?? ExerciseLibrary.All.First(exercise => exercise.Featured);
        var featuredExercise = ExerciseLibrary.Get(state.LastExerciseId) ?? dailyExercise;
        var featuredProgress = state.ExerciseProgress.GetValueOrDefault(featuredExercise.Id);

        var tasks = new List<(string Id, string Title, string Description, string Meta, string Route, string Icon, bool Done, string Cta)>
        {
            ("atlas", "寻音挑战 · 10 题", "在 0–15 品指板上定位目标音名或级数", "约 2 分钟", "/atlas?mode=quiz", "target", todaySessions.Any(session => session.Type == SessionType.Atlas), "开始"),
            ("exercise", $"跟练《{dailyExercise.Title}》", dailyExercise.Subtitle, $"{dailyExercise.Bpm} BPM · 约 {dailyExercise.DurationMin} 分钟", $"/practice/{dailyExercise.Id}", "music", todaySessions.Any(session => session.Type == SessionType.Exercise && session.RefId == dailyExercise.Id), "跟练"),
            ("ear", "音程听辨 · 10 题", "先听根音再听目标音，辨别音程距离", "约 3 分钟", "/ear?mode=interval", "headphones", todaySessions.Any(session => session.Type == SessionType.Ear), "听辨"),
        };
        var doneTasks = tasks.Count(task => task.Done);
        var primaryRoute = allPlanDone ? "/library" : nextItem.Route;
        var primaryLabel = allPlanDone ? "打开曲库" : nextItem.Kind switch
        {
            PlanItemKind.Exercise => "开始跟练",
            PlanItemKind.Quiz => "开始寻音",
            PlanItemKind.Ear => "开始听辨",
            _ => "继续下一步",
        };

        var subtitle = allPlanDone
            ? $"{DateHelpers.FriendlyDate(now)} · 全部进阶任务已完成"
            : $"{DateHelpers.FriendlyDate(now)} · 下一项：{nextItem.Title}";

        _root.Children.Add(Ui.PageTitle(
            string.Empty,
            "今日练习",
            subtitle,
            Ui.Btn("打开指板", "secondary", "guitar", () => _services.Navigate("/atlas")),
            Ui.Btn(primaryLabel, "amber", "arrow-right", () => _services.Navigate(primaryRoute))));

        _root.Children.Add(BuildMetricsStrip(state, todaySeconds, goalProgress, streak, weekSeconds, completedPlan, totalPlan));

        var left = new StackPanel { Spacing = 16 };
        left.Children.Add(BuildToday(tasks, doneTasks));
        if (state.LastExerciseId is not null) left.Children.Add(BuildContinue(featuredExercise, featuredProgress));

        var right = new StackPanel { Spacing = 16 };
        right.Children.Add(BuildWeek(weekBars, weekSeconds, state.Profile.DailyGoalMin));
        right.Children.Add(BuildRecent(state, todayKey));

        _root.Children.Add(new SplitLayout
        {
            SideWidth = 330,
            Gap = 18,
            Breakpoint = 940,
            Children = { left, right },
        });
    }

    private Control BuildMetricsStrip(AppState state, double todaySeconds, double goalProgress, int streak, double weekSeconds, int completedPlan, int totalPlan)
    {
        var grid = new AdaptiveGrid { MinItemWidth = 175, MaxColumns = 4, ColumnSpacing = 12, RowSpacing = 12 };

        var todayBar = new LineProgress(goalProgress, goalProgress >= 1 ? Palette.Success : Palette.Amber, Palette.PaperDeep, 4);
        var todayVal = Ui.HStack(4,
            Ui.Mono(DateHelpers.MinutesLabel(todaySeconds), 20, Palette.Ink, FontWeight.Bold),
            Ui.Mono($"/ {state.Profile.DailyGoalMin} min", 11.5, Palette.Muted, FontWeight.Medium));
        grid.Children.Add(MetricTile("今日时长", todayVal, todayBar));

        var streakVal = Ui.HStack(4,
            Ui.Mono(streak.ToString(), 20, Palette.Ink, FontWeight.Bold),
            Ui.T("天", 11.5, Palette.Muted, FontWeight.Medium, wrap: false));
        grid.Children.Add(MetricTile("连续打卡", streakVal, Ui.T(streak > 0 ? "保持中" : "今日未开始", 11, Palette.MutedLight, wrap: false)));

        var weekVal = Ui.HStack(4,
            Ui.Mono(DateHelpers.MinutesLabel(weekSeconds), 20, Palette.Ink, FontWeight.Bold),
            Ui.T("分钟", 11.5, Palette.Muted, FontWeight.Medium, wrap: false));
        grid.Children.Add(MetricTile("本周累计", weekVal, Ui.T($"目标 {state.Profile.DailyGoalMin} 分/天", 11, Palette.MutedLight, wrap: false)));

        var planVal = Ui.HStack(4,
            Ui.Mono(completedPlan.ToString(), 20, Palette.Ink, FontWeight.Bold),
            Ui.Mono($"/ {totalPlan}", 11.5, Palette.Muted, FontWeight.Medium));
        var planBar = new LineProgress(totalPlan == 0 ? 0 : (double)completedPlan / totalPlan, Palette.Forest, Palette.PaperDeep, 4);
        grid.Children.Add(MetricTile("进阶路径", planVal, planBar, () => _services.Navigate("/plan")));

        return grid;
    }

    private static Control MetricTile(string label, Control valueRow, Control footer, Action? onClick = null)
    {
        var grid = new Grid { RowDefinitions = new RowDefinitions("Auto,*,Auto"), RowSpacing = 6 };
        var lbl = Ui.T(label, 11, Palette.Muted, FontWeight.Medium, wrap: false);
        Grid.SetRow(lbl, 0);
        Grid.SetRow(valueRow, 1);
        valueRow.VerticalAlignment = VerticalAlignment.Center;
        Grid.SetRow(footer, 2);
        footer.VerticalAlignment = VerticalAlignment.Bottom;
        grid.Children.Add(lbl);
        grid.Children.Add(valueRow);
        grid.Children.Add(footer);

        if (onClick is null)
            return Ui.Card(grid, padding: 14, radius: 10);

        var button = new Button
        {
            Background = Palette.Brush(Palette.Surface),
            BorderBrush = Palette.Brush(Palette.Line),
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(10),
            Padding = new Thickness(14),
            HorizontalAlignment = HorizontalAlignment.Stretch,
            VerticalAlignment = VerticalAlignment.Stretch,
            HorizontalContentAlignment = HorizontalAlignment.Stretch,
            VerticalContentAlignment = VerticalAlignment.Stretch,
            Content = grid,
            Cursor = new Avalonia.Input.Cursor(Avalonia.Input.StandardCursorType.Hand),
        };
        button.Click += (_, _) => onClick();
        button.PointerEntered += (_, _) => button.BorderBrush = Palette.Brush(Palette.LineStrong);
        button.PointerExited += (_, _) => button.BorderBrush = Palette.Brush(Palette.Line);
        return button;
    }

    private Control BuildToday(List<(string Id, string Title, string Description, string Meta, string Route, string Icon, bool Done, string Cta)> tasks, int doneTasks)
    {
        var rows = new StackPanel { Spacing = 0 };
        for (var index = 0; index < tasks.Count; index += 1)
        {
            var task = tasks[index];
            if (index > 0) rows.Children.Add(Ui.Divider(0, 0));

            var indexBox = new Border
            {
                Width = 26,
                Height = 26,
                CornerRadius = new CornerRadius(6),
                Background = Palette.Brush(task.Done ? Palette.SuccessSoft : Palette.PaperSoft),
                BorderBrush = Palette.Brush(task.Done ? Palette.Success : Palette.Line),
                BorderThickness = new Thickness(1),
                Child = task.Done
                    ? new IconControl("check", 12, Palette.Success, false, 2.5)
                    : Ui.Mono($"0{index + 1}", 10.5, Palette.Muted, FontWeight.SemiBold),
                VerticalAlignment = VerticalAlignment.Center,
                HorizontalAlignment = HorizontalAlignment.Center,
            };

            var metaRow = new FlowPanel { HorizontalSpacing = 8, VerticalSpacing = 2 };
            metaRow.Children.Add(Ui.Mono(task.Meta, 10.5, Palette.MutedLight, FontWeight.Medium));
            if (task.Done) metaRow.Children.Add(Ui.T("已完成", 10.5, Palette.Success, FontWeight.SemiBold, wrap: false));

            var copy = Ui.VStack(2,
                Ui.T(task.Title, 13.5, task.Done ? Palette.Muted : Palette.Ink, FontWeight.SemiBold, wrap: true),
                Ui.T(task.Description, 11.5, Palette.Muted, lineHeight: 1.5, wrap: true),
                metaRow);

            var button = Ui.Btn(task.Done ? "再练" : task.Cta, task.Done ? "secondary" : "primary", null, () => _services.Navigate(task.Route), small: true, automationId: $"task-{task.Id}");
            button.VerticalAlignment = VerticalAlignment.Center;

            var row = new Grid
            {
                ColumnDefinitions = new ColumnDefinitions("28,*,Auto"),
                ColumnSpacing = 12,
                Margin = new Thickness(0, index == 0 ? 4 : 13, 0, index == tasks.Count - 1 ? 2 : 13),
            };
            Grid.SetColumn(indexBox, 0);
            Grid.SetColumn(copy, 1);
            Grid.SetColumn(button, 2);
            row.Children.Add(indexBox);
            row.Children.Add(copy);
            row.Children.Add(button);
            rows.Children.Add(row);
        }

        var head = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto"), ColumnSpacing = 12, Margin = new Thickness(0, 0, 0, 8) };
        head.Children.Add(Ui.VStack(2,
            Ui.T("今日清单", 15, Palette.Ink, FontWeight.SemiBold, wrap: false),
            Ui.T("指板定位、曲目跟练与听辨各一项", 11.5, Palette.Muted, wrap: true)));
        var badge = Ui.Badge($"{doneTasks} / {tasks.Count}", doneTasks == tasks.Count ? "sage" : "outline");
        badge.VerticalAlignment = VerticalAlignment.Center;
        Grid.SetColumn(badge, 1);
        head.Children.Add(badge);

        return Ui.Card(Ui.VStack(0, head, Ui.Divider(0, 6), rows), padding: 18, radius: 10);
    }

    private Control BuildContinue(Exercise exercise, ExerciseProgress? progress)
    {
        var meta = Ui.Mono(
            $"{ExerciseLibrary.LevelLabels[exercise.Level]} · {MusicTheory.ScaleLabel(exercise.RootPc, exercise.ScaleId)} · {exercise.Bpm} BPM · {exercise.Bars} 小节",
            11, Palette.Muted, FontWeight.Medium, wrap: true);

        var statusLine = progress?.Completions > 0
            ? $"已练 {progress.Completions} 次 · 最佳 {progress.BestBpm} BPM"
            : exercise.Subtitle;

        var copy = Ui.VStack(4,
            Ui.T("上次练习", 11, Palette.AmberDeep, FontWeight.SemiBold, wrap: false),
            Ui.T($"《{exercise.Title}》", 16, Palette.Ink, FontWeight.SemiBold, wrap: false),
            Ui.T(statusLine, 12, Palette.InkSoft, wrap: true),
            meta);

        var button = Ui.Btn(progress?.Completions > 0 ? "继续跟练" : "开始跟练", "amber", "play", () => _services.Navigate($"/practice/{exercise.Id}"));
        button.VerticalAlignment = VerticalAlignment.Center;

        var row = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto"), ColumnSpacing = 16 };
        Grid.SetColumn(copy, 0);
        Grid.SetColumn(button, 1);
        row.Children.Add(copy);
        row.Children.Add(button);

        return Ui.Card(row, padding: 18, radius: 10);
    }

    private static Control BuildWeek(List<WeekBar> bars, double weekSeconds, int goalMin)
    {
        var header = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto") };
        header.Children.Add(Ui.T("最近 7 天", 15, Palette.Ink, FontWeight.SemiBold, wrap: false));
        var total = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 4, VerticalAlignment = VerticalAlignment.Center };
        total.Children.Add(Ui.Mono(DateHelpers.MinutesLabel(weekSeconds), 15, Palette.Ink, FontWeight.Bold));
        total.Children.Add(Ui.T("分钟", 11, Palette.Muted, FontWeight.Medium, wrap: false));
        Grid.SetColumn(total, 1);
        header.Children.Add(total);

        var chart = new WeekChartControl { Bars = bars, GoalSeconds = goalMin * 60.0, ChartHeight = 128, Height = 152 };

        var foot = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto") };
        foot.Children.Add(Ui.T($"目标 {goalMin} 分钟/天", 11, Palette.Muted, wrap: false));
        var right = Ui.Mono($"{bars.Count(bar => bar.Seconds > 0)} / 7 天", 11, Palette.Muted, FontWeight.Medium);
        Grid.SetColumn(right, 1);
        foot.Children.Add(right);

        return Ui.Card(Ui.VStack(8, header, chart, Ui.Divider(2, 2), foot), padding: 16, radius: 10);
    }

    private Control BuildRecent(AppState state, string todayKey)
    {
        var header = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto") };
        header.Children.Add(Ui.T("最近记录", 15, Palette.Ink, FontWeight.SemiBold, wrap: false));
        var more = Ui.Btn("全部", "ghost", "arrow-right", () => _services.Navigate("/profile"), small: true);
        Grid.SetColumn(more, 1);
        header.Children.Add(more);

        var body = new StackPanel { Spacing = 0 };
        if (state.Sessions.Count == 0)
        {
            body.Children.Add(Ui.T("暂无练习记录。完成任意练习或测试后将在此显示。", 11.5, Palette.Muted, lineHeight: 1.55));
        }
        else
        {
            for (var index = 0; index < Math.Min(4, state.Sessions.Count); index += 1)
            {
                var session = state.Sessions[index];
                if (index > 0) body.Children.Add(Ui.Divider(0, 0));
                var when = session.Date == todayKey ? "今天" : session.Date.Length >= 10 ? session.Date[5..].Replace('-', '/') : session.Date;
                var meta = string.IsNullOrEmpty(session.Detail) ? when : $"{when} · {session.Detail}";
                var copy = Ui.VStack(1, Ui.T(session.Title, 12, Palette.Ink, FontWeight.SemiBold, wrap: false), Ui.T(meta, 10.5, Palette.Muted, wrap: false));
                var row = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto"), ColumnSpacing = 10, Margin = new Thickness(0, 9, 0, 9) };
                Grid.SetColumn(copy, 0);
                var minutes = Ui.Mono(DateHelpers.MinutesLabel(session.Seconds) + "m", 12, Palette.Muted, FontWeight.Medium);
                Grid.SetColumn(minutes, 1);
                row.Children.Add(copy);
                row.Children.Add(minutes);
                body.Children.Add(row);
            }
        }
        return Ui.Card(Ui.VStack(8, header, Ui.Divider(0, 2), body), padding: 16, radius: 10);
    }
}
