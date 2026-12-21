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
/// 学习档案：昵称与每日目标、练习统计、近 7 天统计、历史记录、音量设置及本地 JSON 备份。
/// </summary>
public sealed class ProfilePage : UserControl
{
    private static readonly int[] GoalOptions = [5, 10, 15, 20, 30, 45, 60];

    private readonly AppServices _services;
    private readonly StackPanel _root = new() { Orientation = Orientation.Vertical, Spacing = 16 };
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

    private void Rebuild()
    {
        FlushVolume();
        var state = _services.Store.State;
        _root.Children.Clear();
        _nameBox = null;
        _volumePercent = null;

        _root.Children.Add(Ui.PageTitle(
            string.Empty,
            "学习档案",
            "练习数据仅保存在本机，支持导出与恢复 JSON 备份。"));
        _root.Children.Add(BuildPersonalCard(state));

        var main = new StackPanel { Orientation = Orientation.Vertical, Spacing = 16 };
        main.Children.Add(BuildStats(state));
        main.Children.Add(BuildWeekCard(state));
        main.Children.Add(BuildRecentCard(state));

        var side = new StackPanel { Orientation = Orientation.Vertical, Spacing = 16 };
        side.Children.Add(BuildSettingsCard(state));
        side.Children.Add(BuildDataCard());

        var split = new SplitLayout { SideWidth = 330, Gap = 16, Breakpoint = 880 };
        split.Children.Add(main);
        split.Children.Add(side);
        _root.Children.Add(split);
    }

    private Control BuildPersonalCard(AppState state)
    {
        var profile = state.Profile;
        var name = string.IsNullOrWhiteSpace(profile.Name) ? "琴友" : profile.Name.Trim();

        var avatarText = Ui.T(InitialFor(name), 18, Palette.Cream, FontWeight.SemiBold, wrap: false);
        avatarText.HorizontalAlignment = HorizontalAlignment.Center;
        var avatar = new Border
        {
            Width = 44,
            Height = 44,
            CornerRadius = new CornerRadius(8),
            Background = Palette.Brush(Palette.Forest),
            Child = avatarText,
            VerticalAlignment = VerticalAlignment.Center,
        };

        var joined = ParseDateTime(profile.CreatedAt);
        var joinedLine = joined is { } created
            ? $"创建于 {created:yyyy-MM-dd} · 第 {Math.Max(1, (DateTime.Today - created.Date).Days + 1)} 天"
            : "本地存档";

        var who = Ui.HStack(12,
            avatar,
            Ui.VStack(2,
                Ui.T(name, 17, Palette.Ink, FontWeight.SemiBold, wrap: false),
                Ui.Mono(joinedLine, 11, Palette.Muted, FontWeight.Medium)));

        var nameBox = new TextBox
        {
            Text = _nameDraft ?? name,
            PlaceholderText = "输入昵称",
            MaxLength = 20,
            HorizontalAlignment = HorizontalAlignment.Stretch,
            VerticalAlignment = VerticalAlignment.Center,
        };
        AutomationProperties.SetName(nameBox, "昵称");
        AutomationProperties.SetAutomationId(nameBox, "profile-name");
        nameBox.KeyDown += (_, e) => { if (e.Key == Key.Enter) { e.Handled = true; SaveName(); } };
        _nameBox = nameBox;

        var saveButton = Ui.Btn("保存", "primary", "check", SaveName, small: true, automationId: "profile-save-name");
        saveButton.VerticalAlignment = VerticalAlignment.Center;

        var nameRow = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto"), ColumnSpacing = 8 };
        Grid.SetColumn(nameBox, 0);
        Grid.SetColumn(saveButton, 1);
        nameRow.Children.Add(nameBox);
        nameRow.Children.Add(saveButton);

        var identity = Ui.VStack(12,
            who,
            Ui.VStack(5, Ui.T("昵称", 11, Palette.Muted, FontWeight.SemiBold, wrap: false), nameRow));

        var goal = Math.Max(1, profile.DailyGoalMin);
        var options = GoalOptions.Contains(goal) ? GoalOptions : GoalOptions.Append(goal).OrderBy(value => value).ToArray();
        var chips = new FlowPanel { HorizontalSpacing = 5, VerticalSpacing = 5 };
        foreach (var option in options)
        {
            var selected = option == goal;
            var chip = Ui.Btn($"{option} 分", selected ? "amber" : "secondary", null, () => SelectGoal(option), small: true, automationId: $"profile-goal-{option}");
            chips.Children.Add(chip);
        }

        var todaySeconds = DateHelpers.TotalSecondsOn(state.Sessions, DateHelpers.ToDateKey());
        var goalSeconds = goal * 60.0;
        var todayRatio = goalSeconds <= 0 ? 0 : Math.Clamp(todaySeconds / goalSeconds, 0, 1);
        var reached = todaySeconds >= goalSeconds;

        var todayBlock = Ui.VStack(6,
            RowBetween(
                Ui.T("今日进度", 11, Palette.Muted, FontWeight.SemiBold, wrap: false),
                Ui.Mono($"{DateHelpers.MinutesLabel(todaySeconds)} / {goal} min", 11, Palette.Ink, FontWeight.SemiBold)),
            new LineProgress(todayRatio, reached ? Palette.Success : Palette.Amber, Palette.PaperDeep, 5));

        var goalColumn = Ui.VStack(10,
            RowBetween(
                Ui.T("每日目标", 11, Palette.Muted, FontWeight.SemiBold, wrap: false),
                Ui.Mono($"{goal} min / 天", 11, Palette.AmberDeep, FontWeight.SemiBold)),
            chips,
            Ui.Divider(2, 2),
            todayBlock);

        var grid = new AdaptiveGrid { MinItemWidth = 300, MaxColumns = 2, ColumnSpacing = 28, RowSpacing = 18 };
        grid.Children.Add(identity);
        grid.Children.Add(goalColumn);
        return Ui.Card(grid, padding: 18, radius: 10);
    }

