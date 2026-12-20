using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Threading;
using Fretloom.Controls;
using Fretloom.Core;
using Fretloom.Core.Data;
using Fretloom.Core.State;
using Fretloom.Services;

namespace Fretloom.Views.Pages;

public sealed class PracticePage : UserControl
{
    private readonly AppServices _services;
    private readonly Exercise _exercise;
    private readonly PracticePlayback _playback;
    private readonly PracticeConfig _config;
    private readonly StackPanel _root = new() { Spacing = 13 };
    private readonly DispatcherTimer _tempoDebounce = new() { Interval = TimeSpan.FromMilliseconds(180) };
    private TopLevel? _topLevel;

    private TabViewControl _tabView = null!;
    private ScrollViewer _tabScroll = null!;
    private FocusFretboardControl _focusBoard = null!;
    private ContentControl _transportHost = new();
    private ContentControl _nowNotesHost = new();
    private ContentControl _progressHost = new();
    private ContentControl _resultHost = new();
    private TextBlock _stateText = null!;
    private TextBlock _tabFootState = null!;
    private TextBlock _positionText = null!;
    private TextBlock _subText = null!;
    private TextBlock _spotlightChordText = null!;
    private TextBlock _spotlightBpmText = null!;
    private TextBlock _spotlightMetaChord = null!;
    private TextBlock _spotlightMetaBpm = null!;
    private TextBlock _footChordText = null!;
    private TextBlock? _bpmText;
    private Slider? _tempoSlider;
    private bool _buildingTransport;
    private bool _buildingPage;
    private int _tempoDraft;
    private PracticeStatus _lastStatus = PracticeStatus.Idle;
    private double _lastActiveBeat = -999;
    private int _lastScrolledBar = -1;
    private int _lastBar = -1;
    private PracticeFinishInfo? _lastResult;

    public PracticePage(AppServices services, string exerciseId)
    {
        _services = services;
        _exercise = ExerciseLibrary.Get(exerciseId) ?? ExerciseLibrary.All[0];
        _config = new PracticeConfig
        {
            Tempo = _exercise.Bpm,
            Speed = 1,
            Mode = "guide",
            CountIn = true,
            Metronome = true,
            Backing = _exercise.Chords is { Count: > 0 },
            Loop = false,
            LoopStartBar = 1,
            LoopEndBar = Math.Min(2, _exercise.Bars),
        };
        _tempoDraft = _config.Tempo;
        _playback = new PracticePlayback(_exercise, services.Synth, _config, () => services.State.Settings.Volume);
        _playback.Updated += OnPlaybackUpdated;
        _playback.Finished += OnPlaybackFinished;
        _tempoDebounce.Tick += (_, _) =>
        {
            _tempoDebounce.Stop();
            ApplyTempo();
        };
        _services.Store.SetLastExercise(_exercise.Id);
        Content = _root;
        BuildPage();
        ApplySnapshot(_playback.Snapshot, true);
    }

    protected override void OnAttachedToVisualTree(Avalonia.VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        _topLevel = TopLevel.GetTopLevel(this);
        if (_topLevel is not null) _topLevel.KeyDown += OnTopLevelKeyDown;
    }

    protected override void OnDetachedFromVisualTree(Avalonia.VisualTreeAttachmentEventArgs e)
    {
        base.OnDetachedFromVisualTree(e);
        if (_topLevel is not null) _topLevel.KeyDown -= OnTopLevelKeyDown;
        _topLevel = null;
        _tempoDebounce.Stop();
        _playback.Updated -= OnPlaybackUpdated;
        _playback.Finished -= OnPlaybackFinished;
        _playback.Dispose();
    }

    private void OnTopLevelKeyDown(object? sender, KeyEventArgs e)
    {
        if (e.Key != Key.Space || e.Handled) return;
        var focused = _topLevel?.FocusManager?.GetFocusedElement();
        if (focused is TextBox or ComboBox or Slider or Button or CheckBox) return;
        e.Handled = true;
        _playback.Toggle();
    }

