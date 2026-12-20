using System.Globalization;
using System.Text;
using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Platform.Storage;
using Avalonia.Threading;
using Fretloom.Controls;
using Fretloom.Core;
using Fretloom.Core.State;
using Fretloom.Services;

namespace Fretloom.Views.Pages;

/// <summary>
/// 学习档案：个人资料与每日目标、练习统计、最近 7 天柱状图、最近练习列表、
/// 音量设置、JSON 备份的导出 / 导入 / 重置，以及跨端信息。
/// 所有数据来自本机 AppStore；修改资料、导入或重置后通过 Rebuild() 原地刷新。
/// </summary>
public sealed class ProfilePage : UserControl
{
    private const string RepoUrl = "https://github.com/ViewSuSu/fretloom";
    private const string AppVersion = "1.0.1";
    private static readonly int[] GoalOptions = [5, 10, 15, 20, 30, 45, 60];

    private readonly AppServices _services;
    private readonly StackPanel _root = new() { Orientation = Orientation.Vertical, Spacing = 22 };
    private readonly DispatcherTimer _volumeTimer = new() { Interval = TimeSpan.FromMilliseconds(160) };

    private TextBox? _nameBox;
    private TextBlock? _volumePercent;
    private string? _nameDraft;
    private double? _pendingVolume;
    private bool _confirmReset;

    public ProfilePage(AppServices services)
    {
        _services = services;
        HorizontalContentAlignment = HorizontalAlignment.Stretch;
        VerticalContentAlignment = VerticalAlignment.Top;
        _volumeTimer.Tick += (_, _) => FlushVolume();
        Content = _root;
        Rebuild();
    }

    /// <summary>Re-reads the latest store state and rebuilds the whole page in place.</summary>
    private void Rebuild()
    {
        FlushVolume();
        var state = _services.Store.State;
        _root.Children.Clear();
        _nameBox = null;
        _volumePercent = null;

        _root.Children.Add(Ui.PageTitle(
            "学习档案 · YOUR PRACTICE",
            "每一次摸琴，都算数。",
            "你的练习记录只保存在本机。可随时导出备份，或从备份恢复。"));
        _root.Children.Add(BuildPersonalCard(state));

        var main = new StackPanel { Orientation = Orientation.Vertical, Spacing = 20 };
        main.Children.Add(BuildStats(state));
        main.Children.Add(BuildWeekCard(state));
        main.Children.Add(BuildRecentCard(state));

        var side = new StackPanel { Orientation = Orientation.Vertical, Spacing = 20 };
        side.Children.Add(BuildSettingsCard(state));
        side.Children.Add(BuildDataCard());

        var split = new SplitLayout { SideWidth = 350, Gap = 18, Breakpoint = 880 };
        split.Children.Add(main);
        split.Children.Add(side);
        _root.Children.Add(split);
    }

    // ---------------------------------------------------------------- personal card

    private Control BuildPersonalCard(AppState state)
    {
        var profile = state.Profile;
        var name = string.IsNullOrWhiteSpace(profile.Name) ? "琴友" : profile.Name.Trim();

        var avatarText = Ui.Display(InitialFor(name), 26, Palette.Cream, lineHeight: 1.0);
        avatarText.HorizontalAlignment = HorizontalAlignment.Center;
        var avatar = new Border
        {
            Width = 62,
            Height = 62,
            CornerRadius = new CornerRadius(31),
            Background = Palette.Brush(Palette.Forest),
            Child = avatarText,
            VerticalAlignment = VerticalAlignment.Top,
        };

        var joined = ParseDateTime(profile.CreatedAt);
        var joinedLine = joined is { } created
            ? $"加入于 {created:yyyy 年 M 月 d 日} · 第 {Math.Max(1, (DateTime.Today - created.Date).Days + 1)} 天"
            : "从今天开始，记录每一次摸琴。";

        var whoCopy = new StackPanel { Orientation = Orientation.Vertical, Spacing = 3, VerticalAlignment = VerticalAlignment.Center };
        whoCopy.Children.Add(Ui.Eyebrow("琴友档案 · PROFILE", Palette.AmberDeep));
        whoCopy.Children.Add(Ui.Display(name, 28, Palette.Ink));
        whoCopy.Children.Add(Ui.T(joinedLine, 11, Palette.Muted, lineHeight: 1.55));

        var who = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 14 };
        who.Children.Add(avatar);
        who.Children.Add(whoCopy);

        var nameBox = new TextBox
        {
            Text = _nameDraft ?? name,
            PlaceholderText = "怎么称呼你？",
            MaxLength = 20,
            HorizontalAlignment = HorizontalAlignment.Stretch,
            VerticalAlignment = VerticalAlignment.Center,
        };
        AutomationProperties.SetName(nameBox, "昵称");
        AutomationProperties.SetAutomationId(nameBox, "profile-name");
        nameBox.KeyDown += (_, e) =>
        {
            if (e.Key != Key.Enter) return;
            e.Handled = true;
            SaveName();
        };
        _nameBox = nameBox;