    private void SaveName()
    {
        var value = (_nameBox?.Text ?? string.Empty).Trim();
        if (value.Length == 0) { _services.Toast("昵称不能为空。", "error"); return; }
        if (value.Length > 20) value = value[..20];
        _nameDraft = null;
        _confirmReset = false;
        _services.Store.UpdateProfile(name: value);
        _services.Toast("昵称已保存");
        Rebuild();
    }

    private void SelectGoal(int minutes)
    {
        RememberDraft();
        _confirmReset = false;
        _services.Store.UpdateProfile(dailyGoalMin: minutes);
        _services.Toast($"每日目标已设为 {minutes} 分钟");
        Rebuild();
    }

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

    private Control BuildStats(AppState state)
    {
        var sessions = state.Sessions;
        var totalSeconds = DateHelpers.TotalSeconds(sessions);
        var totalMinutesText = totalSeconds <= 0 ? "0" : totalSeconds < 60 ? "<1" : ((int)Math.Round(totalSeconds / 60.0)).ToString("N0", CultureInfo.InvariantCulture);
        var streak = DateHelpers.CalculateStreak(sessions);
        var bestStreak = DateHelpers.CalculateBestStreak(sessions);
        var completions = state.ExerciseProgress.Values.Sum(entry => Math.Max(0, entry.Completions));
        var exercisesTouched = state.ExerciseProgress.Count;

        var atlas = state.AtlasProgress;
        var atlasAccuracy = atlas.TotalQuestions > 0 ? ((int)Math.Round(atlas.TotalCorrect * 100.0 / atlas.TotalQuestions)).ToString(CultureInfo.InvariantCulture) : "—";
        var ear = state.EarProgress;
        var earAccuracy = ear.TotalQuestions > 0 ? ((int)Math.Round(ear.TotalCorrect * 100.0 / ear.TotalQuestions)).ToString(CultureInfo.InvariantCulture) : "—";

        var grid = new AdaptiveGrid { MinItemWidth = 148, MaxColumns = 3, ColumnSpacing = 10, RowSpacing = 10 };
        grid.Children.Add(StatCard("累计练习", totalMinutesText, "分钟", sessions.Count == 0 ? "暂无记录" : $"共 {sessions.Count} 次"));
        grid.Children.Add(StatCard("连续打卡", streak.ToString(CultureInfo.InvariantCulture), "天", bestStreak > 0 ? $"最长 {bestStreak} 天" : "未开始"));
        grid.Children.Add(StatCard("完成练习", completions.ToString(CultureInfo.InvariantCulture), "次", exercisesTouched == 0 ? "暂无记录" : $"覆盖 {exercisesTouched} 首"));
        grid.Children.Add(StatCard("寻音正确率", atlasAccuracy, atlas.TotalQuestions > 0 ? "%" : "", atlas.TotalQuestions > 0 ? $"{atlas.TotalQuestions} 题 · 最佳 {atlas.BestScore}" : "未测试"));
        grid.Children.Add(StatCard("耳力正确率", earAccuracy, ear.TotalQuestions > 0 ? "%" : "", ear.TotalQuestions > 0 ? $"{ear.TotalQuestions} 题 · {ear.Rounds} 轮" : "未测试"));
        grid.Children.Add(StatCard("历史最长", bestStreak.ToString(CultureInfo.InvariantCulture), "天", "连续练习纪录"));

        return Ui.VStack(10, Ui.T("统计概览", 15, Palette.Ink, FontWeight.SemiBold), grid);
    }

