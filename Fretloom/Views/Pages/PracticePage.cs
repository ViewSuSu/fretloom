using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Input;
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
    private readonly StackPanel _root = new() { Spacing = 14 };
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
        var pool = ExerciseLibrary.PracticePool;
        var poolIndex = pool.ToList().FindIndex(item => item.Id == exercise.Id);
        var next = pool[(Math.Max(0, poolIndex) + 1) % pool.Count];
        var isLick = !string.IsNullOrEmpty(exercise.Style);
        var backRoute = isLick ? "/licks" : "/library";
        var backLabel = isLick ? "乐句库" : "练习曲库";
        var groupLabel = isLick ? $"乐句库 · {exercise.Style}" : ExerciseLibrary.CategoryLabels[exercise.Category];

        // Compact top bar
        var top = new Grid { ColumnDefinitions = new ColumnDefinitions("Auto,*,Auto"), ColumnSpacing = 10 };
        top.Children.Add(Ui.Btn(backLabel, "ghost", "chevron-left", () => _services.Navigate(backRoute), small: true));
        var crumb = Ui.T($"{groupLabel} / {exercise.Title}", 11, Palette.Muted, FontWeight.Medium, wrap: false);
        crumb.VerticalAlignment = VerticalAlignment.Center;
        Grid.SetColumn(crumb, 1);
        top.Children.Add(crumb);
        var nextBtn = Ui.Btn($"下一首：{next.Title}", "ghost", "arrow-right", () => _services.Navigate($"/practice/{next.Id}"), small: true);
        Grid.SetColumn(nextBtn, 2);
        top.Children.Add(nextBtn);
        _root.Children.Add(top);

        // Clean compact exercise header
        var titleLine = new FlowPanel { HorizontalSpacing = 10, VerticalSpacing = 4 };
        titleLine.Children.Add(Ui.T(exercise.Title, 22, Palette.Ink, FontWeight.SemiBold, wrap: false));
        titleLine.Children.Add(Ui.T(exercise.Subtitle, 13, Palette.Muted, FontWeight.Medium, wrap: false));
        titleLine.Children.Add(Ui.Badge(ExerciseLibrary.LevelLabels[exercise.Level], "amber"));

        var metaLine = Ui.Mono(
            $"{MusicTheory.ScaleLabel(exercise.RootPc, exercise.ScaleId)} · {MusicTheory.Tunings[exercise.Tuning].Name} · {exercise.Bpm} BPM · {exercise.Bars} 小节 ({exercise.BeatsPerBar}/4) · 约 {exercise.DurationMin} 分钟",
            11, Palette.Muted, FontWeight.Medium, wrap: true);

        var headerBlock = new Border
        {
            BorderBrush = Palette.Brush(Palette.Line),
            BorderThickness = new Thickness(0, 0, 0, 1),
            Padding = new Thickness(0, 0, 0, 14),
            Child = Ui.VStack(5, titleLine, Ui.T(exercise.Description, 12, Palette.InkSoft, lineHeight: 1.55, maxWidth: 760), metaLine),
        };
        _root.Children.Add(headerBlock);

        if (exercise.Tuning != TuningId.Standard)
        {
            var tuning = MusicTheory.Tunings[exercise.Tuning];
            var warning = new Grid { ColumnDefinitions = new ColumnDefinitions("Auto,*,Auto"), ColumnSpacing = 10 };
            warning.Children.Add(new IconControl("info", 15, Palette.AmberDeep));
            var text = Ui.VStack(1, Ui.T($"特殊调弦：{tuning.Name}（{tuning.English}）", 12, Palette.AmberInk, FontWeight.SemiBold), Ui.T(tuning.Description, 11, Palette.AmberInk, lineHeight: 1.5));
            Grid.SetColumn(text, 1);
            warning.Children.Add(text);
            var go = Ui.Btn("核对调弦", "secondary", "arrow-right", () => _services.Navigate("/atlas"), small: true);
            Grid.SetColumn(go, 2);
            go.VerticalAlignment = VerticalAlignment.Center;
            warning.Children.Add(go);
            _root.Children.Add(new Border
            {
                Background = Palette.Brush(Palette.AmberSoft),
                BorderBrush = Palette.Brush("#40C85A32"),
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(8),
                Padding = new Thickness(12, 10),
                Child = warning,
            });
        }

        // Main TAB card
        _tabView = new TabViewControl { Exercise = exercise, CurrentBeat = 0, ShowPlayhead = false };
        _tabScroll = new ScrollViewer { Content = _tabView, HorizontalScrollBarVisibility = ScrollBarVisibility.Auto, VerticalScrollBarVisibility = ScrollBarVisibility.Disabled };
        var tabHead = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto"), ColumnSpacing = 10, Margin = new Thickness(14, 10, 14, 6) };
        tabHead.Children.Add(Ui.HStack(8, Ui.T("六线谱", 12, Palette.Ink, FontWeight.SemiBold, wrap: false), Ui.Mono($"{exercise.BeatsPerBar}/4", 10.5, Palette.Muted, FontWeight.SemiBold)));
        var legend = Ui.T("1 弦在上 · 0 = 空弦 · 〈12〉= 泛音", 10, Palette.MutedLight, wrap: false);
        legend.VerticalAlignment = VerticalAlignment.Center;
        Grid.SetColumn(legend, 1);
        tabHead.Children.Add(legend);

        var tabFoot = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto"), ColumnSpacing = 8, Margin = new Thickness(14, 8, 14, 9) };
        var liveDot = new Border { Width = 6, Height = 6, CornerRadius = new CornerRadius(3), Background = Palette.Brush(Palette.Amber), VerticalAlignment = VerticalAlignment.Center };
        _tabFootState = Ui.T("按空格或播放键开始", 11, Palette.Muted, wrap: false);
        tabFoot.Children.Add(Ui.HStack(6, liveDot, _tabFootState));
        _footChordText = Ui.Mono("当前和弦 —", 11, Palette.InkSoft, FontWeight.SemiBold);
        Grid.SetColumn(_footChordText, 1);
        _footChordText.VerticalAlignment = VerticalAlignment.Center;
        tabFoot.Children.Add(_footChordText);

        var tabCard = new Border
        {
            Background = Palette.Brush(Palette.Surface),
            BorderBrush = Palette.Brush(Palette.Line),
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(10),
            ClipToBounds = true,
            Child = Ui.VStack(0, tabHead, _tabScroll, Ui.Divider(0, 0), tabFoot),
        };
        _resultHost = new ContentControl { IsVisible = false };
        _transportHost = new ContentControl { Content = BuildTransport() };

        var main = new StackPanel { Spacing = 12 };
        main.Children.Add(tabCard);
        main.Children.Add(_resultHost);
        main.Children.Add(_transportHost);

        // Aside: fingerboard position + steps + history
        _focusBoard = new FocusFretboardControl { Exercise = exercise, ActiveNotes = Array.Empty<ExerciseNote>() };
        _nowNotesHost = new ContentControl { Content = BuildNowNotes(Array.Empty<ExerciseNote>()) };
        _spotlightBpmText = Ui.Mono($"{_exercise.Bpm} BPM", 12, Palette.Ink, FontWeight.Bold);
        _spotlightChordText = Ui.Mono("—", 12, Palette.Ink, FontWeight.Bold);
        _spotlightMetaChord = _spotlightChordText;
        _spotlightMetaBpm = _spotlightBpmText;

        var spotlightHead = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto"), ColumnSpacing = 8 };
        spotlightHead.Children.Add(Ui.T("指板位置", 14, Palette.Ink, FontWeight.SemiBold, wrap: false));
        var barChip = Ui.Badge("第 1 小节", "outline");
        Grid.SetColumn(barChip, 1);
        spotlightHead.Children.Add(barChip);

        var meta = new Grid { ColumnDefinitions = new ColumnDefinitions("*,*,*"), ColumnSpacing = 8, Margin = new Thickness(0, 6, 0, 0) };
        var metaChord = MetaCell("和弦", _spotlightMetaChord);
        var metaBpm = MetaCell("速度", _spotlightMetaBpm);
        var metaMeter = MetaCell("拍号", Ui.Mono($"{exercise.BeatsPerBar}/4", 12, Palette.Ink, FontWeight.Bold));
        Grid.SetColumn(metaChord, 0);
        Grid.SetColumn(metaBpm, 1);
        Grid.SetColumn(metaMeter, 2);
        meta.Children.Add(metaChord);
        meta.Children.Add(metaBpm);
        meta.Children.Add(metaMeter);

        var spotlight = Ui.Card(Ui.VStack(8, spotlightHead, _focusBoard, _nowNotesHost, Ui.Divider(2, 0), meta), padding: 14, radius: 10);

        var aside = new StackPanel { Spacing = 12 };
        aside.Children.Add(spotlight);
        aside.Children.Add(BuildGuideCard());
        _progressHost.Content = BuildProgressCard();
        aside.Children.Add(_progressHost);

        _root.Children.Add(new SplitLayout { SideWidth = 324, Gap = 16, Breakpoint = 980, Children = { main, aside } });
        _buildingPage = false;
    }

    private static Control MetaCell(string label, Control value) =>
        Ui.VStack(2, Ui.T(label, 10, Palette.MutedLight, FontWeight.Medium, wrap: false), value);

    private Control BuildGuideCard()
    {
        var steps = new StackPanel { Spacing = 7 };
        for (var index = 0; index < _exercise.Steps.Length; index += 1)
        {
            var row = new Grid { ColumnDefinitions = new ColumnDefinitions("22,*"), ColumnSpacing = 6 };
            var number = Ui.Mono($"0{index + 1}", 10.5, Palette.AmberDeep, FontWeight.Bold);
            number.VerticalAlignment = VerticalAlignment.Top;
            number.Margin = new Thickness(0, 2, 0, 0);
            var body = Ui.T(_exercise.Steps[index], 11.5, Palette.InkSoft, lineHeight: 1.55);
            Grid.SetColumn(body, 1);
            row.Children.Add(number);
            row.Children.Add(body);
            steps.Children.Add(row);
        }
        return Ui.Card(Ui.VStack(9, Ui.T("练习步骤", 14, Palette.Ink, FontWeight.SemiBold, wrap: false), steps), padding: 14, radius: 10);
    }

    private Control BuildProgressCard()
    {
        var progress = _services.State.ExerciseProgress.GetValueOrDefault(_exercise.Id);
        var content = new StackPanel { Spacing = 8 };
        content.Children.Add(Ui.T("练习记录", 14, Palette.Ink, FontWeight.SemiBold, wrap: false));
        if (progress is null)
        {
            content.Children.Add(Ui.T("暂无记录。完整弹完一遍或点击完成按钮即可记录。", 11.5, Palette.Muted, lineHeight: 1.55));
        }
        else
        {
            var stats = new AdaptiveGrid { MinItemWidth = 84, MaxColumns = 3, ColumnSpacing = 6, RowSpacing = 6 };
            stats.Children.Add(ProgressStat("完成次数", progress.Completions.ToString()));
            stats.Children.Add(ProgressStat("最佳速度", $"{progress.BestBpm}"));
            stats.Children.Add(ProgressStat("最近", DateTime.TryParse(progress.LastPracticedAt, out var date) ? $"{date.Month}/{date.Day}" : "—"));
            content.Children.Add(stats);
        }
        return Ui.Card(content, padding: 14, radius: 10);
    }

    private static Control ProgressStat(string label, string value) =>
        Ui.Card(Ui.VStack(2, Ui.T(label, 10, Palette.Muted, FontWeight.Medium, wrap: false), Ui.Mono(value, 14.5, Palette.Ink, FontWeight.Bold)), padding: 8, radius: 7, background: Palette.PaperSoft);

    private Control BuildNowNotes(IReadOnlyList<ExerciseNote> activeNotes)
    {
        if (_playback.Snapshot.Status == PracticeStatus.CountIn)
            return Ui.T("预备拍进行中…", 11.5, Palette.Muted);
        if (activeNotes.Count == 0)
            return Ui.T("播放时实时高亮当前音符与指法。", 11.5, Palette.Muted);
        var flow = new FlowPanel { HorizontalSpacing = 7, VerticalSpacing = 7 };
        foreach (var note in activeNotes)
        {
            var fretBadge = new Border
            {
                Width = 26,
                Height = 26,
                CornerRadius = new CornerRadius(6),
                Background = Palette.Brush(Palette.Amber),
                Child = Ui.Mono(note.Fret.ToString(), 12.5, Palette.White, FontWeight.Bold, alignment: TextAlignment.Center),
                VerticalAlignment = VerticalAlignment.Center,
            };
            var copy = Ui.VStack(0,
                Ui.T($"{note.String} 弦 · {(note.Fret == 0 ? "空弦" : $"{note.Fret} 品")}", 11.5, Palette.Ink, FontWeight.SemiBold, wrap: false),
                Ui.T(NoteHint(note) ?? "按谱面拨响", 10, Palette.Muted, wrap: false));
            var card = new Border
            {
                Background = Palette.Brush(Palette.PaperSoft),
                BorderBrush = Palette.Brush(Palette.Line),
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(7),
                Padding = new Thickness(6, 5, 10, 5),
                Child = Ui.HStack(8, fretBadge, copy),
            };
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

        _stateText = Ui.T("就绪", 10.5, Palette.AmberDeep, FontWeight.SemiBold, wrap: false);
        _positionText = Ui.Mono("第 1 小节 · 第 1 拍", 17, Palette.Ink, FontWeight.Bold);
        _subText = Ui.Mono("听示范 · 72 BPM · 0:00", 11, Palette.Muted, FontWeight.Medium);
        var posCopy = Ui.VStack(2, _stateText, _positionText, _subText);

        var buttons = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 7, VerticalAlignment = VerticalAlignment.Center };
        buttons.Children.Add(Ui.IconBtn("rotate", HandleRestart, "回到开头", "secondary", 36, automationId: "practice-restart"));
        var playButton = new Button
        {
            Width = 48,
            Height = 44,
            MinHeight = 44,
            Padding = new Thickness(0),
            CornerRadius = new CornerRadius(8),
            Background = Palette.Brush(Palette.Amber),
            BorderThickness = new Thickness(0),
            HorizontalContentAlignment = HorizontalAlignment.Center,
            VerticalContentAlignment = VerticalAlignment.Center,
            Content = new IconControl(status is PracticeStatus.Playing or PracticeStatus.CountIn ? "pause" : "play", 20, Palette.White, true),
            Cursor = new Cursor(StandardCursorType.Hand),
        };
        AutomationProperties.SetName(playButton, status is PracticeStatus.Playing or PracticeStatus.CountIn ? "暂停" : "开始跟练");
        AutomationProperties.SetAutomationId(playButton, "practice-play");
        playButton.Click += (_, _) => _playback.Toggle();
        playButton.PointerEntered += (_, _) => playButton.Background = Palette.Brush(Palette.AmberDeep);
        playButton.PointerExited += (_, _) => playButton.Background = Palette.Brush(Palette.Amber);
        buttons.Children.Add(playButton);
        buttons.Children.Add(Ui.IconBtn("check", HandleComplete, "完成并记录本次练习", "secondary", 36, status is PracticeStatus.Idle or PracticeStatus.Finished, "practice-complete"));

        var coreTop = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto"), ColumnSpacing = 12 };
        coreTop.Children.Add(posCopy);
        Grid.SetColumn(buttons, 1);
        coreTop.Children.Add(buttons);

        _bpmText = Ui.Mono($"{Math.Round(_config.Tempo * _config.Speed)} BPM", 11.5, Palette.Ink, FontWeight.Bold);
        var tempoHead = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto") };
        tempoHead.Children.Add(Ui.T("速度", 11, Palette.Muted, FontWeight.SemiBold, wrap: false));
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

        var speeds = new FlowPanel { HorizontalSpacing = 5, VerticalSpacing = 5, Margin = new Thickness(0, 4, 0, 0) };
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
            var startCombo = new ComboBox { ItemsSource = starts, SelectedIndex = config.LoopStartBar - 1, MinHeight = 30, FontSize = 11, Width = 100 };
            AutomationProperties.SetAutomationId(startCombo, "practice-loop-start");
            startCombo.SelectionChanged += (_, _) =>
            {
                if (_buildingTransport || startCombo.SelectedIndex < 0) return;
                _config.LoopStartBar = startCombo.SelectedIndex + 1;
                _config.LoopEndBar = Math.Max(_config.LoopEndBar, _config.LoopStartBar);
                _playback.SetConfig(_config);
                RefreshTransport();
            };
            loopRow.Children.Add(Ui.T("从", 11, Palette.Muted, wrap: false));
            loopRow.Children.Add(startCombo);
            var ends = Enumerable.Range(config.LoopStartBar, _exercise.Bars - config.LoopStartBar + 1).Select(bar => $"第 {bar} 小节").ToList();
            var endCombo = new ComboBox { ItemsSource = ends, SelectedIndex = Math.Clamp(config.LoopEndBar - config.LoopStartBar, 0, ends.Count - 1), MinHeight = 30, FontSize = 11, Width = 100 };
            AutomationProperties.SetAutomationId(endCombo, "practice-loop-end");
            endCombo.SelectionChanged += (_, _) =>
            {
                if (_buildingTransport || endCombo.SelectedIndex < 0) return;
                _config.LoopEndBar = config.LoopStartBar + endCombo.SelectedIndex;
                _playback.SetConfig(_config);
                RefreshTransport();
            };
            loopRow.Children.Add(Ui.T("到", 11, Palette.Muted, wrap: false));
            loopRow.Children.Add(endCombo);
        }
        loopRow.Children.Add(Ui.HStack(4,
            new Border { Background = Palette.Brush(Palette.PaperSoft), BorderBrush = Palette.Brush(Palette.LineStrong), BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(4), Padding = new Thickness(5, 1), Child = Ui.Mono("Space", 9.5, Palette.Muted, FontWeight.SemiBold) },
            Ui.T("播放 / 暂停", 10.5, Palette.MutedLight, wrap: false)));

        var content = Ui.VStack(10, top, Ui.Divider(0, 0), coreTop, tempoPanel, Ui.Divider(0, 0), loopRow);
        _buildingTransport = false;
        return Ui.Card(content, padding: 15, radius: 10);
    }

    private static Control Toggle(string label, bool isChecked, Action<bool> changed, string automationId, bool disabled = false)
    {
        var check = new CheckBox { Content = Ui.T(label, 11.5, disabled ? Palette.MutedLight : Palette.InkSoft, FontWeight.Medium), IsChecked = isChecked, IsEnabled = !disabled, Margin = new Thickness(0) };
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
            _services.Toast("播放满 2 秒后可记录本次练习。", "info");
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
        _services.Store.RecordExercise(_exercise.Id, info.ElapsedSec, info.Bpm, info.Mode);
        _services.Toast($"已记录 · {Math.Max(1, (int)Math.Round(info.ElapsedSec / 60))} 分钟 · {info.Bpm} BPM");
        _resultHost.Content = BuildResultCard(info);
        _resultHost.IsVisible = true;
        _progressHost.Content = BuildProgressCard();
    }

    private Control BuildResultCard(PracticeFinishInfo info)
    {
        var stats = new AdaptiveGrid { MinItemWidth = 95, MaxColumns = 3, ColumnSpacing = 8, RowSpacing = 8 };
        stats.Children.Add(ProgressStat("时长", MusicTheory.FormatTime(info.ElapsedSec)));
        stats.Children.Add(ProgressStat("有效速度", $"{info.Bpm} BPM"));
        stats.Children.Add(ProgressStat("模式", info.Mode == "follow" ? "跟弹" : "听示范"));

        var actions = new FlowPanel { HorizontalSpacing = 8, VerticalSpacing = 8 };
        actions.Children.Add(Ui.Btn("再练一遍", "primary", "rotate", () => { _resultHost.IsVisible = false; _ = _playback.PlayAsync(); }, small: true, automationId: "practice-replay"));
        actions.Children.Add(Ui.Btn("留在本页", "secondary", null, () => { _resultHost.IsVisible = false; }, small: true));
        actions.Children.Add(Ui.Btn("返回今日练习", "ghost", "arrow-right", () => _services.Navigate("/"), small: true));

        var head = Ui.HStack(8,
            new Border { Width = 24, Height = 24, CornerRadius = new CornerRadius(6), Background = Palette.Brush(Palette.Success), Child = new IconControl("check", 13, Palette.White, false, 2.5) },
            Ui.T($"已完成《{_exercise.Title}》并记入今日统计", 14, Palette.Ink, FontWeight.SemiBold));

        return Ui.Card(Ui.VStack(10, head, stats, actions), padding: 16, radius: 10, background: Palette.Surface, border: Palette.Success);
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

        if (_stateText is not null)
        {
            _stateText.Text = status switch
            {
                PracticeStatus.CountIn => "预备拍",
                PracticeStatus.Playing => "播放中",
                PracticeStatus.Paused => "已暂停",
                PracticeStatus.Finished => "已完成",
                _ => "就绪",
            };
        }
        if (_positionText is not null)
        {
            _positionText.Text = status switch
            {
                PracticeStatus.CountIn => "预备拍",
                PracticeStatus.Finished => "演奏完成",
                _ => $"第 {bar} 小节 · 第 {(int)Math.Floor(barInfo.BeatInBar + 0.0001) + 1} 拍",
            };
        }
        if (_subText is not null)
            _subText.Text = $"{(_config.Mode == "guide" ? "听示范" : "跟弹")} · {_playback.EffectiveBpm} BPM · {MusicTheory.FormatTime(snapshot.ElapsedSec)}";
        if (_spotlightBpmText is not null) _spotlightBpmText.Text = $"{_playback.EffectiveBpm} BPM";
        var chordBeat = snapshot.Beat < 0 ? (_config.Loop ? (_config.LoopStartBar - 1) * _exercise.BeatsPerBar : 0) : snapshot.Beat;
        var chord = (_exercise.Chords ?? new List<BackingChord>()).Where(item => item.Beat <= chordBeat + 0.0005).LastOrDefault() ?? _exercise.Chords?.FirstOrDefault();
        if (_spotlightMetaChord is not null) _spotlightMetaChord.Text = chord?.Name ?? "—";
        if (_footChordText is not null) _footChordText.Text = $"和弦：{chord?.Name ?? "—"}";
        if (_tabFootState is not null)
        {
            _tabFootState.Text = status switch
            {
                PracticeStatus.CountIn => "预备拍中",
                PracticeStatus.Playing => $"播放中 · 第 {bar} 小节",
                PracticeStatus.Paused => $"已暂停 · 第 {bar} 小节",
                PracticeStatus.Finished => "本次演奏已完成",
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
                // Ignore if not yet laid out.
            }
        }
    }
}