    private void BuildPage()
    {
        _buildingPage = true;
        _root.Children.Clear();
        var exercise = _exercise;
        var next = ExerciseLibrary.All[(ExerciseLibrary.All.ToList().FindIndex(item => item.Id == exercise.Id) + 1) % ExerciseLibrary.All.Count];

        var top = new Grid { ColumnDefinitions = new ColumnDefinitions("Auto,*,Auto"), ColumnSpacing = 10 };
        var back = Ui.Btn("练习曲库", "ghost", "chevron-left", () => _services.Navigate("/library"), small: true);
        top.Children.Add(back);
        var crumb = Ui.T($"{ExerciseLibrary.CategoryLabels[exercise.Category]} / {exercise.Title}", 10, Palette.Muted, FontWeight.SemiBold, wrap: false);
        crumb.VerticalAlignment = VerticalAlignment.Center;
        Grid.SetColumn(crumb, 1);
        top.Children.Add(crumb);
        var nextBtn = Ui.Btn($"下一首：{next.Title}", "ghost", "arrow-right", () => _services.Navigate($"/practice/{next.Id}"), small: true);
        Grid.SetColumn(nextBtn, 2);
        top.Children.Add(nextBtn);
        _root.Children.Add(top);

        var titleRow = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto"), ColumnSpacing = 16 };
        var titleCopy = new StackPanel { Spacing = 6 };
        titleCopy.Children.Add(Ui.Eyebrow($"{ExerciseLibrary.CategoryLabels[exercise.Category]} · {ExerciseLibrary.LevelLabels[exercise.Level]} · 跟练工坊"));
        var titleLine = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 12 };
        titleLine.Children.Add(Ui.Display(exercise.Title, 48, lineHeight: 51));
        var subtitle = Ui.T(exercise.Subtitle, 13, Palette.Muted, FontWeight.SemiBold, wrap: false);
        subtitle.VerticalAlignment = VerticalAlignment.Bottom;
        subtitle.Margin = new Thickness(0, 0, 0, 7);
        titleLine.Children.Add(subtitle);
        titleCopy.Children.Add(titleLine);
        titleCopy.Children.Add(Ui.T(exercise.Description, 11.5, Palette.Muted, lineHeight: 1.75, maxWidth: 730));
        var tags = new FlowPanel { HorizontalSpacing = 6, VerticalSpacing = 6, Margin = new Thickness(0, 4, 0, 0) };
        tags.Children.Add(Ui.Badge(ExerciseLibrary.LevelLabels[exercise.Level], "amber"));
        tags.Children.Add(Ui.Badge(MusicTheory.ScaleLabel(exercise.RootPc, exercise.ScaleId), "outline"));
        tags.Children.Add(Ui.Badge(MusicTheory.Tunings[exercise.Tuning].Name, "outline"));
        tags.Children.Add(Ui.BadgeWithIcon($"{exercise.Bpm} BPM", "metronome", "outline"));
        tags.Children.Add(Ui.BadgeWithIcon($"{exercise.Bars} 小节 · {exercise.BeatsPerBar}/4", "music", "outline"));
        tags.Children.Add(Ui.BadgeWithIcon($"约 {exercise.DurationMin} 分钟", "clock", "outline"));
        titleCopy.Children.Add(tags);
        titleRow.Children.Add(titleCopy);
        var mark = new Border
        {
            Width = 124, Height = 124, CornerRadius = new CornerRadius(62), Background = Palette.Brush(Palette.Amber),
            Child = Ui.VStack(2, Ui.Display(exercise.Title, 32, Palette.Forest, lineHeight: 36, alignment: TextAlignment.Center), Ui.T(ExerciseLibrary.CategoryLabels[exercise.Category], 8.5, Palette.Forest, FontWeight.Bold, wrap: false, alignment: TextAlignment.Center), Ui.T($"Lv.{exercise.Level} · {exercise.Bpm} BPM", 8, Palette.Forest, FontWeight.Bold, wrap: false, alignment: TextAlignment.Center)),
            VerticalAlignment = VerticalAlignment.Center, HorizontalAlignment = HorizontalAlignment.Center,
        };
        Grid.SetColumn(mark, 1);
        titleRow.Children.Add(mark);
        _root.Children.Add(titleRow);

        if (exercise.Tuning != TuningId.Standard)
        {
            var tuning = MusicTheory.Tunings[exercise.Tuning];
            var warning = new Grid { ColumnDefinitions = new ColumnDefinitions("Auto,*,Auto"), ColumnSpacing = 10 };
            warning.Children.Add(new IconControl("info", 16, Palette.AmberDeep));
            var text = Ui.VStack(1, Ui.T($"请先把琴调成 {tuning.Name}（{tuning.English}）", 11, Palette.AmberInk, FontWeight.Bold), Ui.T(tuning.Description, 10, Palette.AmberInk, lineHeight: 1.55));
            Grid.SetColumn(text, 1);
            warning.Children.Add(text);
            var go = Ui.Btn("去指板核对音名", "secondary", "arrow-right", () => _services.Navigate("/atlas"), small: true);
            Grid.SetColumn(go, 2);
            go.VerticalAlignment = VerticalAlignment.Center;
            warning.Children.Add(go);
            _root.Children.Add(new Border { Background = Palette.Brush(Palette.AmberSoft), BorderBrush = Palette.Brush("#40C56D2F"), BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(16), Padding = new Thickness(12), Child = warning });
        }