    private static Control StatCard(string label, string value, string unit, string sub)
    {
        var valueRow = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 4 };
        valueRow.Children.Add(Ui.Mono(value, 22, Palette.Ink, FontWeight.Bold, lineHeight: 1.0));
        if (unit.Length > 0)
        {
            var unitText = Ui.T(unit, 11, Palette.Muted, FontWeight.Medium, wrap: false);
            unitText.VerticalAlignment = VerticalAlignment.Bottom;
            unitText.Margin = new Thickness(0, 0, 0, 2);
            valueRow.Children.Add(unitText);
        }

        return Ui.Card(Ui.VStack(5,
            Ui.T(label, 11, Palette.Muted, FontWeight.Medium, wrap: false),
            valueRow,
            Ui.T(sub, 10.5, Palette.MutedLight, wrap: false)), padding: 13, radius: 10);
    }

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

        var left = Ui.VStack(2,
            Ui.T("最近 7 天", 15, Palette.Ink, FontWeight.SemiBold, wrap: false),
            Ui.Mono($"{days[0].Date:MM/dd} – {days[6].Date:MM/dd}", 10.5, Palette.Muted, FontWeight.Medium));

        var right = Ui.VStack(1,
            Ui.Mono($"{weekMinutes} 分钟", 16, Palette.Ink, FontWeight.Bold, alignment: TextAlignment.Right),
            Ui.T($"达标 {hitDays}/7 天 · 日均 {avgMinutes}m", 10.5, Palette.Muted, alignment: TextAlignment.Right));
        right.HorizontalAlignment = HorizontalAlignment.Right;

        var header = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto"), ColumnSpacing = 12 };
        header.Children.Add(left);
        Grid.SetColumn(right, 1);
        header.Children.Add(right);

        var chart = new WeekChartControl
        {
            Bars = bars,
            GoalSeconds = goalSeconds,
            ChartHeight = 136,
            Height = 160,
            HorizontalAlignment = HorizontalAlignment.Stretch,
        };

        return Ui.Card(Ui.VStack(10, header, chart), padding: 16, radius: 10);
    }

    private Control BuildRecentCard(AppState state)
    {
        var ordered = state.Sessions.OrderByDescending(SessionTime).Take(8).ToList();
        var total = state.Sessions.Count;

        var header = RowBetween(
            Ui.T("练习记录", 15, Palette.Ink, FontWeight.SemiBold, wrap: false),
            Ui.Mono(total > 0 ? $"共 {total} 条" : "0 条", 11, Palette.Muted, FontWeight.Medium));

        Control body;
        if (ordered.Count == 0)
        {
            body = Ui.VStack(8,
                Ui.T("暂无练习记录。", 12, Palette.Muted),
                Ui.Btn("前往今日练习", "secondary", "arrow-right", () => _services.Navigate("/"), small: true, automationId: "profile-empty-start"));
        }
        else
        {
            var list = new StackPanel { Orientation = Orientation.Vertical, Spacing = 0 };
            for (var index = 0; index < ordered.Count; index++)
            {
                if (index > 0) list.Children.Add(Ui.Divider(0, 0));
                list.Children.Add(BuildSessionRow(ordered[index]));
            }
            body = list;
        }

        return Ui.Card(Ui.VStack(10, header, Ui.Divider(0, 0), body), padding: 16, radius: 10);
    }

    private static Control BuildSessionRow(PracticeSession session)
    {
        var titleText = string.IsNullOrWhiteSpace(session.Title) ? "练习记录" : session.Title.Trim();
        var title = Ui.T(titleText, 12.5, Palette.Ink, FontWeight.SemiBold, wrap: false);
        title.TextTrimming = TextTrimming.CharacterEllipsis;

        var date = SessionTime(session);
        var metaParts = new List<string> { DateHelpers.FriendlyDate(date) };
        if (!string.IsNullOrWhiteSpace(session.Detail)) metaParts.Add(session.Detail.Trim());
        var meta = Ui.T(string.Join(" · ", metaParts), 11, Palette.Muted, wrap: false);
        meta.TextTrimming = TextTrimming.CharacterEllipsis;

        var minutes = Ui.Mono($"{DateHelpers.MinutesLabel(session.Seconds)} min", 12, Palette.InkSoft, FontWeight.SemiBold);
        minutes.VerticalAlignment = VerticalAlignment.Center;

        var grid = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto"), ColumnSpacing = 12 };
        grid.Children.Add(Ui.VStack(1, title, meta));
        Grid.SetColumn(minutes, 1);
        grid.Children.Add(minutes);

        return new Border { Padding = new Thickness(0, 9), Child = grid };
    }

    private static DateTime SessionTime(PracticeSession session)
    {
        var parsed = ParseDateTime(session.CreatedAt);
        if (parsed is { } value) return value;
        return DateHelpers.FromDateKey(session.Date ?? string.Empty);
    }

    private Control BuildSettingsCard(AppState state)
    {
        var percent = (int)Math.Round(Math.Clamp(state.Settings.Volume, 0, 1) * 100);
        _volumePercent = Ui.Mono($"{percent}%", 12, Palette.Ink, FontWeight.SemiBold);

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

        return Ui.Card(Ui.VStack(10,
            Ui.T("音频输出", 15, Palette.Ink, FontWeight.SemiBold),
            Ui.Divider(),
            RowBetween(Ui.T("主音量", 12, Palette.InkSoft, FontWeight.Medium, wrap: false), _volumePercent),
            slider,
            Ui.T("本地实时合成音频，应用于指板试听、示范与节拍器。", 11, Palette.Muted, lineHeight: 1.55)),
            padding: 16, radius: 10);
    }

    private void OnVolumeChanged(object? sender, RangeBaseValueChangedEventArgs e)
    {
        var percent = Math.Clamp((int)Math.Round(e.NewValue), 0, 100);
        if (_volumePercent is not null) _volumePercent.Text = $"{percent}%";
        _pendingVolume = percent / 100.0;
        _volumeTimer.Stop();
        _volumeTimer.Start();
    }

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

    private Control BuildDataCard()
    {
        var actions = new StackPanel { Orientation = Orientation.Vertical, Spacing = 8 };
        actions.Children.Add(Ui.Btn("导出 JSON 备份", "primary", "download", () => _ = ExportAsync(), block: true, automationId: "profile-export"));
        actions.Children.Add(Ui.Btn("从 JSON 恢复", "secondary", "upload", () => _ = ImportAsync(), block: true, automationId: "profile-import"));
        actions.Children.Add(Ui.Divider(3, 1));
        if (_confirmReset) actions.Children.Add(BuildResetConfirm());
        else actions.Children.Add(Ui.Btn("重置全部数据", "danger", "trash", RequestReset, block: true, automationId: "profile-reset"));

        return Ui.Card(Ui.VStack(10,
            Ui.T("数据备份", 15, Palette.Ink, FontWeight.SemiBold),
            Ui.T("数据保存于本机，包含昵称、目标、练习记录与进阶进度。", 11.5, Palette.Muted, lineHeight: 1.55),
            actions),
            padding: 16, radius: 10);
    }

    private Control BuildResetConfirm()
    {
        var buttons = new FlowPanel { HorizontalSpacing = 6, VerticalSpacing = 6 };
        buttons.Children.Add(Ui.Btn("确认清空", "danger", "trash", ConfirmReset, small: true, automationId: "profile-reset-confirm"));
        buttons.Children.Add(Ui.Btn("取消", "ghost", null, CancelReset, small: true, automationId: "profile-reset-cancel"));

        return new Border
        {
            Background = Palette.Brush(Palette.PaperSoft),
            BorderBrush = Palette.Brush("#55C13B2E"),
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(8),
            Padding = new Thickness(11),
            Child = Ui.VStack(7,
                Ui.T("确认清空全部本地练习记录？", 12, Palette.Danger, FontWeight.SemiBold),
                Ui.T("此操作不可撤销，建议先导出备份。", 11, Palette.Muted),
                buttons),
        };
    }

    private void RequestReset() { RememberDraft(); _confirmReset = true; Rebuild(); }
    private void CancelReset() { _confirmReset = false; Rebuild(); }

    private void ConfirmReset()
    {
        _confirmReset = false;
        _nameDraft = null;
        DiscardPendingVolume();
        _services.Store.ResetState();
        _services.Toast("数据已重置");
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
            if (provider is null || !provider.CanSave) { _services.Toast("当前平台不支持保存文件", "info"); return; }

            var file = await provider.SaveFilePickerAsync(new FilePickerSaveOptions
            {
                Title = "导出 Fretloom 学习数据",
                SuggestedFileName = $"fretloom-backup-{DateTime.Now:yyyyMMdd-HHmm}.json",
                DefaultExtension = "json",
                ShowOverwritePrompt = true,
                FileTypeChoices = [BackupFileType()],
            });
            if (file is null) return;

            var json = _services.Store.ExportState();
            await using (var stream = await file.OpenWriteAsync())
            {
                if (stream.CanSeek) { stream.SetLength(0); stream.Position = 0; }
                await using var writer = new StreamWriter(stream, new UTF8Encoding(false));
                await writer.WriteAsync(json);
                await writer.FlushAsync();
            }
            _services.Toast("备份已导出");
        }
        catch
        {
            _services.Toast("导出失败，请重试", "error");
        }
    }

    private async Task ImportAsync()
    {
        try
        {
            var provider = TopLevel.GetTopLevel(this)?.StorageProvider;
            if (provider is null || !provider.CanOpen) { _services.Toast("当前平台不支持选择文件", "info"); return; }

            var files = await provider.OpenFilePickerAsync(new FilePickerOpenOptions
            {
                Title = "选择 Fretloom 备份文件",
                AllowMultiple = false,
                FileTypeFilter = [BackupFileType()],
            });
            if (files.Count == 0 || files[0] is null) return;

            string text;
            await using (var stream = await files[0].OpenReadAsync())
            {
                using var reader = new StreamReader(stream, Encoding.UTF8, detectEncodingFromByteOrderMarks: true);
                text = await reader.ReadToEndAsync();
            }

            DiscardPendingVolume();
            var (ok, error) = _services.Store.ImportState(text);
            if (!ok) { _services.Toast(error ?? "文件格式无效", "error"); return; }

            _nameDraft = null;
            _confirmReset = false;
            _services.Toast("备份已恢复");
            Rebuild();
        }
        catch
        {
            _services.Toast("读取备份失败", "error");
        }
    }
}