        var saveButton = Ui.Btn("保存", "primary", "check", SaveName, automationId: "profile-save-name");
        AutomationProperties.SetName(saveButton, "保存昵称");
        saveButton.VerticalAlignment = VerticalAlignment.Center;

        var nameRow = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto"), ColumnSpacing = 8 };
        Grid.SetColumn(nameBox, 0);
        Grid.SetColumn(saveButton, 1);
        nameRow.Children.Add(nameBox);
        nameRow.Children.Add(saveButton);

        var nameBlock = new StackPanel { Orientation = Orientation.Vertical, Spacing = 6 };
        nameBlock.Children.Add(Ui.T("昵称", 11, Palette.Muted, FontWeight.SemiBold, wrap: false));
        nameBlock.Children.Add(nameRow);
        nameBlock.Children.Add(Ui.T("最多 20 个字符；保存后会同步显示在侧边栏与首页。", 10, Palette.MutedLight, lineHeight: 1.55));

        var identity = new StackPanel { Orientation = Orientation.Vertical, Spacing = 14 };
        identity.Children.Add(who);
        identity.Children.Add(nameBlock);

        // Daily goal column.
        var goal = Math.Max(1, profile.DailyGoalMin);
        var goalColumn = new StackPanel { Orientation = Orientation.Vertical, Spacing = 10 };
        goalColumn.Children.Add(RowBetween(
            Ui.HStack(7, new IconControl("target", 15, Palette.AmberDeep), Ui.T("每日目标", 11.5, Palette.Ink, FontWeight.Bold, wrap: false)),
            Ui.T($"{goal} 分钟 / 天", 11.5, Palette.AmberInk, FontWeight.Bold, wrap: false)));

        var options = GoalOptions.Contains(goal) ? GoalOptions : GoalOptions.Append(goal).OrderBy(value => value).ToArray();
        var chips = new FlowPanel { HorizontalSpacing = 6, VerticalSpacing = 6 };
        foreach (var option in options)
        {
            var selected = option == goal;
            var chip = Ui.Btn($"{option} 分钟", selected ? "amber" : "secondary", null, () => SelectGoal(option), small: true, automationId: $"profile-goal-{option}");
            AutomationProperties.SetName(chip, selected ? $"每日目标 {option} 分钟（当前）" : $"每日目标 {option} 分钟");
            chips.Children.Add(chip);
        }
        goalColumn.Children.Add(chips);
        goalColumn.Children.Add(Ui.T("选一个能坚持的数字。目标只影响首页与档案里的进度提示，不会限制你多练。", 10, Palette.MutedLight, lineHeight: 1.6));

        var todaySeconds = DateHelpers.TotalSecondsOn(state.Sessions, DateHelpers.ToDateKey());
        var goalSeconds = goal * 60.0;
        var todayRatio = goalSeconds <= 0 ? 0 : Math.Clamp(todaySeconds / goalSeconds, 0, 1);
        var reached = todaySeconds >= goalSeconds;
        var todayNote = reached
            ? "今天的目标已经达成，保持这份手感。"
            : $"再练 {Math.Max(1, (int)Math.Ceiling((goalSeconds - todaySeconds) / 60.0))} 分钟就达标。";

        var todayBlock = new StackPanel { Orientation = Orientation.Vertical, Spacing = 6 };
        todayBlock.Children.Add(RowBetween(
            Ui.HStack(6, new IconControl("flame", 13, reached ? Palette.Success : Palette.AmberDeep), Ui.T("今日进度", 11, Palette.Muted, FontWeight.SemiBold, wrap: false)),
            Ui.T($"{DateHelpers.MinutesLabel(todaySeconds)} / {goal} 分钟", 11, Palette.Ink, FontWeight.Bold, wrap: false)));
        todayBlock.Children.Add(new LineProgress(todayRatio, reached ? Palette.Success : Palette.Amber, Palette.Line, 6));
        todayBlock.Children.Add(Ui.T(todayNote, 10, Palette.MutedLight, lineHeight: 1.55));

        goalColumn.Children.Add(new Border { Height = 1, Background = Palette.Brush(Palette.Line), Margin = new Thickness(0, 2, 0, 2) });
        goalColumn.Children.Add(todayBlock);