        // Main tab card.
        _tabView = new TabViewControl { Exercise = exercise, CurrentBeat = 0, ShowPlayhead = false };
        _tabScroll = new ScrollViewer { Content = _tabView, HorizontalScrollBarVisibility = ScrollBarVisibility.Auto, VerticalScrollBarVisibility = ScrollBarVisibility.Disabled };
        var tabHead = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto"), ColumnSpacing = 10, Margin = new Thickness(14, 10, 14, 6) };
        var headLeft = new FlowPanel { HorizontalSpacing = 7, VerticalSpacing = 4 };
        headLeft.Children.Add(Ui.T("TAB · 六线谱", 9.5, Palette.InkSoft, FontWeight.Bold, wrap: false, letterSpacing: 1.1));
        headLeft.Children.Add(Ui.Badge($"{exercise.BeatsPerBar}/4", "outline"));
        tabHead.Children.Add(headLeft);
        var legend = Ui.T("1 弦在上 · 数字 = 品位 · 0 = 空弦 · 〈12〉= 泛音", 9, Palette.Muted, wrap: false);
        legend.VerticalAlignment = VerticalAlignment.Center;
        Grid.SetColumn(legend, 1);
        tabHead.Children.Add(legend);
        var tabFoot = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto"), ColumnSpacing = 8, Margin = new Thickness(14, 7, 14, 9) };
        var liveDot = new Border { Width = 6, Height = 6, CornerRadius = new CornerRadius(3), Background = Palette.Brush(Palette.Amber), VerticalAlignment = VerticalAlignment.Center };
        var footLeft = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 6 };
        footLeft.Children.Add(liveDot);
        var footState = Ui.T("按空格或播放键开始", 10, Palette.Muted, wrap: false);
        _tabFootState = footState;
        footLeft.Children.Add(footState);
        tabFoot.Children.Add(footLeft);
        _footChordText = Ui.T("当前和弦 —", 10, Palette.Muted, FontWeight.SemiBold, wrap: false);
        Grid.SetColumn(_footChordText, 1);
        _footChordText.VerticalAlignment = VerticalAlignment.Center;
        tabFoot.Children.Add(_footChordText);
        var tabCard = new Border
        {
            Background = Palette.Brush(Palette.Surface),
            BorderBrush = Palette.Brush(Palette.Line),
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(22),
            ClipToBounds = true,
            Child = Ui.VStack(0, tabHead, _tabScroll, Ui.Divider(0, 0), tabFoot),
        };
        _resultHost = new ContentControl { IsVisible = false };
        _transportHost = new ContentControl { Content = BuildTransport() };

        var main = new StackPanel { Spacing = 12 };
        main.Children.Add(tabCard);
        main.Children.Add(_resultHost);
        main.Children.Add(_transportHost);

        // Aside: spotlight + guide + progress.
        _focusBoard = new FocusFretboardControl { Exercise = exercise, ActiveNotes = Array.Empty<ExerciseNote>() };
        _nowNotesHost = new ContentControl { Content = BuildNowNotes(Array.Empty<ExerciseNote>()) };
        _spotlightBpmText = Ui.T($"{_exercise.Bpm} BPM", 10.5, Palette.Ink, FontWeight.Bold, wrap: false);
        _spotlightChordText = Ui.T("—", 10.5, Palette.Ink, FontWeight.Bold, wrap: false);
        _spotlightMetaChord = _spotlightChordText;
        _spotlightMetaBpm = _spotlightBpmText;
        var spotlightHead = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto"), ColumnSpacing = 8 };
        spotlightHead.Children.Add(Ui.VStack(3, Ui.Eyebrow("Right Here"), Ui.Display("此刻，手指放这里", 21, lineHeight: 25)));
        var barChip = Ui.Badge("第 1 小节", "amber");
        Grid.SetColumn(barChip, 1);
        barChip.VerticalAlignment = VerticalAlignment.Top;
        spotlightHead.Children.Add(barChip);
        var meta = new Grid { ColumnDefinitions = new ColumnDefinitions("*,*,*"), ColumnSpacing = 6, Margin = new Thickness(0, 10, 0, 0) };
        var metaChord = MetaCell("当前和弦", _spotlightMetaChord);
        var metaBpm = MetaCell("当前速度", _spotlightMetaBpm);
        var metaMeter = MetaCell("拍号", Ui.T($"{exercise.BeatsPerBar}/4", 10.5, Palette.Ink, FontWeight.Bold, wrap: false));
        Grid.SetColumn(metaChord, 0);
        Grid.SetColumn(metaBpm, 1);
        Grid.SetColumn(metaMeter, 2);
        meta.Children.Add(metaChord);
        meta.Children.Add(metaBpm);
        meta.Children.Add(metaMeter);
        var spotlight = Ui.Card(Ui.VStack(9, spotlightHead, _focusBoard, _nowNotesHost, meta), padding: 15, radius: 22);

        var guide = BuildGuideCard();
        _progressHost.Content = BuildProgressCard();
        var aside = new StackPanel { Spacing = 12 };
        aside.Children.Add(spotlight);
        aside.Children.Add(guide);
        aside.Children.Add(_progressHost);

        _root.Children.Add(new SplitLayout { SideWidth = 318, Gap = 16, Breakpoint = 1000, Children = { main, aside } });
        _buildingPage = false;
    }

    private static Control MetaCell(string label, Control value) =>
        Ui.VStack(2, Ui.T(label, 8, Palette.MutedLight, FontWeight.Bold, wrap: false, letterSpacing: 0.5), value);

    private Control BuildGuideCard()
    {
        var goals = new StackPanel { Spacing = 6 };
        foreach (var goal in _exercise.Goals)
        {
            var icon = new Border { Width = 19, Height = 19, CornerRadius = new CornerRadius(10), Background = Palette.Brush(Palette.Sage), Child = new IconControl("target", 11, Palette.SageDeep), VerticalAlignment = VerticalAlignment.Top };
            goals.Children.Add(Ui.HStack(7, icon, Ui.T(goal, 10.5, Palette.InkSoft, lineHeight: 1.6)));
        }
        var steps = new StackPanel { Spacing = 6 };
        for (var index = 0; index < _exercise.Steps.Length; index += 1)
        {
            var number = Ui.T($"0{index + 1}", 9.5, Palette.AmberDeep, FontWeight.SemiBold, display: true, wrap: false);
            number.VerticalAlignment = VerticalAlignment.Top;
            steps.Children.Add(Ui.HStack(7, number, Ui.T(_exercise.Steps[index], 10.5, Palette.InkSoft, lineHeight: 1.6)));
        }
        var tips = new StackPanel { Spacing = 6 };
        foreach (var tip in _exercise.Tips)
        {
            var icon = new IconControl("sparkles", 12, Palette.AmberDeep);
            icon.VerticalAlignment = VerticalAlignment.Top;
            icon.Margin = new Thickness(0, 2, 0, 0);
            tips.Children.Add(Ui.HStack(7, icon, Ui.T(tip, 10.5, Palette.Muted, lineHeight: 1.65)));
        }
        return Ui.Card(Ui.VStack(10,
            Ui.VStack(3, Ui.Eyebrow("Practice Notes"), Ui.Display("这一首，练什么", 21, lineHeight: 25)),
            Ui.Divider(2, 2), Ui.T("练习目标", 9, Palette.Muted, FontWeight.Bold, wrap: false, letterSpacing: 0.5), goals,
            Ui.Divider(2, 2), Ui.T("分步练习", 9, Palette.Muted, FontWeight.Bold, wrap: false, letterSpacing: 0.5), steps,
            Ui.Divider(2, 2), Ui.T("指弹笔记", 9, Palette.Muted, FontWeight.Bold, wrap: false, letterSpacing: 0.5), tips), padding: 17, radius: 22);
    }

    private Control BuildProgressCard()
    {
        var progress = _services.State.ExerciseProgress.GetValueOrDefault(_exercise.Id);
        var content = new StackPanel { Spacing = 9 };
        content.Children.Add(Ui.VStack(3, Ui.Eyebrow("Your Progress"), Ui.Display("你的练习记录", 21, lineHeight: 25)));
        if (progress is null)
        {
            content.Children.Add(Ui.T("还没有记录。完整弹完一遍，或点「完成并记录」，这里就会留下你的最佳速度。", 10.5, Palette.Muted, lineHeight: 1.65));
        }
        else
        {
            var stats = new AdaptiveGrid { MinItemWidth = 86, MaxColumns = 3, ColumnSpacing = 6, RowSpacing = 6 };
            stats.Children.Add(ProgressStat("完成次数", progress.Completions.ToString()));
            stats.Children.Add(ProgressStat("最佳速度", $"{progress.BestBpm} BPM"));
            stats.Children.Add(ProgressStat("最近练习", DateTime.TryParse(progress.LastPracticedAt, out var date) ? $"{date.Month}/{date.Day}" : "—"));
            content.Children.Add(stats);
        }
        content.Children.Add(Ui.Divider(2, 1));
        content.Children.Add(Ui.HStack(6, new IconControl("headphones", 13, Palette.AmberDeep), Ui.T("先听见，再弹对。慢速跟弹三遍，比快速掠过十遍更有用。", 9.5, Palette.Muted, lineHeight: 1.6)));
        return Ui.Card(content, padding: 16, radius: 22);
    }

    private static Control ProgressStat(string label, string value) =>
        Ui.Card(Ui.VStack(2, Ui.T(label, 8, Palette.Muted, FontWeight.Bold, wrap: false), Ui.Display(value, 16, lineHeight: 19)), padding: 8, radius: 11, background: Palette.SurfaceStrong);

    private Control BuildNowNotes(IReadOnlyList<ExerciseNote> activeNotes)
    {
        if (_playback.Snapshot.Status == PracticeStatus.CountIn)
            return Ui.T("预备拍中，听清节拍再落指。", 10.5, Palette.Muted, lineHeight: 1.6);
        if (activeNotes.Count == 0)
            return Ui.T("按下播放，这里会亮起当前音符的位置。", 10.5, Palette.Muted, lineHeight: 1.6);
        var flow = new FlowPanel { HorizontalSpacing = 7, VerticalSpacing = 7 };
        foreach (var note in activeNotes)
        {
            var fretCircle = new Border
            {
                Width = 29, Height = 29, CornerRadius = new CornerRadius(15), Background = Palette.Brush(Palette.Amber),
                Child = Ui.T(note.Fret.ToString(), 14, Palette.Forest, FontWeight.Medium, display: true, wrap: false),
                VerticalAlignment = VerticalAlignment.Center,
            };
            var copy = Ui.VStack(0, Ui.T($"{note.String} 弦 · {(note.Fret == 0 ? "空弦" : $"{note.Fret} 品")}", 10, Palette.Ink, FontWeight.Bold, wrap: false), Ui.T(NoteHint(note) ?? "按谱面节奏拨响", 8.5, Palette.Muted, wrap: false));
            var card = new Border { Background = Palette.Brush(Palette.SurfaceStrong), BorderBrush = Palette.Brush(Palette.Line), BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(12), Padding = new Thickness(5, 5, 10, 5), Child = Ui.HStack(7, fretCircle, copy) };
            flow.Children.Add(card);
        }
        return flow;
    }

    private static string? NoteHint(ExerciseNote note)
    {
        if (note.Technique == Technique.Harmonic) return "自然泛音 · 轻触 12 品";
        if (note.Right is { } right)
        {
            var hand = right switch { RightHand.P => "拇指", RightHand.I => "食指", RightHand.M => "中指", RightHand.A => "无名指", _ => "" };
            return $"右手 · {hand}";
        }
        if (note.Finger is { } finger)
        {
            var name = finger switch { 1 => "食指", 2 => "中指", 3 => "无名指", 4 => "小指", _ => "" };
            return $"左手 · {name}";
        }
        return null;
    }

    private Control BuildTransport()
    {
        _buildingTransport = true;
        var config = _config;
        var status = _playback.Snapshot.Status;
        var top = new FlowPanel { HorizontalSpacing = 8, VerticalSpacing = 7 };
        top.Children.Add(Ui.Btn("听示范", config.Mode == "guide" ? "primary" : "secondary", "volume", () => { _config.Mode = "guide"; _playback.SetConfig(_config); RefreshTransport(); }, small: true, automationId: "practice-mode-guide"));
        top.Children.Add(Ui.Btn("跟弹", config.Mode == "follow" ? "primary" : "secondary", "guitar", () => { _config.Mode = "follow"; _playback.SetConfig(_config); RefreshTransport(); }, small: true, automationId: "practice-mode-follow"));
        top.Children.Add(Toggle("预备拍", config.CountIn, value => { _config.CountIn = value; _playback.SetConfig(_config); RefreshTransport(); }, "practice-countin"));
        top.Children.Add(Toggle("节拍器", config.Mode == "follow" || config.Metronome, value => { _config.Metronome = value; _playback.SetConfig(_config); RefreshTransport(); }, "practice-metronome", config.Mode == "follow"));
        top.Children.Add(Toggle("伴奏", config.Backing, value => { _config.Backing = value; _playback.SetConfig(_config); RefreshTransport(); }, "practice-backing", _exercise.Chords is not { Count: > 0 }));
        var modeNote = Ui.T(config.Mode == "guide" ? "听示范：吉他音色会完整弹出每个音，跟着高亮的位置一起弹。" : "跟弹：只保留节拍与伴奏，轮到你演奏。建议先听一遍示范，再切到这里。", 9.5, Palette.Muted, lineHeight: 1.55);

        _stateText = Ui.T("准备开始", 9, Palette.AmberDeep, FontWeight.Bold, wrap: false, letterSpacing: 0.7);
        _positionText = Ui.Display("第 1 小节 · 第 1 拍", 20, lineHeight: 24);
        _subText = Ui.T("听示范 · 72 BPM · 0:00", 9.5, Palette.Muted, FontWeight.SemiBold, wrap: false);
        var posCopy = Ui.VStack(1, _stateText, _positionText, _subText);
        var buttons = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 7, VerticalAlignment = VerticalAlignment.Center };
        buttons.Children.Add(Ui.IconBtn("rotate", HandleRestart, "回到开头", "secondary", 37, automationId: "practice-restart"));
        var playButton = new Button
        {
            Width = 56, Height = 56, MinHeight = 56, Padding = new Thickness(0), CornerRadius = new CornerRadius(28),
            Background = Palette.Brush(Palette.Amber), BorderThickness = new Thickness(0),
            HorizontalContentAlignment = HorizontalAlignment.Center, VerticalContentAlignment = VerticalAlignment.Center,
            Content = new IconControl(status is PracticeStatus.Playing or PracticeStatus.CountIn ? "pause" : "play", 25, Palette.Forest, true),
            Cursor = new Cursor(StandardCursorType.Hand),
        };
        AutomationProperties.SetName(playButton, status is PracticeStatus.Playing or PracticeStatus.CountIn ? "暂停" : "开始跟练");
        AutomationProperties.SetAutomationId(playButton, "practice-play");
        playButton.Click += (_, _) => _playback.Toggle();
        playButton.PointerEntered += (_, _) => playButton.Background = Palette.Brush("#F0A15D");
        playButton.PointerExited += (_, _) => playButton.Background = Palette.Brush(Palette.Amber);
        buttons.Children.Add(playButton);
        buttons.Children.Add(Ui.IconBtn("check", HandleComplete, "完成并记录本次练习", "secondary", 37, status is PracticeStatus.Idle or PracticeStatus.Finished, "practice-complete"));
        var coreTop = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto"), ColumnSpacing = 10 };
        coreTop.Children.Add(posCopy);
        Grid.SetColumn(buttons, 1);
        coreTop.Children.Add(buttons);

        _bpmText = Ui.T($"{Math.Round(_config.Tempo * _config.Speed)} BPM", 9.5, Palette.Muted, FontWeight.Bold, wrap: false);
        var tempoHead = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto") };
        tempoHead.Children.Add(Ui.T("速度", 9, Palette.Muted, FontWeight.Bold, wrap: false, letterSpacing: 0.6));
        Grid.SetColumn(_bpmText, 1);
        tempoHead.Children.Add(_bpmText);
        _tempoSlider = new Slider { Minimum = 40, Maximum = 140, TickFrequency = 1, Value = _tempoDraft, Height = 24, Margin = new Thickness(0, 2, 0, 2) };
        AutomationProperties.SetAutomationId(_tempoSlider, "practice-tempo");
        AutomationProperties.SetName(_tempoSlider, "基础速度 BPM");
        _tempoSlider.ValueChanged += (_, args) =>
        {
            if (_buildingTransport || _buildingPage) return;
            _tempoDraft = (int)Math.Round(args.NewValue);
            if (_bpmText is not null) _bpmText.Text = $"{Math.Round(_tempoDraft * _config.Speed)} BPM";
            _tempoDebounce.Stop();
            _tempoDebounce.Start();
        };
        var tempoRow = new Grid { ColumnDefinitions = new ColumnDefinitions("Auto,*,Auto"), ColumnSpacing = 6 };
        tempoRow.Children.Add(Ui.IconBtn("minus", () => NudgeTempo(-2), "降低 2 BPM", "secondary", 26, automationId: "practice-tempo-down"));
        Grid.SetColumn(_tempoSlider, 1);
        tempoRow.Children.Add(_tempoSlider);
        var plus = Ui.IconBtn("plus", () => NudgeTempo(2), "提高 2 BPM", "secondary", 26, automationId: "practice-tempo-up");
        Grid.SetColumn(plus, 2);
        tempoRow.Children.Add(plus);
        var speeds = new FlowPanel { HorizontalSpacing = 4, VerticalSpacing = 4, Margin = new Thickness(0, 4, 0, 0) };
        foreach (var speed in new[] { 0.5, 0.65, 0.75, 0.9, 1.0 })
        {
            var captured = speed;
            var active = Math.Abs(config.Speed - speed) < 0.001;
            speeds.Children.Add(Ui.Btn($"{Math.Round(speed * 100)}%", active ? "primary" : "secondary", null, () =>
            {
                _config.Speed = captured;
                _playback.SetConfig(_config);
                RefreshTransport();
            }, small: true, automationId: $"practice-speed-{speed.ToString("0.##", System.Globalization.CultureInfo.InvariantCulture).Replace('.', '-')}"));
        }
        var tempoPanel = Ui.VStack(3, tempoHead, tempoRow, speeds);

        var loopRow = new FlowPanel { HorizontalSpacing = 8, VerticalSpacing = 6 };
        loopRow.Children.Add(Toggle("循环片段", config.Loop, value => { _config.Loop = value; _playback.SetConfig(_config); RefreshTransport(); }, "practice-loop"));
        if (config.Loop)
        {
            var starts = Enumerable.Range(1, _exercise.Bars).Select(bar => $"第 {bar} 小节").ToList();
            var startCombo = new ComboBox { ItemsSource = starts, SelectedIndex = config.LoopStartBar - 1, MinHeight = 32, FontSize = 10.5, Width = 102 };
            AutomationProperties.SetAutomationId(startCombo, "practice-loop-start");
            startCombo.SelectionChanged += (_, _) =>
            {
                if (_buildingTransport || startCombo.SelectedIndex < 0) return;
                _config.LoopStartBar = startCombo.SelectedIndex + 1;
                _config.LoopEndBar = Math.Max(_config.LoopEndBar, _config.LoopStartBar);
                _playback.SetConfig(_config);
                RefreshTransport();
            };
            loopRow.Children.Add(Ui.T("从", 9.5, Palette.Muted, wrap: false));
            loopRow.Children.Add(startCombo);
            var ends = Enumerable.Range(config.LoopStartBar, _exercise.Bars - config.LoopStartBar + 1).Select(bar => $"第 {bar} 小节").ToList();
            var endCombo = new ComboBox { ItemsSource = ends, SelectedIndex = Math.Clamp(config.LoopEndBar - config.LoopStartBar, 0, ends.Count - 1), MinHeight = 32, FontSize = 10.5, Width = 102 };
            AutomationProperties.SetAutomationId(endCombo, "practice-loop-end");
            endCombo.SelectionChanged += (_, _) =>
            {
                if (_buildingTransport || endCombo.SelectedIndex < 0) return;
                _config.LoopEndBar = config.LoopStartBar + endCombo.SelectedIndex;
                _playback.SetConfig(_config);
                RefreshTransport();
            };
            loopRow.Children.Add(Ui.T("到", 9.5, Palette.Muted, wrap: false));
            loopRow.Children.Add(endCombo);
        }
        else
        {
            loopRow.Children.Add(Ui.T("开启后可反复打磨一小段", 9, Palette.MutedLight, wrap: false));
        }
        loopRow.Children.Add(Ui.HStack(4, new Border { Background = Palette.Brush(Palette.SurfaceStrong), BorderBrush = Palette.Brush(Palette.LineStrong), BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(5), Padding = new Thickness(5, 1), Child = Ui.T("Space", 8, Palette.Muted, FontWeight.Bold, wrap: false) }, Ui.T("播放 / 暂停", 8.5, Palette.MutedLight, wrap: false)));

        var content = Ui.VStack(8, top, modeNote, Ui.Divider(1, 1), coreTop, tempoPanel, Ui.Divider(1, 0), loopRow);
        _buildingTransport = false;
        return Ui.Card(content, padding: 14, radius: 22);
    }

    private static Control Toggle(string label, bool isChecked, Action<bool> changed, string automationId, bool disabled = false)
    {
        var check = new CheckBox { Content = Ui.T(label, 10.5, disabled ? Palette.MutedLight : Palette.InkSoft, FontWeight.SemiBold), IsChecked = isChecked, IsEnabled = !disabled, Margin = new Thickness(0) };
        AutomationProperties.SetAutomationId(check, automationId);
        check.IsCheckedChanged += (_, _) => changed(check.IsChecked == true);
        return check;
    }

    private void RefreshTransport()
    {
        if (_buildingPage) return;
        _transportHost.Content = BuildTransport();
        ApplySnapshot(_playback.Snapshot, false);
    }

    private void NudgeTempo(int delta)
    {
        _tempoDraft = Math.Clamp(_config.Tempo + delta, 40, 140);
        _config.Tempo = _tempoDraft;
        _playback.SetConfig(_config);
        RefreshTransport();
    }

    private void ApplyTempo()
    {
        var next = Math.Clamp(_tempoDraft, 40, 140);
        if (next == _config.Tempo) return;
        _config.Tempo = next;
        _playback.SetConfig(_config);
    }

    private void HandleRestart()
    {
        var wasPlaying = _playback.IsActive;
        _playback.Stop();
        _resultHost.IsVisible = false;
        if (wasPlaying) _ = _playback.PlayAsync();
        RefreshTransport();
    }

    private void HandleComplete()
    {
        if (_playback.Snapshot.Status is PracticeStatus.Idle or PracticeStatus.Finished) return;
        if (_playback.Snapshot.ElapsedSec < 2)
        {
            _services.Toast("再多弹几秒，等手感来了再记录。", "info");
            return;
        }
        _playback.Complete();
    }

    private void OnPlaybackUpdated(PracticeSnapshot snapshot)
    {
        if (_buildingPage) return;
        var statusChanged = snapshot.Status != _lastStatus;
        _lastStatus = snapshot.Status;
        if (statusChanged) RefreshTransport();
        ApplySnapshot(snapshot, false);
    }

    private void OnPlaybackFinished(PracticeFinishInfo info)
    {
        _lastResult = info;
        _services.Store.RecordExercise(_exercise.Id, info.ElapsedSec, info.Bpm, info.Mode);
        _services.Toast($"练习已记录 · {Math.Max(1, (int)Math.Round(info.ElapsedSec / 60))} 分钟 · {info.Bpm} BPM");
        _resultHost.Content = BuildResultCard(info);
        _resultHost.IsVisible = true;
        _progressHost.Content = BuildProgressCard();
    }

    private Control BuildResultCard(PracticeFinishInfo info)
    {
        var icon = new Border { Width = 44, Height = 44, CornerRadius = new CornerRadius(22), Background = Palette.Brush(Palette.Success), Child = new IconControl("check", 22, Palette.Cream, false, 2.6), HorizontalAlignment = HorizontalAlignment.Center };
        var stats = new AdaptiveGrid { MinItemWidth = 95, MaxColumns = 3, ColumnSpacing = 7, RowSpacing = 7 };
        stats.Children.Add(ProgressStat("练习时长", MusicTheory.FormatTime(info.ElapsedSec)));
        stats.Children.Add(ProgressStat("有效速度", $"{info.Bpm} BPM"));
        stats.Children.Add(ProgressStat("模式", info.Mode == "follow" ? "跟弹" : "听示范"));
        var actions = new FlowPanel { HorizontalSpacing = 7, VerticalSpacing = 7, HorizontalAlignment = HorizontalAlignment.Center };
        actions.Children.Add(Ui.Btn("再练一遍", "primary", "rotate", () => { _resultHost.IsVisible = false; _ = _playback.PlayAsync(); }, automationId: "practice-replay"));
        actions.Children.Add(Ui.Btn("留在本页", "secondary", null, () => { _resultHost.IsVisible = false; }));
        actions.Children.Add(Ui.Btn("回到今日", "ghost", "arrow-right", () => _services.Navigate("/")));
        var content = Ui.VStack(8,
            icon,
            Ui.T("Session Complete", 9, Palette.Muted, FontWeight.Bold, wrap: false, letterSpacing: 1.2, alignment: TextAlignment.Center),
            Ui.Display("这一遍，弹得不错。", 28, lineHeight: 33, alignment: TextAlignment.Center),
            Ui.T($"《{_exercise.Title}》· {_exercise.Subtitle} · 已计入今日练习。", 10.5, Palette.Muted, wrap: true, alignment: TextAlignment.Center),
            stats, actions);
        return Ui.Card(content, padding: 17, radius: 22, background: Palette.SurfaceStrong, border: Palette.LineStrong);
    }

    private void ApplySnapshot(PracticeSnapshot snapshot, bool force)
    {
        if (_buildingPage) return;
        var status = snapshot.Status;
        _tabView.CurrentBeat = snapshot.Beat;
        _tabView.ShowPlayhead = status is PracticeStatus.Playing or PracticeStatus.Paused or PracticeStatus.Finished;
        _tabView.InvalidateVisual();
        var groups = ExerciseLibrary.GroupByBeat(_exercise.Notes);
        double? activeBeat = null;
        if (status != PracticeStatus.CountIn && snapshot.Beat >= -0.0001)
        {
            foreach (var note in _exercise.Notes)
            {
                if (note.Beat <= snapshot.Beat + 0.0005) activeBeat = note.Beat;
                else break;
            }
        }
        var activeNotes = activeBeat is { } beat ? groups.FirstOrDefault(group => Math.Abs(group[0].Beat - beat) < 0.002) ?? Array.Empty<ExerciseNote>() : Array.Empty<ExerciseNote>();
        _focusBoard.ActiveNotes = activeNotes;
        _focusBoard.InvalidateVisual();
        if (activeBeat != _lastActiveBeat)
        {
            _lastActiveBeat = activeBeat ?? -999;
            _nowNotesHost.Content = BuildNowNotes(activeNotes);
        }
        var totalBeats = ExerciseLibrary.LengthBeats(_exercise);
        var safeBeat = Math.Clamp(snapshot.Beat, 0, totalBeats);
        var barInfo = MusicTheory.BeatToBarBeat(safeBeat, _exercise.BeatsPerBar);
        var bar = barInfo.Bar;
        _lastBar = bar;
        if (_stateText is not null)
        {
            _stateText.Text = status switch
            {
                PracticeStatus.CountIn => "预备拍",
                PracticeStatus.Playing => "正在跟练",
                PracticeStatus.Paused => "已暂停",
                PracticeStatus.Finished => "练习完成",
                _ => "准备开始",
            };
        }
        if (_positionText is not null)
        {
            _positionText.Text = status switch
            {
                PracticeStatus.CountIn => "听清拍子，准备落指",
                PracticeStatus.Finished => "这一遍，完成。",
                _ => $"第 {bar} 小节 · 第 {(int)Math.Floor(barInfo.BeatInBar + 0.0001) + 1} 拍",
            };
        }
        if (_subText is not null)
        {
            _subText.Text = $"{(_config.Mode == "guide" ? "听示范" : "跟弹")} · {_playback.EffectiveBpm} BPM · {MusicTheory.FormatTime(snapshot.ElapsedSec)}";
        }
        if (_spotlightBpmText is not null) _spotlightBpmText.Text = $"{_playback.EffectiveBpm} BPM";
        var chordBeat = snapshot.Beat < 0 ? (_config.Loop ? (_config.LoopStartBar - 1) * _exercise.BeatsPerBar : 0) : snapshot.Beat;
        var chord = (_exercise.Chords ?? new List<BackingChord>()).Where(item => item.Beat <= chordBeat + 0.0005).LastOrDefault() ?? _exercise.Chords?.FirstOrDefault();
        if (_spotlightMetaChord is not null) _spotlightMetaChord.Text = chord?.Name ?? "—";
        if (_footChordText is not null) _footChordText.Text = $"当前和弦 {chord?.Name ?? "—"}";
        if (_tabFootState is not null)
        {
            _tabFootState.Text = status switch
            {
                PracticeStatus.CountIn => "预备拍中，马上开始",
                PracticeStatus.Playing => $"正在演奏 · 第 {bar} 小节",
                PracticeStatus.Paused => $"已暂停 · 第 {bar} 小节",
                PracticeStatus.Finished => "这一遍完成，记得听回放、找细节",
                _ => "按空格或播放键开始",
            };
        }
        if (status == PracticeStatus.Playing && bar != _lastScrolledBar)
        {
            _lastScrolledBar = bar;
            try
            {
                _tabScroll.Offset = new Vector(Math.Max(0, (bar - 1) * TabViewControl.BarWidth - 18), 0);
            }
            catch
            {
                // Auto-scroll is a convenience; ignore if the scroll viewer is not laid out yet.
            }
        }
    }
}
