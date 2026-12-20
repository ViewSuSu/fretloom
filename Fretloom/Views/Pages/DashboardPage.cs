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
    private readonly StackPanel _root = new() { Spacing = 17 };
    private Border? _heroGoalCard;

    public DashboardPage(AppServices services)
    {
        _services = services;
        Content = _root;
        Build();
    }

    protected override void OnSizeChanged(SizeChangedEventArgs e)
    {
        base.OnSizeChanged(e);
        if (_heroGoalCard is not null) _heroGoalCard.IsVisible = e.NewSize.Width >= 600;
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
        var bestStreak = DateHelpers.CalculateBestStreak(state.Sessions);
        var totalSeconds = DateHelpers.TotalSeconds(state.Sessions);
        var atlasAccuracy = state.AtlasProgress.TotalQuestions > 0
            ? (int)Math.Round(100.0 * state.AtlasProgress.TotalCorrect / state.AtlasProgress.TotalQuestions)
            : (int?)null;
        var week = DateHelpers.LastNDays(7, now);
        var secondsByDate = DateHelpers.SecondsByDate(state.Sessions);
        var weekSeconds = week.Sum(day => secondsByDate.GetValueOrDefault(day.Key));
        var weekBars = week.Select(day => new WeekBar(day.IsToday ? "今天" : day.Weekday.Replace("周", ""), secondsByDate.GetValueOrDefault(day.Key), day.IsToday)).ToList();

        var stageProgress = PlanLibrary.Stages.Select(stage =>
        {
            var done = stage.Items.Count(item => PlanLibrary.IsItemDone(item, state.PlanProgress));
            return (Stage: stage, Done: done, Total: stage.Items.Count, Complete: done == stage.Items.Count);
        }).ToList();
        var allPlanDone = stageProgress.All(entry => entry.Complete);
        var currentStageInfo = stageProgress.FirstOrDefault(entry => !entry.Complete);
        if (currentStageInfo.Stage is null) currentStageInfo = stageProgress[^1];
        var nextItem = currentStageInfo.Stage.Items.FirstOrDefault(item => !PlanLibrary.IsItemDone(item, state.PlanProgress)) ?? currentStageInfo.Stage.Items[0];
        var completedPlan = PlanLibrary.Items.Count(item => PlanLibrary.IsItemDone(item, state.PlanProgress));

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
            ("atlas", "寻音挑战 · 10 题", "在指板上快速找到目标音，建立音名与位置的直觉。", "约 2 分钟", "/atlas?mode=quiz", "target", todaySessions.Any(session => session.Type == SessionType.Atlas), "开始"),
            ("exercise", $"跟练《{dailyExercise.Title}》", dailyExercise.Subtitle, $"{dailyExercise.Bpm} BPM · 约 {dailyExercise.DurationMin} 分钟", $"/practice/{dailyExercise.Id}", "music", todaySessions.Any(session => session.Type == SessionType.Exercise && session.RefId == dailyExercise.Id), "跟练"),
            ("ear", "耳力热身 · 音程听辨", "先听根音，再听目标音，辨认它们之间的距离。", "10 题 · 约 3 分钟", "/ear?mode=interval", "headphones", todaySessions.Any(session => session.Type == SessionType.Ear), "听辨"),
        };
        var doneTasks = tasks.Count(task => task.Done);
        var primaryRoute = allPlanDone ? "/library" : nextItem.Route;
        var primaryLabel = allPlanDone ? "探索更多练习" : nextItem.Kind switch
        {
            PlanItemKind.Exercise => "开始今日跟练",
            PlanItemKind.Quiz => "开始寻音挑战",
            PlanItemKind.Ear => "开始耳力热身",
            _ => "开始今日练习",
        };

        _root.Children.Add(BuildHero(state, now, todaySeconds, goalSeconds, goalProgress, streak, weekSeconds, primaryRoute, primaryLabel, allPlanDone, nextItem));
        _root.Children.Add(BuildStats(todaySeconds, state.Profile.DailyGoalMin, streak, bestStreak, totalSeconds, state.Sessions.Count, atlasAccuracy, state.AtlasProgress.Rounds));

        var left = new StackPanel { Spacing = 16 };
        left.Children.Add(BuildToday(tasks, doneTasks));
        left.Children.Add(BuildContinue(featuredExercise, featuredProgress, state.LastExerciseId is not null));
        left.Children.Add(BuildTools());

        var right = new StackPanel { Spacing = 16 };
        right.Children.Add(BuildWeek(weekBars, weekSeconds, state.Profile.DailyGoalMin, week));
        right.Children.Add(BuildPath(currentStageInfo, completedPlan, state));
        right.Children.Add(BuildRecent(state, todayKey));

        _root.Children.Add(new SplitLayout
        {
            SideWidth = 322,
            Gap = 18,
            Breakpoint = 980,
            Children = { left, right },
        });
    }

    private Control BuildHero(
        AppState state,
        DateTime now,
        double todaySeconds,
        double goalSeconds,
        double goalProgress,
        int streak,
        double weekSeconds,
        string primaryRoute,
        string primaryLabel,
        bool allPlanDone,
        PlanItem nextItem)
    {
        var left = new StackPanel { Spacing = 0 };
        left.Children.Add(Ui.Eyebrow($"{DateHelpers.GreetingForHour(now.Hour)}，{state.Profile.Name}  ·  {DateHelpers.FriendlyDate(now)}", Palette.OnDarkMuted));
        left.Children.Add(new Border { Height = 14 });
        left.Children.Add(Ui.Display("把指板，", 54, Palette.Cream, lineHeight: 57));
        left.Children.Add(Ui.Display("练成你的地图。", 54, Palette.Amber, italic: true, lineHeight: 61));
        left.Children.Add(new Border { Height = 14 });
        left.Children.Add(Ui.T("不靠死记硬背。每天十几分钟，把音名、音阶与指弹乐句，一点一点连成自己的手感。", 12.5, Palette.OnDarkMuted, lineHeight: 1.85, maxWidth: 520));
        left.Children.Add(new Border { Height = 22 });
        var actions = new FlowPanel { HorizontalSpacing = 9, VerticalSpacing = 9 };
        actions.Children.Add(Ui.Btn(primaryLabel, "amber", "arrow-right", () => _services.Navigate(primaryRoute), large: true));
        actions.Children.Add(Ui.Btn("逛逛指板", "onDark", "guitar", () => _services.Navigate("/atlas"), large: true));
        left.Children.Add(actions);
        left.Children.Add(new Border { Height = 16 });
        var nextText = allPlanDone ? "四个阶段已全部完成，去曲库挑一首新曲子。" : $"下一步 · {nextItem.Title}";
        var dot = new Border { Width = 6, Height = 6, CornerRadius = new CornerRadius(3), Background = Palette.Brush(Palette.Amber), VerticalAlignment = VerticalAlignment.Center };
        left.Children.Add(Ui.HStack(8, dot, Ui.T(nextText, 10.5, Palette.OnDarkMuted, wrap: false)));

        // Goal ring card.
        var goalHead = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto") };
        goalHead.Children.Add(Ui.T("今日练习", 9.5, Palette.OnDarkMuted, FontWeight.Bold, wrap: false));
        var statusText = Ui.T(todaySeconds > 0 ? "已开始 · 保持手感" : "等待第一遍", 9, Palette.OnDarkFaint, wrap: false);
        Grid.SetColumn(statusText, 1);
        goalHead.Children.Add(statusText);
        var ring = new ProgressRingControl
        {
            Value = goalProgress,
            RingSize = 148,
            StrokeWidth = 8.5,
            Color = Palette.Amber,
            TrackColor = "#26F7F2E7",
            CenterMain = DateHelpers.MinutesLabel(todaySeconds),
            CenterSub = $"/ {state.Profile.DailyGoalMin} 分钟",
            MainSize = 43,
            MainColor = Palette.Cream,
            SubColor = Palette.OnDarkMuted,
        };
        var note = goalProgress >= 1
            ? "今日目标已达成。再弹一遍喜欢的乐句，把感觉留住。"
            : todaySeconds > 0
                ? $"再练 {Math.Max(1, (int)Math.Ceiling((goalSeconds - todaySeconds) / 60))} 分钟，完成今天的小目标。"
                : "今天的第一遍，不用完美，只要开始。";
        var foot = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto") };
        foot.Children.Add(Ui.HStack(4, new IconControl("flame", 12, Palette.Amber), Ui.T($"连续 {streak} 天", 9.5, Palette.OnDarkMuted, FontWeight.Bold, wrap: false)));
        var weekLabel = Ui.T($"本周 {DateHelpers.MinutesLabel(weekSeconds)} 分钟", 9.5, Palette.OnDarkMuted, FontWeight.Bold, wrap: false);
        Grid.SetColumn(weekLabel, 1);
        foot.Children.Add(weekLabel);
        var card = new Border
        {
            Width = 284,
            Background = Palette.Brush("#660A1C14"),
            BorderBrush = Palette.Brush("#26F7F2E7"),
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(24),
            Padding = new Thickness(18, 15, 18, 13),
            HorizontalAlignment = HorizontalAlignment.Center,
            Child = Ui.VStack(8,
                goalHead,
                new Border { Child = ring, HorizontalAlignment = HorizontalAlignment.Center },
                Ui.T(note, 10.5, Palette.OnDarkMuted, wrap: true, lineHeight: 1.65, alignment: TextAlignment.Center),
                Ui.Divider(2, 1),
                foot),
        };
        _heroGoalCard = card;

        var layout = new SplitLayout
        {
            SideWidth = 290,
            Gap = 26,
            Breakpoint = 760,
            Children = { left, new Border { Child = card, VerticalAlignment = VerticalAlignment.Center } },
        };
        var hero = new Border
        {
            Background = Palette.Brush(Palette.Forest),
            CornerRadius = new CornerRadius(28),
            Padding = new Thickness(36, 34, 36, 30),
            Child = layout,
        };
        var art = new CoverArtControl
        {
            Ink = Palette.Cream,
            LineColor = "#3DF7F2E7",
            Accent = Palette.Amber,
            ArtOpacity = 0.3,
            RotationDegrees = -10,
            Width = 520,
            Height = 380,
            HorizontalAlignment = HorizontalAlignment.Right,
            VerticalAlignment = VerticalAlignment.Center,
            Margin = new Thickness(0, 0, -70, 0),
        };
        var grid = new Grid();
        grid.Children.Add(art);
        grid.Children.Add(hero);
        return new Border { CornerRadius = new CornerRadius(28), ClipToBounds = true, Child = grid, BoxShadow = BoxShadows.Parse("0 16 44 0 #1F183B2D") };
    }

    private static Control BuildStats(double todaySeconds, int goalMin, int streak, int bestStreak, double totalSeconds, int sessionCount, int? atlasAccuracy, int atlasRounds)
    {
        var grid = new AdaptiveGrid { MinItemWidth = 148, MaxColumns = 4, ColumnSpacing = 11, RowSpacing = 11 };
        grid.Children.Add(StatCard("clock", Palette.AmberSoft, Palette.AmberDeep, "今日练习", DateHelpers.MinutesLabel(todaySeconds), "分钟", $"目标 {goalMin} 分钟"));
        grid.Children.Add(StatCard("flame", Palette.ClaySoft, Palette.Clay, "连续打卡", streak.ToString(), "天", bestStreak > 0 ? $"最长连续 {bestStreak} 天" : "从今天开始"));
        grid.Children.Add(StatCard("activity", Palette.Sage, Palette.SageDeep, "累计练习", DateHelpers.MinutesLabel(totalSeconds), "分钟", $"共 {sessionCount} 次练习"));
        grid.Children.Add(StatCard("target", Palette.ForestSoft, Palette.Forest, "寻音正确率", atlasAccuracy?.ToString() ?? "—", atlasAccuracy is null ? "" : "%", atlasRounds > 0 ? $"已完成 {atlasRounds} 轮挑战" : "完成首轮寻音挑战"));
        return grid;
    }

    private static Border StatCard(string icon, string iconBg, string iconFg, string label, string value, string unit, string sub)
    {
        var iconBox = new Border { Width = 34, Height = 34, CornerRadius = new CornerRadius(11), Background = Palette.Brush(iconBg), Child = new IconControl(icon, 17, iconFg), VerticalAlignment = VerticalAlignment.Top };
        var valueRow = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 4 };
        valueRow.Children.Add(Ui.Display(value, 27, Palette.Ink, lineHeight: 29));
        if (!string.IsNullOrEmpty(unit)) valueRow.Children.Add(Ui.T(unit, 9.5, Palette.Muted, FontWeight.Bold, wrap: false));
        var copy = Ui.VStack(2, Ui.T(label, 9.5, Palette.Muted, FontWeight.Bold, wrap: false), valueRow, Ui.T(sub, 9.5, Palette.Muted, wrap: false));
        return Ui.Card(Ui.HStack(10, iconBox, copy), padding: 13, radius: 17);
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
                Width = 28, Height = 28, CornerRadius = new CornerRadius(14),
                Background = Palette.Brush(task.Done ? Palette.Success : Palette.SurfaceStrong),
                BorderBrush = Palette.Brush(task.Done ? Palette.Success : Palette.LineStrong),
                BorderThickness = task.Done ? new Thickness(0) : new Thickness(1),
                Child = task.Done ? new IconControl("check", 13, Palette.Cream, false, 2.8) : Ui.T($"0{index + 1}", 10.5, Palette.Muted, FontWeight.SemiBold, display: true, wrap: false),
                VerticalAlignment = VerticalAlignment.Center,
                HorizontalAlignment = HorizontalAlignment.Center,
            };
            var iconBox = new Border { Width = 37, Height = 37, CornerRadius = new CornerRadius(12), Background = Palette.Brush(Palette.Paper), Child = new IconControl(task.Icon, 18, Palette.InkSoft), VerticalAlignment = VerticalAlignment.Center };
            var metaRow = new FlowPanel { HorizontalSpacing = 9, VerticalSpacing = 2 };
            metaRow.Children.Add(Ui.T(task.Meta, 9.5, Palette.MutedLight, FontWeight.SemiBold, wrap: false));
            if (task.Done) metaRow.Children.Add(Ui.T("今天已完成", 9.5, Palette.Success, FontWeight.Bold, wrap: false));
            var copy = Ui.VStack(2,
                Ui.T(task.Title, 13, task.Done ? Palette.Muted : Palette.Ink, FontWeight.Bold, wrap: true),
                Ui.T(task.Description, 10.5, Palette.Muted, lineHeight: 1.55, wrap: true),
                metaRow);
            var button = Ui.Btn(task.Done ? "再练" : task.Cta, task.Done ? "secondary" : "primary", null, () => _services.Navigate(task.Route), small: true, automationId: $"task-{task.Id}");
            var row = new Grid { ColumnDefinitions = new ColumnDefinitions("30,38,*,Auto"), ColumnSpacing = 11, Margin = new Thickness(0, index == 0 ? 2 : 13, 0, index == tasks.Count - 1 ? 1 : 13) };
            Grid.SetColumn(indexBox, 0);
            Grid.SetColumn(iconBox, 1);
            Grid.SetColumn(copy, 2);
            Grid.SetColumn(button, 3);
            row.Children.Add(indexBox);
            row.Children.Add(iconBox);
            row.Children.Add(copy);
            row.Children.Add(button);
            rows.Children.Add(row);
        }
        var head = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto"), ColumnSpacing = 12, Margin = new Thickness(0, 0, 0, 6) };
        var title = Ui.VStack(3, Ui.Eyebrow("Today's Practice"), Ui.Display("今天，练这三件事", 23), Ui.T("指板、手指、耳朵各一点。不用贪多，完整弹完一遍就算赢。", 10.5, Palette.Muted, lineHeight: 1.6));
        var badge = Ui.Badge($"{doneTasks} / {tasks.Count} 已完成", "sage");
        badge.VerticalAlignment = VerticalAlignment.Top;
        Grid.SetColumn(badge, 1);
        head.Children.Add(title);
        head.Children.Add(badge);
        var body = Ui.VStack(0, head, rows);
        return Ui.Card(body, padding: 19, radius: 22);
    }

    private Control BuildContinue(Exercise exercise, ExerciseProgress? progress, bool hasLast)
    {
        var meta = new FlowPanel { HorizontalSpacing = 5, VerticalSpacing = 5 };
        meta.Children.Add(Ui.Badge(ExerciseLibrary.LevelLabels[exercise.Level], "onDark"));
        meta.Children.Add(Ui.Badge(MusicTheory.ScaleLabel(exercise.RootPc, exercise.ScaleId), "onDark"));
        meta.Children.Add(Ui.Badge($"{exercise.Bpm} BPM", "onDark"));
        meta.Children.Add(Ui.Badge($"{exercise.DurationMin} 分钟", "onDark"));
        var actions = new FlowPanel { HorizontalSpacing = 10, VerticalSpacing = 8 };
        actions.Children.Add(Ui.Btn(progress?.Completions > 0 ? "继续跟练" : "开始跟练", "amber", "play", () => _services.Navigate($"/practice/{exercise.Id}")));
        actions.Children.Add(Ui.T(progress?.Completions > 0 ? $"已练 {progress.Completions} 次 · 最佳 {progress.BestBpm} BPM" : "内置示范、节拍器与循环跟练", 9.5, Palette.OnDarkMuted, wrap: false));
        var copy = Ui.VStack(8,
            Ui.Eyebrow(hasLast ? "Continue · 继续上次" : "Featured · 为你推荐", Palette.OnDarkMuted),
            Ui.Display($"《{exercise.Title}》", 33, Palette.Cream, lineHeight: 36),
            Ui.T(exercise.Subtitle, 11.5, Palette.OnDarkMuted, FontWeight.SemiBold, wrap: false),
            Ui.T(exercise.Description, 11, Palette.OnDarkMuted, lineHeight: 1.75, maxWidth: 440),
            meta,
            actions);
        // Decorative disc.
        var disc = new Border
        {
            Width = 162, Height = 162, CornerRadius = new CornerRadius(81),
            Background = Palette.Brush(Palette.Amber),
            HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center,
            Child = Ui.VStack(3,
                Ui.T("FRETLOOM", 7, Palette.Forest, FontWeight.Bold, wrap: false, letterSpacing: 1.7, alignment: TextAlignment.Center),
                Ui.Display(exercise.Title, 32, Palette.Forest, lineHeight: 36),
                Ui.T($"{exercise.Bpm} BPM · {exercise.Bars} 小节", 8, Palette.Forest, FontWeight.Bold, wrap: false, alignment: TextAlignment.Center)),
        };
        var art = new Grid();
        art.Children.Add(new CoverArtControl { Ink = Palette.Cream, LineColor = "#40F7F2E7", Accent = Palette.Amber, ArtOpacity = 0.3, RotationDegrees = 8, Width = 230, Height = 220, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center });
        art.Children.Add(disc);
        var layout = new SplitLayout { SideWidth = 190, Gap = 12, Breakpoint = 660, Children = { copy, art } };
        var card = new Border { Background = Palette.Brush(Palette.Forest2), CornerRadius = new CornerRadius(24), Padding = new Thickness(25, 23, 25, 22), Child = layout };
        var grid = new Grid { ClipToBounds = true };
        grid.Children.Add(card);
        return new Border { CornerRadius = new CornerRadius(24), ClipToBounds = true, Child = grid };
    }

    private Control BuildTools()
    {
        var grid = new AdaptiveGrid { MinItemWidth = 176, MaxColumns = 3, ColumnSpacing = 10, RowSpacing = 10 };
        grid.Children.Add(ToolCard("rhythm", Palette.AmberSoft, Palette.AmberDeep, "节奏工坊", "会呼吸的节拍器，慢速也能稳住拍子。", "/rhythm"));
        grid.Children.Add(ToolCard("headphones", Palette.Sage, Palette.SageDeep, "耳力训练", "音程、音名与级数，让耳朵先认出声音。", "/ear"));
        grid.Children.Add(ToolCard("chords", Palette.ClaySoft, Palette.Clay, "和弦词典", "21 个常用和弦与 CAGED 五型，一按就能听。", "/chords"));
        var header = Ui.SectionHeader("Toolbox", "随手可用的练习工具", action: Ui.Btn("全部工具", "ghost", "arrow-right", () => _services.Navigate("/toolbox"), small: true));
        return Ui.VStack(11, header, grid);
    }

    private Control ToolCard(string icon, string bg, string fg, string title, string desc, string route)
    {
        var iconBox = new Border { Width = 36, Height = 36, CornerRadius = new CornerRadius(12), Background = Palette.Brush(bg), Child = new IconControl(icon, 19, fg), VerticalAlignment = VerticalAlignment.Top };
        var copy = Ui.VStack(2, Ui.T(title, 12, Palette.Ink, FontWeight.Bold, wrap: false), Ui.T(desc, 9.5, Palette.Muted, lineHeight: 1.5));
        var row = new Grid { ColumnDefinitions = new ColumnDefinitions("Auto,*,Auto"), ColumnSpacing = 9 };
        Grid.SetColumn(iconBox, 0);
        Grid.SetColumn(copy, 1);
        var arrow = new IconControl("chevron-right", 15, Palette.MutedLight);
        arrow.VerticalAlignment = VerticalAlignment.Center;
        Grid.SetColumn(arrow, 2);
        row.Children.Add(iconBox);
        row.Children.Add(copy);
        row.Children.Add(arrow);
        var button = new Button
        {
            Background = Palette.Brush(Palette.Surface),
            BorderBrush = Palette.Brush(Palette.Line),
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(17),
            Padding = new Thickness(12),
            HorizontalAlignment = HorizontalAlignment.Stretch,
            HorizontalContentAlignment = HorizontalAlignment.Stretch,
            Content = row,
            Cursor = new Avalonia.Input.Cursor(Avalonia.Input.StandardCursorType.Hand),
        };
        button.Click += (_, _) => _services.Navigate(route);
        button.PointerEntered += (_, _) => button.Background = Palette.Brush(Palette.SurfaceStrong);
        button.PointerExited += (_, _) => button.Background = Palette.Brush(Palette.Surface);
        return button;
    }

    private static Control BuildWeek(List<WeekBar> bars, double weekSeconds, int goalMin, List<DayBucket> week)
    {
        var header = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto") };
        header.Children.Add(Ui.VStack(3, Ui.Eyebrow("Rhythm of Practice"), Ui.Display("最近 7 天", 23)));
        var total = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 4, VerticalAlignment = VerticalAlignment.Bottom };
        total.Children.Add(Ui.Display(DateHelpers.MinutesLabel(weekSeconds), 26));
        total.Children.Add(Ui.T("分钟", 9.5, Palette.Muted, FontWeight.Bold, wrap: false));
        Grid.SetColumn(total, 1);
        header.Children.Add(total);
        var chart = new WeekChartControl { Bars = bars, GoalSeconds = goalMin * 60.0, Height = 174 };
        var activeDays = week.Count(day => bars.Any(bar => bar.IsToday == day.IsToday && bar.Seconds > 0));
        var foot = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto") };
        foot.Children.Add(Ui.T($"每天 {goalMin} 分钟的小目标", 9.5, Palette.Muted, wrap: false));
        var right = Ui.T($"{bars.Count(bar => bar.Seconds > 0)} / 7 天有练习", 9.5, Palette.Muted, wrap: false);
        Grid.SetColumn(right, 1);
        foot.Children.Add(right);
        return Ui.Card(Ui.VStack(6, header, chart, Ui.Divider(4, 4), foot), padding: 18, radius: 22);
    }

    private Control BuildPath((PlanStage Stage, int Done, int Total, bool Complete) info, int completedPlan, AppState state)
    {
        var header = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto") };
        header.Children.Add(Ui.VStack(3, Ui.Eyebrow("Your Path"), Ui.Display("进阶路径", 23)));
        var chip = Ui.Badge($"阶段 {info.Stage.Index}", "amber");
        Grid.SetColumn(chip, 1);
        chip.VerticalAlignment = VerticalAlignment.Top;
        header.Children.Add(chip);
        var progressRow = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto"), ColumnSpacing = 9 };
        progressRow.Children.Add(new LineProgress(completedPlan / (double)PlanLibrary.Items.Count, Palette.Amber, Palette.Line, 6));
        var count = Ui.T($"{completedPlan} / {PlanLibrary.Items.Count}", 9.5, Palette.Muted, FontWeight.Bold, wrap: false);
        Grid.SetColumn(count, 1);
        progressRow.Children.Add(count);
        var list = new StackPanel { Spacing = 6 };
        foreach (var item in info.Stage.Items)
        {
            var done = PlanLibrary.IsItemDone(item, state.PlanProgress);
            var check = new Border
            {
                Width = 15, Height = 15, CornerRadius = new CornerRadius(8),
                Background = Palette.Brush(done ? Palette.Success : Palette.Transparent),
                BorderBrush = Palette.Brush(done ? Palette.Success : Palette.LineStrong),
                BorderThickness = done ? new Thickness(0) : new Thickness(1),
                Child = done ? new IconControl("check", 9, Palette.Cream, false, 2.6) : null,
                VerticalAlignment = VerticalAlignment.Top,
                Margin = new Thickness(0, 2, 0, 0),
            };
            list.Children.Add(Ui.HStack(7, check, Ui.T(item.Title, 10.5, done ? Palette.Muted : Palette.InkSoft, wrap: true)));
        }
        return Ui.Card(Ui.VStack(8,
            header,
            Ui.Display($"{info.Stage.Title} · {info.Stage.Subtitle}", 18, lineHeight: 24),
            Ui.T(info.Stage.Description, 10.5, Palette.Muted, lineHeight: 1.6),
            progressRow,
            Ui.Divider(2, 2),
            list,
            Ui.Btn("查看完整路径", "secondary", "arrow-right", () => _services.Navigate("/plan"), small: true, block: true)), padding: 18, radius: 22);
    }

    private Control BuildRecent(AppState state, string todayKey)
    {
        var header = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto") };
        header.Children.Add(Ui.VStack(3, Ui.Eyebrow("Recent"), Ui.Display("最近练习", 23)));
        var more = Ui.Btn("全部", "ghost", "arrow-right", () => _services.Navigate("/profile"), small: true);
        Grid.SetColumn(more, 1);
        more.VerticalAlignment = VerticalAlignment.Bottom;
        header.Children.Add(more);
        var body = new StackPanel { Spacing = 0 };
        if (state.Sessions.Count == 0)
        {
            var emptyIcon = new Border { Width = 34, Height = 34, CornerRadius = new CornerRadius(17), Background = Palette.Brush(Palette.AmberSoft), Child = new IconControl("sparkles", 17, Palette.AmberDeep) };
            body.Children.Add(Ui.HStack(9, emptyIcon, Ui.T("完成第一遍跟练后，这里会出现你的练习足迹。", 10.5, Palette.Muted, lineHeight: 1.55)));
        }
        else
        {
            for (var index = 0; index < Math.Min(3, state.Sessions.Count); index += 1)
            {
                var session = state.Sessions[index];
                if (index > 0) body.Children.Add(Ui.Divider(0, 0));
                var icon = session.Type switch
                {
                    SessionType.Exercise => "music",
                    SessionType.Atlas => "target",
                    SessionType.Ear => "headphones",
                    SessionType.Rhythm => "metronome",
                    _ => "sparkles",
                };
                var iconBox = new Border { Width = 30, Height = 30, CornerRadius = new CornerRadius(10), Background = Palette.Brush(Palette.AmberSoft), Child = new IconControl(icon, 15, Palette.AmberDeep) };
                var when = session.Date == todayKey ? "今天" : session.Date.Length >= 10 ? session.Date[5..].Replace('-', '/') : session.Date;
                var meta = string.IsNullOrEmpty(session.Detail) ? when : $"{when} · {session.Detail}";
                var copy = Ui.VStack(0, Ui.T(session.Title, 10.5, Palette.Ink, FontWeight.Bold, wrap: false), Ui.T(meta, 9, Palette.Muted, wrap: false));
                var row = new Grid { ColumnDefinitions = new ColumnDefinitions("Auto,*,Auto"), ColumnSpacing = 9, Margin = new Thickness(0, 9, 0, 9) };
                Grid.SetColumn(iconBox, 0);
                Grid.SetColumn(copy, 1);
                var minutes = Ui.Display(DateHelpers.MinutesLabel(session.Seconds) + "′", 14, Palette.Muted);
                Grid.SetColumn(minutes, 2);
                row.Children.Add(iconBox);
                row.Children.Add(copy);
                row.Children.Add(minutes);
                body.Children.Add(row);
            }
        }
        return Ui.Card(Ui.VStack(8, header, body), padding: 18, radius: 22);
    }
}