        var grid = new AdaptiveGrid { MinItemWidth = 300, MaxColumns = 2, ColumnSpacing = 28, RowSpacing = 20 };
        grid.Children.Add(identity);
        grid.Children.Add(goalColumn);
        return Ui.Card(grid, padding: 22, radius: 22, background: Palette.Surface, border: Palette.Line);
    }

    private void SaveName()
    {
        var value = (_nameBox?.Text ?? string.Empty).Trim();
        if (value.Length == 0)
        {
            _services.Toast("昵称不能为空，写一个称呼再保存吧。", "error");
            return;
        }
        if (value.Length > 20) value = value[..20];
        _nameDraft = null;
        _confirmReset = false;
        _services.Store.UpdateProfile(name: value);
        _services.Toast("昵称已保存。");
        Rebuild();
    }

    private void SelectGoal(int minutes)
    {
        RememberDraft();
        _confirmReset = false;
        _services.Store.UpdateProfile(dailyGoalMin: minutes);
        _services.Toast($"每日目标已设为 {minutes} 分钟。");
        Rebuild();
    }

    /// <summary>Keeps an unsaved nickname when another action rebuilds the page.</summary>
    private void RememberDraft()
    {
        if (_nameBox is not null) _nameDraft = _nameBox.Text ?? string.Empty;
    }

    private static string InitialFor(string? name)
    {
        var trimmed = (name ?? string.Empty).Trim();
        if (trimmed.Length == 0) return "琴";
        return StringInfo.GetNextTextElement(trimmed, 0).ToUpperInvariant();
    }

    private static DateTime? ParseDateTime(string? raw)
    {
        if (string.IsNullOrWhiteSpace(raw)) return null;
        if (DateTime.TryParse(raw, CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind, out var parsed)) return parsed;
        return DateTime.TryParse(raw, CultureInfo.CurrentCulture, DateTimeStyles.None, out var local) ? local : null;
    }

    private static Grid RowBetween(Control left, Control right)
    {
        var grid = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto"), ColumnSpacing = 10 };
        Grid.SetColumn(left, 0);
        Grid.SetColumn(right, 1);
        right.VerticalAlignment = VerticalAlignment.Center;
        grid.Children.Add(left);
        grid.Children.Add(right);
        return grid;
    }

    // ---------------------------------------------------------------- stats

    private Control BuildStats(AppState state)
    {
        var sessions = state.Sessions;
        var totalSeconds = DateHelpers.TotalSeconds(sessions);
        var totalMinutesText = totalSeconds <= 0
            ? "0"
            : totalSeconds < 60
                ? "<1"
                : ((int)Math.Round(totalSeconds / 60.0)).ToString("N0", CultureInfo.InvariantCulture);
        var streak = DateHelpers.CalculateStreak(sessions);
        var bestStreak = DateHelpers.CalculateBestStreak(sessions);
        var todaySeconds = DateHelpers.TotalSecondsOn(sessions, DateHelpers.ToDateKey());
        var completions = state.ExerciseProgress.Values.Sum(entry => Math.Max(0, entry.Completions));
        var exercisesTouched = state.ExerciseProgress.Count;

        var atlas = state.AtlasProgress;
        var atlasAccuracy = atlas.TotalQuestions > 0
            ? ((int)Math.Round(atlas.TotalCorrect * 100.0 / atlas.TotalQuestions)).ToString(CultureInfo.InvariantCulture)
            : "—";
        var ear = state.EarProgress;
        var earAccuracy = ear.TotalQuestions > 0
            ? ((int)Math.Round(ear.TotalCorrect * 100.0 / ear.TotalQuestions)).ToString(CultureInfo.InvariantCulture)
            : "—";

        var grid = new AdaptiveGrid { MinItemWidth = 132, MaxColumns = 3, ColumnSpacing = 10, RowSpacing = 10 };
        grid.Children.Add(StatCard("clock", Palette.AmberDeep, Palette.AmberSoft, "累计练习", totalMinutesText, "分钟",
            sessions.Count == 0 ? "还没有练习记录" : $"共 {sessions.Count} 次练习"));
        grid.Children.Add(StatCard("flame", Palette.Clay, Palette.ClaySoft, "连续打卡", streak.ToString(CultureInfo.InvariantCulture), "天",
            streak <= 0 ? "今天练一会儿就开始计时" : todaySeconds > 0 ? "今天也摸到琴了" : "昨天练过，今天续上就更好"));
        grid.Children.Add(StatCard("trophy", "#8A611C", "#F3E6C8", "最长连续", bestStreak.ToString(CultureInfo.InvariantCulture), "天",
            bestStreak <= 0 ? "等待你的第一次打卡" : "历史最佳纪录"));
        grid.Children.Add(StatCard("music", "#38533E", Palette.Sage, "完成练习次数", completions.ToString(CultureInfo.InvariantCulture), "次",
            exercisesTouched == 0 ? "还没有完整跟练过" : $"练过 {exercisesTouched} 首练习"));
        grid.Children.Add(StatCard("target", Palette.Forest, Palette.ForestSoft, "寻音正确率", atlasAccuracy, atlas.TotalQuestions > 0 ? "%" : "",
            atlas.TotalQuestions > 0 ? $"累计 {atlas.TotalQuestions} 题 · 最佳 {atlas.BestScore} 题" : "还没有做过寻音挑战"));
        grid.Children.Add(StatCard("ear", Palette.ClayInk, "#F1E6D8", "耳力正确率", earAccuracy, ear.TotalQuestions > 0 ? "%" : "",
            ear.TotalQuestions > 0 ? $"累计 {ear.TotalQuestions} 题 · {ear.Rounds} 轮" : "还没有做过耳力训练"));

        return Ui.VStack(12,
            Ui.SectionHeader("练习统计 · STATISTICS", "你的练习，一目了然。", "所有数字都来自本机的练习记录，练一次就更新一次。"),
            grid);
    }

    private static Control StatCard(string icon, string iconFg, string iconBg, string label, string value, string unit, string sub)
    {
        var bubble = new Border
        {
            Width = 28,
            Height = 28,
            CornerRadius = new CornerRadius(9),
            Background = Palette.Brush(iconBg),
            Child = new IconControl(icon, 14, iconFg, false, 2),
            VerticalAlignment = VerticalAlignment.Center,
        };
        var labelRow = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8 };
        labelRow.Children.Add(bubble);
        labelRow.Children.Add(Ui.T(label, 10.5, Palette.Muted, FontWeight.Bold, wrap: false));

        var valueRow = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 4 };
        var valueText = Ui.Display(value, 27, Palette.Ink, lineHeight: 1.0);
        valueText.VerticalAlignment = VerticalAlignment.Bottom;
        valueRow.Children.Add(valueText);
        if (unit.Length > 0)
        {
            var unitText = Ui.T(unit, 10, Palette.Muted, FontWeight.SemiBold, wrap: false);
            unitText.VerticalAlignment = VerticalAlignment.Bottom;
            unitText.Margin = new Thickness(0, 0, 0, 4);
            valueRow.Children.Add(unitText);
        }

        return new Border
        {
            Background = Palette.Brush(Palette.Surface),
            BorderBrush = Palette.Brush(Palette.Line),
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(18),
            Padding = new Thickness(13, 13, 13, 14),
            Child = Ui.VStack(8, labelRow, valueRow, Ui.T(sub, 9.5, Palette.MutedLight, lineHeight: 1.5)),
        };
    }

    // ---------------------------------------------------------------- week chart

    private Control BuildWeekCard(AppState state)
    {
        var days = DateHelpers.LastNDays(7);
        var byDate = DateHelpers.SecondsByDate(state.Sessions);
        var bars = new List<WeekBar>();
        foreach (var day in days)
        {
            byDate.TryGetValue(day.Key, out var seconds);
            bars.Add(new WeekBar(day.IsToday ? "今天" : day.Weekday.Replace("周", ""), seconds, day.IsToday));
        }

        var goalMin = Math.Max(1, state.Profile.DailyGoalMin);
        var goalSeconds = goalMin * 60.0;
        var weekSeconds = bars.Sum(bar => bar.Seconds);
        var activeDays = bars.Count(bar => bar.Seconds > 0);
        var hitDays = bars.Count(bar => bar.Seconds > 0 && bar.Seconds >= goalSeconds);
        var weekMinutes = DateHelpers.MinutesLabel(weekSeconds);
        var avgMinutes = weekSeconds <= 0 ? 0 : (int)Math.Round(weekSeconds / 60.0 / 7.0);
        var weekGoal = goalSeconds * 7;

        var title = new StackPanel { Orientation = Orientation.Vertical, Spacing = 3 };
        title.Children.Add(Ui.Eyebrow("本周练习 · THIS WEEK", Palette.AmberDeep));
        title.Children.Add(Ui.Display("最近 7 天", 24, Palette.Ink));
        title.Children.Add(Ui.T($"{days[0].Date.Month} 月 {days[0].Date.Day} 日 — {days[6].Date.Month} 月 {days[6].Date.Day} 日", 10.5, Palette.Muted, wrap: false));

        var totalText = Ui.Display($"{weekMinutes} 分钟", 22, Palette.Ink);
        totalText.HorizontalAlignment = HorizontalAlignment.Right;
        var totalCaption = Ui.T($"本周累计 · 目标 {goalMin} 分钟 / 天", 9.5, Palette.Muted, wrap: false, alignment: TextAlignment.Right);
        totalCaption.HorizontalAlignment = HorizontalAlignment.Right;
        var totalBlock = new StackPanel { Orientation = Orientation.Vertical, Spacing = 1, HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Bottom };
        totalBlock.Children.Add(totalText);
        totalBlock.Children.Add(totalCaption);

        var header = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto"), ColumnSpacing = 12 };
        Grid.SetColumn(title, 0);
        Grid.SetColumn(totalBlock, 1);
        header.Children.Add(title);
        header.Children.Add(totalBlock);

        var chart = new WeekChartControl
        {
            Bars = bars,
            GoalSeconds = goalSeconds,
            ChartHeight = 148,
            Height = 172,
            HorizontalAlignment = HorizontalAlignment.Stretch,
            Margin = new Thickness(0, 4, 0, 0),
        };

        var badges = new FlowPanel { HorizontalSpacing = 6, VerticalSpacing = 6 };
        badges.Children.Add(Ui.BadgeWithIcon($"达标 {hitDays} / 7 天", "check", hitDays > 0 ? "sage" : "outline"));
        badges.Children.Add(Ui.BadgeWithIcon($"练习 {activeDays} 天", "calendar", "default"));
        badges.Children.Add(Ui.Badge($"日均 {avgMinutes} 分钟", "default"));

        var goalNote = weekSeconds >= weekGoal
            ? $"本周目标 {DateHelpers.MinutesLabel(weekGoal)} 分钟已达成，漂亮。"
            : weekSeconds <= 0
                ? $"本周还没有记录。每天 {goalMin} 分钟，从今天开始就算数。"
                : $"本周目标 {DateHelpers.MinutesLabel(weekGoal)} 分钟，还差 {DateHelpers.MinutesLabel(weekGoal - weekSeconds)} 分钟。";

        return Ui.Card(Ui.VStack(12,
            header,
            chart,
            Ui.Divider(),
            badges,
            Ui.T(goalNote, 10.5, Palette.Muted, lineHeight: 1.6)), padding: 20, radius: 22);
    }

    // ---------------------------------------------------------------- recent sessions

    private Control BuildRecentCard(AppState state)
    {
        var ordered = state.Sessions
            .OrderByDescending(SessionTime)
            .Take(6)
            .ToList();
        var total = state.Sessions.Count;

        var header = Ui.SectionHeader(
            "最近练习 · RECENT",
            "最近练习",
            total == 0 ? "每一次摸琴都会留在这里。" : "按时间倒序，这里显示最近 6 条练习。",
            total > 0 ? Ui.Badge($"共 {total} 条记录", "outline") : null);

        Control body;
        if (ordered.Count == 0)
        {
            var bubble = new Border
            {
                Width = 48,
                Height = 48,
                CornerRadius = new CornerRadius(24),
                Background = Palette.Brush(Palette.AmberSoft),
                Child = new IconControl("music", 21, Palette.AmberDeep, false, 1.8),
                HorizontalAlignment = HorizontalAlignment.Center,
            };
            var start = Ui.Btn("去今日训练", "primary", "arrow-right", () => _services.Navigate("/"), automationId: "profile-empty-start");
            start.HorizontalAlignment = HorizontalAlignment.Center;
            body = new Border
            {
                Background = Palette.Brush(Palette.PaperSoft),
                BorderBrush = Palette.Brush(Palette.Line),
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(16),
                Padding = new Thickness(20, 26, 20, 24),
                Child = Ui.VStack(10,
                    bubble,
                    Ui.T("还没有练习记录", 14, Palette.Ink, FontWeight.SemiBold, alignment: TextAlignment.Center),
                    Ui.T("从今日训练或任意一首练习曲开始，第一次练习会出现在这里。", 11, Palette.Muted, lineHeight: 1.7, alignment: TextAlignment.Center, maxWidth: 340),
                    start),
            };
        }
        else
        {
            var list = new StackPanel { Orientation = Orientation.Vertical, Spacing = 0 };
            for (var index = 0; index < ordered.Count; index++)
            {
                if (index > 0) list.Children.Add(new Border { Height = 1, Background = Palette.Brush(Palette.Line), Opacity = 0.7 });
                list.Children.Add(BuildSessionRow(ordered[index]));
            }
            body = list;
        }

        var content = new StackPanel { Orientation = Orientation.Vertical, Spacing = 10 };
        content.Children.Add(header);
        if (ordered.Count > 0 && total > ordered.Count)
            content.Children.Add(Ui.T($"仅显示最近 {ordered.Count} 条，共 {total} 条练习记录。", 10, Palette.MutedLight));
        content.Children.Add(body);
        return Ui.Card(content, padding: 20, radius: 22);
    }

    private static Control BuildSessionRow(PracticeSession session)
    {
        var (icon, fg, bg) = SessionStyle(session.Type);
        var bubble = new Border
        {
            Width = 36,
            Height = 36,
            CornerRadius = new CornerRadius(12),
            Background = Palette.Brush(bg),
            Child = new IconControl(icon, 17, fg, false, 1.9),
            VerticalAlignment = VerticalAlignment.Center,
        };

        var titleText = string.IsNullOrWhiteSpace(session.Title) ? "练习记录" : session.Title.Trim();
        var title = Ui.T(titleText, 12.5, Palette.Ink, FontWeight.SemiBold, wrap: false);
        title.TextTrimming = TextTrimming.CharacterEllipsis;

        var date = SessionTime(session);
        var metaParts = new List<string> { DateHelpers.FriendlyDate(date) };
        if (!string.IsNullOrWhiteSpace(session.Detail)) metaParts.Add(session.Detail.Trim());
        var meta = Ui.T(string.Join(" · ", metaParts), 10.5, Palette.Muted, wrap: false);
        meta.TextTrimming = TextTrimming.CharacterEllipsis;

        var copy = new StackPanel { Orientation = Orientation.Vertical, Spacing = 2, VerticalAlignment = VerticalAlignment.Center };
        copy.Children.Add(title);
        copy.Children.Add(meta);

        var minutesText = Ui.Display(DateHelpers.MinutesLabel(session.Seconds), 17, Palette.Ink, lineHeight: 1.0);
        minutesText.HorizontalAlignment = HorizontalAlignment.Right;
        var minutesUnit = Ui.T("分钟", 9, Palette.MutedLight, FontWeight.Bold, wrap: false, alignment: TextAlignment.Right);
        minutesUnit.HorizontalAlignment = HorizontalAlignment.Right;
        var minutes = new StackPanel { Orientation = Orientation.Vertical, Spacing = 2, VerticalAlignment = VerticalAlignment.Center, HorizontalAlignment = HorizontalAlignment.Right };
        minutes.Children.Add(minutesText);
        minutes.Children.Add(minutesUnit);

        var grid = new Grid { ColumnDefinitions = new ColumnDefinitions("Auto,*,Auto"), ColumnSpacing = 11 };
        Grid.SetColumn(bubble, 0);
        Grid.SetColumn(copy, 1);
        Grid.SetColumn(minutes, 2);
        grid.Children.Add(bubble);
        grid.Children.Add(copy);
        grid.Children.Add(minutes);

        return new Border { Padding = new Thickness(2, 11, 2, 11), Child = grid };
    }

    private static DateTime SessionTime(PracticeSession session)
    {
        var parsed = ParseDateTime(session.CreatedAt);
        if (parsed is { } value) return value;
        return DateHelpers.FromDateKey(session.Date ?? string.Empty);
    }

    private static (string Icon, string Fg, string Bg) SessionStyle(SessionType type) => type switch
    {
        SessionType.Exercise => ("music", Palette.AmberDeep, Palette.AmberSoft),
        SessionType.Atlas => ("target", Palette.Forest, Palette.ForestSoft),
        SessionType.Ear => ("ear", Palette.ClayInk, Palette.ClaySoft),
        SessionType.Rhythm => ("metronome", "#8A611C", "#F3E6C8"),
        SessionType.Caged => ("guitar", "#38533E", Palette.Sage),
        SessionType.Transpose => ("compass", "#8A611C", "#F3E6C8"),
        SessionType.Chord => ("chords", "#38533E", Palette.Sage),
        SessionType.Plan => ("map", Palette.InkSoft, Palette.PaperDeep),
        _ => ("activity", Palette.InkSoft, Palette.PaperDeep),
    };

    // ---------------------------------------------------------------- settings (volume)

    private Control BuildSettingsCard(AppState state)
    {
        var percent = (int)Math.Round(Math.Clamp(state.Settings.Volume, 0, 1) * 100);
        _volumePercent = Ui.T($"{percent}%", 12, Palette.AmberInk, FontWeight.Bold, wrap: false);

        var slider = new Slider
        {
            Minimum = 0,
            Maximum = 100,
            Value = percent,
            SmallChange = 1,
            LargeChange = 10,
            TickFrequency = 5,
            IsSnapToTickEnabled = false,
            HorizontalAlignment = HorizontalAlignment.Stretch,
            Margin = new Thickness(-4, 0, -4, 0),
        };
        AutomationProperties.SetName(slider, "练习音量");
        AutomationProperties.SetAutomationId(slider, "profile-volume");
        slider.ValueChanged += OnVolumeChanged;

        var head = RowBetween(
            Ui.HStack(7, new IconControl("volume", 15, Palette.AmberDeep), Ui.T("输出音量", 12, Palette.Ink, FontWeight.Bold, wrap: false)),
            _volumePercent);

        return Ui.Card(Ui.VStack(12,
            Ui.SectionHeader("偏好设置 · SETTINGS", "声音"),
            Ui.Divider(),
            Ui.VStack(6,
                head,
                slider,
                Ui.T("音色由本地合成，离线可用。音量会立即应用到指板、示范与节拍器。", 10.5, Palette.Muted, lineHeight: 1.7))),
            padding: 20, radius: 22);
    }

    private void OnVolumeChanged(object? sender, RangeBaseValueChangedEventArgs e)
    {
        var percent = Math.Clamp((int)Math.Round(e.NewValue), 0, 100);
        if (_volumePercent is not null) _volumePercent.Text = $"{percent}%";
        _pendingVolume = percent / 100.0;
        _volumeTimer.Stop();
        _volumeTimer.Start();
    }

    /// <summary>Writes the latest slider value once, after a short pause in dragging.</summary>
    private void FlushVolume()
    {
        _volumeTimer.Stop();
        if (_pendingVolume is not { } pending) return;
        _pendingVolume = null;
        if (Math.Abs(_services.Store.State.Settings.Volume - pending) > 0.0005)
            _services.Store.UpdateSettings(volume: pending);
    }

    private void DiscardPendingVolume()
    {
        _volumeTimer.Stop();
        _pendingVolume = null;
    }

    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        FlushVolume();
        base.OnDetachedFromVisualTree(e);
    }

    // ---------------------------------------------------------------- data management

    private Control BuildDataCard()
    {
        var actions = new StackPanel { Orientation = Orientation.Vertical, Spacing = 8 };
        actions.Children.Add(Ui.Btn("导出 JSON 备份", "primary", "download", () => _ = ExportAsync(), block: true, automationId: "profile-export"));
        actions.Children.Add(Ui.Btn("从 JSON 恢复", "secondary", "upload", () => _ = ImportAsync(), block: true, automationId: "profile-import"));
        actions.Children.Add(Ui.Divider(4, 2));
        if (_confirmReset) actions.Children.Add(BuildResetConfirm());
        else actions.Children.Add(Ui.Btn("重置学习数据", "danger", "trash", RequestReset, block: true, automationId: "profile-reset"));

        return Ui.Card(Ui.VStack(12,
            Ui.SectionHeader("数据管理 · DATA", "你的数据，由你保管"),
            Ui.T("所有记录只保存在这台设备上。换设备、重装或清理浏览器数据前，记得先导出一份备份。", 11, Palette.Muted, lineHeight: 1.7),
            actions,
            Ui.T("备份是一个 JSON 文件，包含昵称、目标、练习记录与进阶进度；不包含任何账号信息。", 10, Palette.MutedLight, lineHeight: 1.6)),
            padding: 20, radius: 22);
    }

    private Control BuildResetConfirm()
    {
        var buttons = new FlowPanel { HorizontalSpacing = 6, VerticalSpacing = 6 };
        buttons.Children.Add(Ui.Btn("确认清空", "danger", "trash", ConfirmReset, small: true, automationId: "profile-reset-confirm"));
        buttons.Children.Add(Ui.Btn("取消", "ghost", null, CancelReset, small: true, automationId: "profile-reset-cancel"));

        return new Border
        {
            Background = Palette.Brush(Palette.SurfaceStrong),
            BorderBrush = Palette.Brush("#66AD4A3B"),
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(14),
            Padding = new Thickness(12),
            Child = Ui.VStack(8,
                Ui.HStack(6, new IconControl("info", 13, Palette.Danger, false, 2), Ui.T("确定要清空所有练习记录吗？", 11.5, Palette.Danger, FontWeight.Bold, wrap: false)),
                Ui.T("昵称、每日目标、练习记录与进阶进度都会回到初始状态，且无法撤销。建议先导出备份。", 10.5, Palette.Danger, lineHeight: 1.65),
                buttons),
        };
    }

    private void RequestReset()
    {
        RememberDraft();
        _confirmReset = true;
        Rebuild();
    }

    private void CancelReset()
    {
        _confirmReset = false;
        Rebuild();
    }

    private void ConfirmReset()
    {
        _confirmReset = false;
        _nameDraft = null;
        DiscardPendingVolume();
        _services.Store.ResetState();
        _services.Toast("学习数据已恢复到初始状态。");
        Rebuild();
    }

    private static FilePickerFileType BackupFileType() => new("Fretloom JSON 备份")
    {
        Patterns = ["*.json"],
        MimeTypes = ["application/json"],
    };

    private async Task ExportAsync()
    {
        try
        {
            FlushVolume();
            var provider = TopLevel.GetTopLevel(this)?.StorageProvider;
            if (provider is null || !provider.CanSave)
            {
                _services.Toast("当前平台不支持选择保存位置，备份没有导出。", "info");
                return;
            }

            var file = await provider.SaveFilePickerAsync(new FilePickerSaveOptions
            {
                Title = "导出 Fretloom 学习数据",
                SuggestedFileName = $"fretloom-backup-{DateTime.Now:yyyyMMdd-HHmm}.json",
                DefaultExtension = "json",
                ShowOverwritePrompt = true,
                FileTypeChoices = [BackupFileType()],
            });
            if (file is null) return; // The user closed the picker.

            var json = _services.Store.ExportState();
            await using (var stream = await file.OpenWriteAsync())
            {
                if (stream.CanSeek)
                {
                    stream.SetLength(0);
                    stream.Position = 0;
                }
                await using var writer = new StreamWriter(stream, new UTF8Encoding(false));
                await writer.WriteAsync(json);
                await writer.FlushAsync();
            }
            _services.Toast("备份已导出，可以放心换设备了。");
        }
        catch
        {
            _services.Toast("导出没有成功，请换一个保存位置再试。", "error");
        }
    }

    private async Task ImportAsync()
    {
        try
        {
            var provider = TopLevel.GetTopLevel(this)?.StorageProvider;
            if (provider is null || !provider.CanOpen)
            {
                _services.Toast("当前平台不支持选择文件，无法导入备份。", "info");
                return;
            }

            var files = await provider.OpenFilePickerAsync(new FilePickerOpenOptions
            {
                Title = "选择 Fretloom 备份文件",
                AllowMultiple = false,
                FileTypeFilter = [BackupFileType()],
            });
            if (files.Count == 0 || files[0] is null) return; // The user closed the picker.

            string text;
            await using (var stream = await files[0].OpenReadAsync())
            {
                using var reader = new StreamReader(stream, Encoding.UTF8, detectEncodingFromByteOrderMarks: true);
                text = await reader.ReadToEndAsync();
            }

            DiscardPendingVolume();
            var (ok, error) = _services.Store.ImportState(text);
            if (!ok)
            {
                _services.Toast(error ?? "导入失败，文件格式不正确。", "error");
                return;
            }

            _nameDraft = null;
            _confirmReset = false;
            _services.Toast("已从备份恢复，欢迎回来。");
            Rebuild();
        }
        catch
        {
            _services.Toast("读取备份时出了问题，请确认文件是 Fretloom 导出的 JSON。", "error");
        }
    }

    // ---------------------------------------------------------------- about

    private Control BuildAboutCard()
    {
        var platformBadges = new FlowPanel { HorizontalSpacing = 6, VerticalSpacing = 6 };
        platformBadges.Children.Add(Ui.Badge("Windows", "onDark"));
        platformBadges.Children.Add(Ui.Badge("macOS", "onDark"));
        platformBadges.Children.Add(Ui.Badge("Android", "onDark"));
        platformBadges.Children.Add(Ui.Badge("Browser", "onDark"));

        var github = Ui.Btn("打开 GitHub 仓库", "amber", "arrow-right", () => _ = OpenRepoAsync(), small: true, block: true, automationId: "profile-github");
        AutomationProperties.SetName(github, "在浏览器中打开 Fretloom 的 GitHub 仓库");

        return new Border
        {
            Background = Palette.Brush(Palette.Forest),
            CornerRadius = new CornerRadius(22),
            Padding = new Thickness(20),
            Child = Ui.VStack(11,
                Ui.Eyebrow("关于 Fretloom · ABOUT", Palette.Gold),
                Ui.Display("把琴放在手边，把练习带在身上。", 19.5, Palette.Cream),
                Ui.T("Avalonia 原生跨端 · Windows / macOS / Android / Browser", 11.5, Palette.Cream, FontWeight.SemiBold, lineHeight: 1.65),
                Ui.T("桌面端是 Windows / macOS 应用；手机端可直接安装 APK。同一套练习内容与本地数据格式，换设备时用 JSON 备份迁移。", 10.5, Palette.OnDarkMuted, lineHeight: 1.75),
                platformBadges,
                new Border { Height = 1, Background = Palette.Brush("#2EF7F2E7"), Margin = new Thickness(0, 3, 0, 3) },
                Ui.T($"版本 {AppVersion} · 本地优先，离线可用", 10, Palette.OnDarkMuted, wrap: true),
                Ui.T(RepoUrl, 10, Palette.OnDarkMuted, wrap: true),
                github),
        };
    }

    private async Task OpenRepoAsync()
    {
        try
        {
            var launcher = TopLevel.GetTopLevel(this)?.Launcher;
            if (launcher is not null && await launcher.LaunchUriAsync(new Uri(RepoUrl))) return;
            _services.Toast($"仓库地址：{RepoUrl}", "info");
        }
        catch
        {
            _services.Toast("没能打开浏览器，仓库地址已写在卡片里。", "info");
        }
    }
}
