using System.Diagnostics;
using System.Globalization;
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
using Fretloom.Core.Audio;
using Fretloom.Core.State;
using Fretloom.Services;

namespace Fretloom.Views.Pages;

/// <summary>
/// Rhythm studio: a stopwatch-driven metronome over the synth's one-bar loop.
/// Code-built Avalonia port of the prototype's <c>Rhythm.tsx</c> (no XAML, no React).
/// Space toggles the metronome when focus is not on an interactive control.
/// </summary>
public sealed class RhythmPage : UserControl
{
    private const int MinBpm = 40;
    private const int MaxBpm = 220;
    private const int DefaultBpm = 80;
    private const int RecordMinSeconds = 5;

    // ------------------------------------------------------------------
    //  Static tables
    // ------------------------------------------------------------------

    private sealed record SignatureInfo(string Id, int Beats, int[] Accents, string Cn);

    private sealed record SubdivisionInfo(int Value, string Label, string Hint);

    private static readonly SignatureInfo[] Signatures =
    [
        new("4/4", 4, [0], "四四拍"),
        new("3/4", 3, [0], "四三拍"),
        new("6/8", 6, [0, 3], "八六拍"),
        new("2/4", 2, [0], "四二拍"),
    ];

    private static readonly SubdivisionInfo[] Subdivisions =
    [
        new(1, "四分", "每拍 1 下"),
        new(2, "八分", "每拍 2 下"),
        new(3, "三连音", "每拍 3 下"),
        new(4, "十六分", "每拍 4 下"),
    ];

    private static readonly (int Bpm, string Label, string En, string Desc)[] Presets =
    [
        (60, "慢练", "Andante · 行板", "把动作拆开，听清每一次落点。"),
        (80, "稳态", "Moderato · 中板", "舒服的日常速度，稳住律动。"),
        (100, "流畅", "Moderato · 中板", "开始有流动感，仍能保持放松。"),
    ];

    private static readonly (int Max, string En, string Cn, string Note)[] TempoMarks =
    [
        (59, "Largo", "广板", "很慢，像呼吸一样舒展"),
        (79, "Andante", "行板", "散步的速度，适合打磨细节"),
        (107, "Moderato", "中板", "从容的中速，稳住每一拍"),
        (139, "Allegro", "快板", "轻快流动，但别丢了松弛"),
        (220, "Presto", "急板", "很快，先站稳再加速"),
    ];

    private static readonly (string Title, string Body)[] Tips =
    [
        ("从慢速开始", "先用 60 BPM 把每一拍踩实，再一格一格往上加。"),
        ("脚打拍，重拍心里数", "让身体先稳住律动，再把注意力放到手上。"),
        ("不要跟着抢", "跟着点击声走，而不是等它追你。稳，比快重要。"),
        ("听重音，也听留白", "细分越密，越要听见拍点之间的空隙。"),
    ];

    private static readonly (string Title, string Body, int[] Pattern, string Caption)[] RhythmNotes =
    [
        ("6/8：六个脉冲，两大拍",
            "6/8 每小节有 6 个八分音符脉冲，通常听成 2 组 × 3：强 · 弱 · 弱 | 次强 · 弱 · 弱。本页把 BPM 对应到八分音符脉冲，重音落在第 1 与第 4 个脉冲上。",
            [2, 1, 1, 2, 1, 1], "强 · 弱 · 弱 | 次强 · 弱 · 弱"),
        ("三连音：把一拍分成三等份",
            "一拍里均匀放进 3 个声音，像把一拍切成三块等大的蛋糕。数「1-trip-let」，三个音一样长，第一个音轻轻带出来。",
            [2, 1, 1], "1 · trip · let"),
        ("十六分：听见拍点之间的缝隙",
            "一拍分成 4 份，数「1-e-&-a」。先听清主拍，再让细分轻轻垫在下面，不要抢过重拍。",
            [2, 1, 1, 1], "1 · e · & · a"),
        ("3/4：三拍子的呼吸",
            "强 · 弱 · 弱，一小节三拍。把重音放在第 1 拍，第 2、3 拍轻轻跟上去，像一支慢华尔兹。",
            [2, 1, 1], "强 · 弱 · 弱"),
        ("2/4：两拍一组的进行感",
            "强 · 弱，两拍一小节，像行进的脚步。重音在第 1 拍，第 2 拍轻轻收住，再进入下一小节。",
            [2, 1], "强 · 弱"),
        ("4/4：最稳的四拍循环",
            "强 · 弱 · 次强 · 弱。先跟住第 1 拍，再把 2、3、4 拍放平；四拍走完，就是一个小节。",
            [2, 1, 2, 1], "强 · 弱 · 次强 · 弱"),
    ];

    // ------------------------------------------------------------------
    //  Runtime state
    // ------------------------------------------------------------------

    private readonly AppServices _services;
    private int _bpm = DefaultBpm;
    private int _signatureIndex;
    private int _subdivision = 1;
    private bool _accentEnabled = true;
    private bool _isRunning;
    private int _currentBeat = -1;
    private int _currentSub = -1;
    private int _bar = 1;
    private int _elapsedSeconds;
    private bool _lastRecorded;
    private bool _syncingBpm;

    private readonly List<long> _tapTicks = [];
    private readonly Stopwatch _sessionClock = new();
    private readonly Stopwatch _beatClock = new();
    private readonly DispatcherTimer _timer = new() { Interval = TimeSpan.FromMilliseconds(30) };
    private readonly DispatcherTimer _tapTimer = new() { Interval = TimeSpan.FromSeconds(2) };

    // ------------------------------------------------------------------
    //  Control references
    // ------------------------------------------------------------------

    private sealed class SegRefs
    {
        public required Button Button { get; init; }
        public required TextBlock Main { get; init; }
        public required TextBlock Sub { get; init; }
        public required int Value { get; init; }
    }

    private sealed class BeatDotRefs
    {
        public required int Index { get; init; }
        public required bool Accent { get; init; }
        public required Border Circle { get; init; }
        public required TextBlock Number { get; init; }
    }

    private sealed class PresetRefs
    {
        public required int Bpm { get; init; }
        public required Button Button { get; init; }
        public required TextBlock Number { get; init; }
        public required TextBlock Sub { get; init; }
        public required IconControl Icon { get; init; }
    }

    private readonly List<SegRefs> _signatureRefs = [];
    private readonly List<SegRefs> _subdivisionRefs = [];
    private readonly List<BeatDotRefs> _beatDots = [];
    private readonly List<Border> _subDots = [];
    private readonly List<PresetRefs> _presetRefs = [];

    private TextBlock _headerBestText = null!;
    private TextBlock _headerSessionsText = null!;
    private Border _statusPill = null!;
    private Border _statusDot = null!;
    private TextBlock _statusText = null!;

    private TextBlock _bpmNumber = null!;
    private TextBlock _tempoEn = null!;
    private TextBlock _tempoCn = null!;
    private TextBlock _tempoNote = null!;
    private Slider _slider = null!;
    private Button _minusButton = null!;
    private Button _plusButton = null!;
    private TextBlock _unitNoteText = null!;
    private TextBlock _tapHint = null!;

    private TextBlock _barText = null!;
    private TextBlock _readout = null!;
    private StackPanel _beatsPanel = null!;
    private StackPanel _subPulsePanel = null!;
    private TextBlock _accentHint = null!;

    private Button _accentButton = null!;
    private Border _accentTrack = null!;
    private Border _accentThumb = null!;
    private TextBlock _accentStateText = null!;

    private Button _startButton = null!;
    private IconControl _startIcon = null!;
    private TextBlock _startLabel = null!;
    private TextBlock _timerValue = null!;
    private TextBlock _timerNote = null!;

    private ContentControl _noteHost = null!;
    private TextBlock _statSessions = null!;
    private TextBlock _statBest = null!;
    private TextBlock _statToday = null!;
    private TextBlock _statTodayUnit = null!;

    public RhythmPage(AppServices services)
    {
        _services = services;
        Focusable = true;
        AutomationProperties.SetAutomationId(this, "rhythm-page");

        _timer.Tick += (_, _) => OnTick();
        _tapTimer.Tick += (_, _) => ResetTap();

        Content = BuildRoot();
        RefreshAll();
    }

    private SignatureInfo CurrentSignature => Signatures[_signatureIndex];

    // ------------------------------------------------------------------
    //  Page scaffold
    // ------------------------------------------------------------------

    private Control BuildRoot()
    {
        var header = Ui.PageTitle(
            "节奏工坊 · RHYTHM STUDIO",
            "先让身体，稳稳地落在拍子上。",
            "打开节拍器，选一个舒服的速度。先听见拍点，再让手跟上——慢一点没关系，稳才是快。");

        var best = CreateBadge("trophy", "最佳 —", "amber");
        _headerBestText = best.Text;
        var sessions = CreateBadge("activity", "已练 0 次", "sage");
        _headerSessionsText = sessions.Text;
        var badges = new FlowPanel
        {
            HorizontalSpacing = 8,
            VerticalSpacing = 6,
            Children = { best.Badge, sessions.Badge },
        };

        var main = BuildMetronomeCard();

        var aside = new AdaptiveGrid
        {
            MinItemWidth = 270,
            MaxColumns = 2,
            ColumnSpacing = 14,
            RowSpacing = 14,
        };
        aside.Children.Add(BuildPresetsCard());
        aside.Children.Add(BuildTipsCard());
        aside.Children.Add(BuildNoteCard());
        aside.Children.Add(BuildStatsCard());

        var layout = new SplitLayout { SideWidth = 320, Gap = 17, Breakpoint = 940 };
        layout.Children.Add(main);
        layout.Children.Add(aside);

        return Ui.VStack(16, header, badges, layout);
    }

    private static (Border Badge, TextBlock Text) CreateBadge(string icon, string text, string variant)
    {
        var (bg, fg) = variant switch
        {
            "sage" => (Palette.Sage, "#38533E"),
            "amber" => (Palette.AmberSoft, Palette.AmberInk),
            _ => (Palette.PaperDeep, Palette.InkSoft),
        };
        var label = Ui.T(text, 10, fg, FontWeight.Bold, wrap: false);
        var badge = new Border
        {
            Background = Palette.Brush(bg),
            CornerRadius = new CornerRadius(99),
            Padding = new Thickness(9, 4),
            HorizontalAlignment = HorizontalAlignment.Left,
            VerticalAlignment = VerticalAlignment.Center,
            Child = Ui.HStack(5, new IconControl(icon, 11, fg), label),
        };
        return (badge, label);
    }

    private static IBrush DarkBrush() => new LinearGradientBrush
    {
        StartPoint = new RelativePoint(0, 0, RelativeUnit.Relative),
        EndPoint = new RelativePoint(1, 1, RelativeUnit.Relative),
        GradientStops =
        {
            new GradientStop(Color.Parse("#1D4535"), 0),
            new GradientStop(Color.Parse("#143226"), 0.62),
            new GradientStop(Color.Parse("#0F291E"), 1),
        },
    };

    private static Border Keycap(string text) => new()
    {
        Background = Palette.Brush(Palette.PaperDeep),
        BorderBrush = Palette.Brush(Palette.Line),
        BorderThickness = new Thickness(1),
        CornerRadius = new CornerRadius(5),
        Padding = new Thickness(6, 1, 6, 2),
        Child = Ui.T(text, 8.5, Palette.InkSoft, FontWeight.Bold, wrap: false),
        VerticalAlignment = VerticalAlignment.Center,
    };

    // ------------------------------------------------------------------
    //  Metronome card
    // ------------------------------------------------------------------

    private Control BuildMetronomeCard()
    {
        // Card header: title + running status.
        var headCopy = Ui.VStack(2, Ui.Eyebrow("Metronome"), Ui.Display("节拍器", 23, lineHeight: 1.15));
        _statusDot = new Border
        {
            Width = 7,
            Height = 7,
            CornerRadius = new CornerRadius(4),
            Background = Palette.Brush(Palette.MutedLight),
            VerticalAlignment = VerticalAlignment.Center,
        };
        _statusText = Ui.T("已停止", 10, Palette.Muted, FontWeight.Bold, wrap: false);
        _statusPill = new Border
        {
            Background = Palette.Brush(Palette.PaperDeep),
            CornerRadius = new CornerRadius(99),
            Padding = new Thickness(9, 5),
            HorizontalAlignment = HorizontalAlignment.Right,
            VerticalAlignment = VerticalAlignment.Center,
            Child = Ui.HStack(6, _statusDot, _statusText),
        };
        AutomationProperties.SetAutomationId(_statusPill, "rhythm-status");
        var cardHead = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto"), ColumnSpacing = 10 };
        Grid.SetColumn(headCopy, 0);
        Grid.SetColumn(_statusPill, 1);
        cardHead.Children.Add(headCopy);
        cardHead.Children.Add(_statusPill);

        // ---- Tempo panel (dark) -----------------------------------------
        var tempo = new StackPanel { Orientation = Orientation.Vertical, Spacing = 8 };
        tempo.Children.Add(Ui.T("速度 · TEMPO", 9.5, Palette.OnDarkMuted, FontWeight.Bold, wrap: false, letterSpacing: 1.2));

        _bpmNumber = Ui.Display(_bpm.ToString(), 74, Palette.Cream, lineHeight: 1);
        AutomationProperties.SetAutomationId(_bpmNumber, "rhythm-bpm");
        var bpmUnit = Ui.T("BPM", 10.5, Palette.OnDarkMuted, FontWeight.Bold, wrap: false, letterSpacing: 0.8);
        bpmUnit.VerticalAlignment = VerticalAlignment.Bottom;
        bpmUnit.Margin = new Thickness(0, 0, 0, 8);
        var bpmStack = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = 6,
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center,
        };
        bpmStack.Children.Add(_bpmNumber);
        bpmStack.Children.Add(bpmUnit);

        _minusButton = Ui.IconBtn("minus", () => SetBpm(_bpm - 1), "降低 1 BPM", "onDark", 38, automationId: "rhythm-bpm-down");
        _plusButton = Ui.IconBtn("plus", () => SetBpm(_bpm + 1), "提高 1 BPM", "onDark", 38, automationId: "rhythm-bpm-up");
        _minusButton.VerticalAlignment = VerticalAlignment.Center;
        _plusButton.VerticalAlignment = VerticalAlignment.Center;
        var bpmRow = new Grid { ColumnDefinitions = new ColumnDefinitions("Auto,*,Auto"), ColumnSpacing = 8 };
        Grid.SetColumn(_minusButton, 0);
        Grid.SetColumn(bpmStack, 1);
        Grid.SetColumn(_plusButton, 2);
        bpmRow.Children.Add(_minusButton);
        bpmRow.Children.Add(bpmStack);
        bpmRow.Children.Add(_plusButton);
        tempo.Children.Add(bpmRow);

        _tempoEn = Ui.Display("Moderato", 20, Palette.Amber, italic: true, lineHeight: 1.1);
        AutomationProperties.SetAutomationId(_tempoEn, "rhythm-tempo-en");
        _tempoCn = Ui.T("中板", 12, Palette.Cream, FontWeight.Bold, wrap: false);
        AutomationProperties.SetAutomationId(_tempoCn, "rhythm-tempo-cn");
        var markRow = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8 };
        markRow.Children.Add(_tempoEn);
        markRow.Children.Add(_tempoCn);
        tempo.Children.Add(markRow);
        _tempoNote = Ui.T("从容的中速，稳住每一拍", 10, Palette.OnDarkMuted, lineHeight: 1.5);
        tempo.Children.Add(_tempoNote);

        _slider = new Slider
        {
            Minimum = MinBpm,
            Maximum = MaxBpm,
            Value = _bpm,
            TickFrequency = 1,
            IsSnapToTickEnabled = true,
            Foreground = Palette.Brush(Palette.Amber),
            HorizontalAlignment = HorizontalAlignment.Stretch,
            Margin = new Thickness(0, 2, 0, 0),
        };
        AutomationProperties.SetName(_slider, "速度（BPM）");
        AutomationProperties.SetAutomationId(_slider, "rhythm-bpm-slider");
        _slider.ValueChanged += (_, e) =>
        {
            if (_syncingBpm) return;
            SetBpm((int)Math.Round(e.NewValue), fromSlider: true);
        };
        tempo.Children.Add(_slider);

        var scale = new Grid { ColumnDefinitions = new ColumnDefinitions("*,*,*,*,*") };
        var scaleLabels = new[] { "40", "80", "120", "160", "220" };
        for (var i = 0; i < scaleLabels.Length; i += 1)
        {
            var alignment = i == 0 ? TextAlignment.Left : i == scaleLabels.Length - 1 ? TextAlignment.Right : TextAlignment.Center;
            var label = Ui.T(scaleLabels[i], 8.5, Palette.OnDarkFaint, FontWeight.Bold, wrap: false, alignment: alignment);
            Grid.SetColumn(label, i);
            scale.Children.Add(label);
        }
        tempo.Children.Add(scale);

        _unitNoteText = Ui.T("4/4 · 四分音符 = BPM", 10, Palette.Amber, FontWeight.Bold, wrap: false);
        AutomationProperties.SetAutomationId(_unitNoteText, "rhythm-unit-note");
        var unitBadge = new Border
        {
            Background = Palette.Brush("#1FE8914A"),
            BorderBrush = Palette.Brush("#44E8914A"),
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(99),
            Padding = new Thickness(9, 4),
            HorizontalAlignment = HorizontalAlignment.Left,
            Child = _unitNoteText,
        };
        tempo.Children.Add(unitBadge);

        var tapButton = Ui.Btn("Tap 测速", "onDark", "activity", onClick: HandleTap, automationId: "rhythm-tap");
        AutomationProperties.SetName(tapButton, "Tap tempo，连续点按测速度");
        _tapHint = Ui.T("连续点按 2 次以上，测出你的速度", 10, Palette.OnDarkMuted, lineHeight: 1.5);
        AutomationProperties.SetAutomationId(_tapHint, "rhythm-tap-hint");
        _tapHint.VerticalAlignment = VerticalAlignment.Center;
        var tapRow = new Grid { ColumnDefinitions = new ColumnDefinitions("Auto,*"), ColumnSpacing = 10 };
        Grid.SetColumn(tapButton, 0);
        Grid.SetColumn(_tapHint, 1);
        tapRow.Children.Add(tapButton);
        tapRow.Children.Add(_tapHint);
        tempo.Children.Add(tapRow);

        var tempoPanel = new Border
        {
            CornerRadius = new CornerRadius(18),
            Padding = new Thickness(16, 13, 16, 14),
            Background = DarkBrush(),
            BorderBrush = Palette.Brush("#22F7F2E7"),
            BorderThickness = new Thickness(1),
            Child = tempo,
        };

        // ---- Pulse rail --------------------------------------------------
        _barText = Ui.T("第 1 小节", 10, Palette.AmberInk, FontWeight.Bold, wrap: false);
        AutomationProperties.SetAutomationId(_barText, "rhythm-bar");
        var barChip = new Border
        {
            Background = Palette.Brush(Palette.AmberSoft),
            CornerRadius = new CornerRadius(99),
            Padding = new Thickness(9, 4),
            Child = _barText,
            VerticalAlignment = VerticalAlignment.Center,
        };
        _readout = Ui.T("等待开始", 10.5, Palette.Muted, FontWeight.SemiBold, wrap: false);
        AutomationProperties.SetAutomationId(_readout, "rhythm-readout");
        var pulseHead = new Grid { ColumnDefinitions = new ColumnDefinitions("Auto,*,Auto,Auto"), ColumnSpacing = 8 };
        var pulseEyebrow = Ui.Eyebrow("Pulse · 拍点", plain: true);
        Grid.SetColumn(pulseEyebrow, 0);
        Grid.SetColumn(barChip, 2);
        Grid.SetColumn(_readout, 3);
        pulseHead.Children.Add(pulseEyebrow);
        pulseHead.Children.Add(barChip);
        pulseHead.Children.Add(_readout);

        _beatsPanel = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = 5,
            HorizontalAlignment = HorizontalAlignment.Center,
            Margin = new Thickness(0, 3, 0, 0),
        };
        AutomationProperties.SetAutomationId(_beatsPanel, "rhythm-beats");
        _subPulsePanel = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = 5,
            HorizontalAlignment = HorizontalAlignment.Center,
            IsVisible = false,
        };
        AutomationProperties.SetAutomationId(_subPulsePanel, "rhythm-subpulse");
        _accentHint = Ui.T("重音落在第 1 拍", 9.5, Palette.Muted, lineHeight: 1.5, alignment: TextAlignment.Center);
        AutomationProperties.SetAutomationId(_accentHint, "rhythm-accent-hint");

        var pulseContent = Ui.VStack(8, pulseHead, _beatsPanel, _subPulsePanel, _accentHint);
        var pulsePanel = new Border
        {
            Background = Palette.Brush(Palette.PaperSoft),
            BorderBrush = Palette.Brush(Palette.Line),
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(16),
            Padding = new Thickness(12, 11),
            Child = pulseContent,
        };

        // ---- Time signature + subdivision --------------------------------
        var controls = new AdaptiveGrid
        {
            MinItemWidth = 250,
            MaxColumns = 2,
            ColumnSpacing = 16,
            RowSpacing = 12,
        };
        controls.Children.Add(BuildSignatureControl());
        controls.Children.Add(BuildSubdivisionControl());

        // ---- Accent switch row -------------------------------------------
        _accentTrack = new Border
        {
            Width = 34,
            Height = 19,
            CornerRadius = new CornerRadius(10),
            Background = Palette.Brush(Palette.Forest),
            Child = _accentThumb = new Border
            {
                Width = 13,
                Height = 13,
                CornerRadius = new CornerRadius(7),
                Background = Palette.Brush(Palette.Amber),
                VerticalAlignment = VerticalAlignment.Center,
                HorizontalAlignment = HorizontalAlignment.Right,
                Margin = new Thickness(3, 0),
            },
        };
        _accentStateText = Ui.T("开", 9.5, Palette.Muted, FontWeight.Bold, wrap: false);
        _accentButton = new Button
        {
            Background = Palette.Brush(Palette.SurfaceStrong),
            BorderBrush = Palette.Brush(Palette.LineStrong),
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(99),
            Padding = new Thickness(9, 6, 11, 6),
            Content = Ui.HStack(7, _accentTrack, Ui.T("重音强调", 11.5, Palette.InkSoft, FontWeight.Bold, wrap: false), _accentStateText),
            HorizontalContentAlignment = HorizontalAlignment.Center,
            VerticalContentAlignment = VerticalAlignment.Center,
            Cursor = new Cursor(StandardCursorType.Hand),
            Focusable = true,
        };
        AutomationProperties.SetName(_accentButton, "重音强调开关");
        AutomationProperties.SetAutomationId(_accentButton, "rhythm-accent");
        _accentButton.Click += (_, _) => ToggleAccent();

        var accentNote = Ui.T("开启后，重拍会用更高、更响的点击声提醒你。", 10, Palette.Muted, lineHeight: 1.5, maxWidth: 380);
        accentNote.VerticalAlignment = VerticalAlignment.Center;
        var accentRow = new FlowPanel { HorizontalSpacing = 10, VerticalSpacing = 6 };
        accentRow.Children.Add(_accentButton);
        accentRow.Children.Add(accentNote);

        // ---- Transport ---------------------------------------------------
        _startIcon = new IconControl("play", 16, Palette.Forest, true);
        _startLabel = Ui.T("开始节拍", 14, Palette.Forest, FontWeight.Bold, wrap: false);
        _startButton = new Button
        {
            Content = Ui.HStack(8, _startIcon, _startLabel),
            Background = Palette.Brush(Palette.Amber),
            BorderThickness = new Thickness(0),
            CornerRadius = new CornerRadius(99),
            MinHeight = 52,
            MinWidth = 168,
            Padding = new Thickness(20, 12),
            HorizontalContentAlignment = HorizontalAlignment.Center,
            VerticalContentAlignment = VerticalAlignment.Center,
            HorizontalAlignment = HorizontalAlignment.Left,
            Cursor = new Cursor(StandardCursorType.Hand),
            Focusable = true,
        };
        AutomationProperties.SetAutomationId(_startButton, "rhythm-start");
        AutomationProperties.SetName(_startButton, "开始节拍器");
        _startButton.Click += (_, _) => ToggleMetronome();
        _startButton.PointerEntered += (_, _) => _startButton.Background = Palette.Brush(_isRunning ? Palette.Forest2 : "#F0A15D");
        _startButton.PointerExited += (_, _) => _startButton.Background = Palette.Brush(_isRunning ? Palette.Forest : Palette.Amber);

        var kbdHint = Ui.HStack(6, Keycap("Space"), Ui.T("开始 / 停止", 9.5, Palette.Muted, wrap: false));
        var transportLeft = Ui.VStack(7, _startButton, kbdHint);
        transportLeft.HorizontalAlignment = HorizontalAlignment.Left;

        _timerValue = Ui.Display("00:00", 28, Palette.Ink, lineHeight: 1.05);
        AutomationProperties.SetAutomationId(_timerValue, "rhythm-elapsed");
        _timerNote = Ui.T("满 5 秒自动记入档案", 9.5, Palette.Muted, wrap: false);
        AutomationProperties.SetAutomationId(_timerNote, "rhythm-elapsed-note");
        var timerBlock = Ui.VStack(2,
            Ui.HStack(5, new IconControl("clock", 12, Palette.Muted), Ui.T("本次练习", 10, Palette.Muted, FontWeight.Bold, wrap: false)),
            _timerValue,
            _timerNote);
        timerBlock.HorizontalAlignment = HorizontalAlignment.Right;
        timerBlock.VerticalAlignment = VerticalAlignment.Center;

        var transport = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto"), ColumnSpacing = 12 };
        Grid.SetColumn(transportLeft, 0);
        Grid.SetColumn(timerBlock, 1);
        transport.Children.Add(transportLeft);
        transport.Children.Add(timerBlock);

        var root = Ui.VStack(13, cardHead, tempoPanel, pulsePanel, controls, accentRow, Ui.Divider(1, 0), transport);
        var card = Ui.Card(root, padding: 18, radius: 22, shadow: true);
        AutomationProperties.SetAutomationId(card, "rhythm-metronome");
        return card;
    }

    private Control BuildSignatureControl()
    {
        var grid = new Grid { ColumnDefinitions = new ColumnDefinitions("*,*,*,*"), ColumnSpacing = 2 };
        for (var i = 0; i < Signatures.Length; i += 1)
        {
            var signature = Signatures[i];
            var index = i;
            var (button, main, sub) = CreateSegButton(
                signature.Id,
                signature.Cn,
                $"拍号 {signature.Id}，{signature.Cn}",
                () => SetSignature(index),
                $"rhythm-ts-{signature.Id.Replace('/', '-')}");
            _signatureRefs.Add(new SegRefs { Button = button, Main = main, Sub = sub, Value = i });
            Grid.SetColumn(button, i);
            grid.Children.Add(button);
        }
        var wrap = new Border
        {
            Background = Palette.Brush(Palette.PaperDeep),
            CornerRadius = new CornerRadius(15),
            Padding = new Thickness(4),
            Child = grid,
        };
        return Ui.VStack(6, ControlHead("拍号", "Time Signature"), wrap);
    }

    private Control BuildSubdivisionControl()
    {
        var grid = new Grid { ColumnDefinitions = new ColumnDefinitions("*,*,*,*"), ColumnSpacing = 2 };
        for (var i = 0; i < Subdivisions.Length; i += 1)
        {
            var item = Subdivisions[i];
            var value = item.Value;
            var (button, main, sub) = CreateSegButton(
                item.Label,
                item.Hint,
                $"细分 {item.Label}，{item.Hint}",
                () => SetSubdivision(value),
                $"rhythm-subdivision-{value}");
            _subdivisionRefs.Add(new SegRefs { Button = button, Main = main, Sub = sub, Value = value });
            Grid.SetColumn(button, i);
            grid.Children.Add(button);
        }
        var wrap = new Border
        {
            Background = Palette.Brush(Palette.PaperDeep),
            CornerRadius = new CornerRadius(15),
            Padding = new Thickness(4),
            Child = grid,
        };
        return Ui.VStack(6, ControlHead("细分", "Subdivision"), wrap);
    }

    private static Control ControlHead(string label, string note)
    {
        var row = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto") };
        var left = Ui.T(label, 10.5, Palette.Muted, FontWeight.Bold, wrap: false, letterSpacing: 0.8);
        var right = Ui.T(note, 9, Palette.MutedLight, FontWeight.SemiBold, wrap: false, letterSpacing: 0.3);
        Grid.SetColumn(left, 0);
        Grid.SetColumn(right, 1);
        row.Children.Add(left);
        row.Children.Add(right);
        return row;
    }

    private static (Button Button, TextBlock Main, TextBlock Sub) CreateSegButton(
        string main,
        string sub,
        string ariaName,
        Action onClick,
        string automationId)
    {
        var mainText = Ui.T(main, 12.5, Palette.InkSoft, FontWeight.Bold, wrap: false, alignment: TextAlignment.Center);
        var subText = Ui.T(sub, 9, Palette.MutedLight, wrap: false, alignment: TextAlignment.Center);
        var content = Ui.VStack(1, mainText, subText);
        content.HorizontalAlignment = HorizontalAlignment.Stretch;
        var button = new Button
        {
            Background = Palette.Brush(Palette.Transparent),
            BorderThickness = new Thickness(0),
            CornerRadius = new CornerRadius(11),
            Padding = new Thickness(4, 7),
            MinHeight = 48,
            Content = content,
            HorizontalAlignment = HorizontalAlignment.Stretch,
            HorizontalContentAlignment = HorizontalAlignment.Center,
            VerticalContentAlignment = VerticalAlignment.Center,
            Cursor = new Cursor(StandardCursorType.Hand),
            Focusable = true,
        };
        AutomationProperties.SetName(button, ariaName);
        AutomationProperties.SetAutomationId(button, automationId);
        button.Click += (_, _) => onClick();
        return (button, mainText, subText);
    }

    private static void ApplySegState(SegRefs seg, bool active)
    {
        seg.Button.Background = Palette.Brush(active ? Palette.Forest : Palette.Transparent);
        seg.Main.Foreground = Palette.Brush(active ? Palette.Cream : Palette.InkSoft);
        seg.Sub.Foreground = Palette.Brush(active ? "#B8F7F2E7" : Palette.Muted);
    }

    // ------------------------------------------------------------------
    //  Aside cards
    // ------------------------------------------------------------------

    private Control BuildPresetsCard()
    {
        var head = AsideHead("Tempo Presets", "activity", Palette.AmberSoft, Palette.AmberDeep);
        var list = new StackPanel { Spacing = 8 };
        foreach (var preset in Presets)
        {
            var number = Ui.Display(preset.Bpm.ToString(), 27, Palette.Ink, lineHeight: 1);
            var label = Ui.T(preset.Label, 12.5, Palette.Ink, FontWeight.Bold, wrap: false);
            var sub = Ui.T(preset.En, 9.5, Palette.MutedLight, FontWeight.Bold, wrap: false);
            var desc = Ui.T(preset.Desc, 10, Palette.Muted, lineHeight: 1.5);
            var labelRow = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 6 };
            labelRow.Children.Add(label);
            labelRow.Children.Add(sub);
            var copy = Ui.VStack(1, labelRow, desc);
            copy.VerticalAlignment = VerticalAlignment.Center;
            var icon = new IconControl("chevron-right", 15, Palette.MutedLight);
            icon.VerticalAlignment = VerticalAlignment.Center;

            var content = new Grid { ColumnDefinitions = new ColumnDefinitions("Auto,*,Auto"), ColumnSpacing = 10 };
            Grid.SetColumn(number, 0);
            Grid.SetColumn(copy, 1);
            Grid.SetColumn(icon, 2);
            content.Children.Add(number);
            content.Children.Add(copy);
            content.Children.Add(icon);

            var button = new Button
            {
                Background = Palette.Brush(Palette.SurfaceStrong),
                BorderBrush = Palette.Brush(Palette.Line),
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(14),
                Padding = new Thickness(11, 9),
                Content = content,
                HorizontalAlignment = HorizontalAlignment.Stretch,
                HorizontalContentAlignment = HorizontalAlignment.Stretch,
                VerticalContentAlignment = VerticalAlignment.Center,
                Cursor = new Cursor(StandardCursorType.Hand),
                Focusable = true,
            };
            var bpm = preset.Bpm;
            button.Click += (_, _) => SetBpm(bpm);
            AutomationProperties.SetName(button, $"速度预设 {preset.Bpm} BPM，{preset.Label}");
            AutomationProperties.SetAutomationId(button, $"rhythm-preset-{preset.Bpm}");
            _presetRefs.Add(new PresetRefs { Bpm = bpm, Button = button, Number = number, Sub = sub, Icon = icon });
            list.Children.Add(button);
        }

        var body = Ui.VStack(9,
            head,
            Ui.Display("从哪个速度开始？", 20, lineHeight: 1.28),
            list,
            Ui.T("点击即可切换速度；运行中会从第 1 拍重新开始。", 10, Palette.Muted, lineHeight: 1.55));
        return Ui.Card(body, padding: 18, radius: 22);
    }

    private static Control BuildTipsCard()
    {
        var head = AsideHead("Practice Tips", "sparkles", Palette.Sage, Palette.SageDeep);
        var list = new StackPanel { Spacing = 10 };
        for (var i = 0; i < Tips.Length; i += 1)
        {
            var tip = Tips[i];
            var num = new Border
            {
                Width = 20,
                Height = 20,
                CornerRadius = new CornerRadius(10),
                Background = Palette.Brush(Palette.AmberSoft),
                Child = Ui.T((i + 1).ToString(), 9, Palette.AmberInk, FontWeight.Bold, wrap: false, alignment: TextAlignment.Center),
                VerticalAlignment = VerticalAlignment.Top,
            };
            var copy = Ui.VStack(1,
                Ui.T(tip.Title, 11.5, Palette.Ink, FontWeight.Bold, lineHeight: 1.5),
                Ui.T(tip.Body, 10.5, Palette.Muted, lineHeight: 1.65));
            var row = new Grid { ColumnDefinitions = new ColumnDefinitions("Auto,*"), ColumnSpacing = 8 };
            Grid.SetColumn(num, 0);
            Grid.SetColumn(copy, 1);
            row.Children.Add(num);
            row.Children.Add(copy);
            list.Children.Add(row);
        }

        var body = Ui.VStack(9, head, Ui.Display("练习提示", 20, lineHeight: 1.28), list);
        return Ui.Card(body, padding: 18, radius: 22);
    }

    private Control BuildNoteCard()
    {
        var iconWrap = new Border
        {
            Width = 30,
            Height = 30,
            CornerRadius = new CornerRadius(10),
            Background = Palette.Brush("#1FE8914A"),
            Child = new IconControl("music", 15, Palette.Amber),
            VerticalAlignment = VerticalAlignment.Center,
        };
        var head = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto") };
        var eyebrow = Ui.Eyebrow("Rhythm Notes", Palette.OnDarkMuted);
        Grid.SetColumn(eyebrow, 0);
        Grid.SetColumn(iconWrap, 1);
        head.Children.Add(eyebrow);
        head.Children.Add(iconWrap);

        _noteHost = new ContentControl();
        var body = Ui.VStack(9, head, _noteHost);
        var card = new Border
        {
            CornerRadius = new CornerRadius(22),
            Padding = new Thickness(18),
            Background = DarkBrush(),
            BorderBrush = Palette.Brush("#22F7F2E7"),
            BorderThickness = new Thickness(1),
            Child = body,
        };
        AutomationProperties.SetAutomationId(card, "rhythm-note");
        return card;
    }

    private Control BuildStatsCard()
    {
        var head = AsideHead("Rhythm Log", "clock", Palette.ForestSoft, Palette.Forest);

        var grid = new Grid
        {
            ColumnDefinitions = new ColumnDefinitions("*,*,*"),
            ColumnSpacing = 7,
        };
        _statSessions = Ui.Display("0", 21, Palette.Ink, lineHeight: 1.1);
        _statBest = Ui.Display("—", 21, Palette.Ink, lineHeight: 1.1);
        _statToday = Ui.Display("0", 21, Palette.Ink, lineHeight: 1.1);
        _statTodayUnit = Ui.T("分钟", 9, Palette.Muted, FontWeight.Bold, wrap: false);

        grid.Children.Add(StatCell("已练次数", _statSessions, Ui.T("次", 9, Palette.Muted, FontWeight.Bold, wrap: false), 0));
        grid.Children.Add(StatCell("最佳速度", _statBest, Ui.T("BPM", 9, Palette.Muted, FontWeight.Bold, wrap: false), 1));
        grid.Children.Add(StatCell("今日节奏", _statToday, _statTodayUnit, 2));

        var body = Ui.VStack(9,
            head,
            Ui.Display("练习记录", 20, lineHeight: 1.28),
            grid,
            Ui.T("每次停止时，练习满 5 秒就会自动记入练习档案。", 10, Palette.Muted, lineHeight: 1.55));
        var card = Ui.Card(body, padding: 18, radius: 22);
        AutomationProperties.SetAutomationId(card, "rhythm-stats");
        return card;
    }

    private static Border StatCell(string label, TextBlock value, TextBlock unit, int column)
    {
        var valueRow = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 3 };
        valueRow.Children.Add(value);
        unit.VerticalAlignment = VerticalAlignment.Bottom;
        unit.Margin = new Thickness(0, 0, 0, 2);
        valueRow.Children.Add(unit);
        var cell = new Border
        {
            Background = Palette.Brush(Palette.PaperSoft),
            CornerRadius = new CornerRadius(12),
            Padding = new Thickness(9, 8),
            Child = Ui.VStack(1, Ui.T(label, 9.5, Palette.Muted, FontWeight.Bold, wrap: false), valueRow),
        };
        Grid.SetColumn(cell, column);
        return cell;
    }

    private static Control AsideHead(string eyebrow, string icon, string iconBg, string iconColor)
    {
        var iconWrap = new Border
        {
            Width = 30,
            Height = 30,
            CornerRadius = new CornerRadius(10),
            Background = Palette.Brush(iconBg),
            Child = new IconControl(icon, 15, iconColor),
            VerticalAlignment = VerticalAlignment.Center,
        };
        var head = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto") };
        var label = Ui.Eyebrow(eyebrow);
        Grid.SetColumn(label, 0);
        Grid.SetColumn(iconWrap, 1);
        head.Children.Add(label);
        head.Children.Add(iconWrap);
        return head;
    }

    // ------------------------------------------------------------------
    //  Refresh helpers
    // ------------------------------------------------------------------

    private void RefreshAll()
    {
        RefreshBpm();
        RefreshSignature();
        RefreshSubdivision();
        RefreshAccent();
        RefreshPulse();
        RefreshTransport();
        RefreshTimer();
        RefreshNote();
        RefreshPresets();
        RefreshStats();
    }

    private void SyncSlider()
    {
        _syncingBpm = true;
        _slider.Value = _bpm;
        _syncingBpm = false;
    }

    private void RefreshBpm()
    {
        _bpmNumber.Text = _bpm.ToString();
        var mark = TempoMarks.First(entry => _bpm <= entry.Max);
        _tempoEn.Text = mark.En;
        _tempoCn.Text = mark.Cn;
        _tempoNote.Text = mark.Note;
        _minusButton.IsEnabled = _bpm > MinBpm;
        _minusButton.Opacity = _bpm > MinBpm ? 1 : 0.45;
        _plusButton.IsEnabled = _bpm < MaxBpm;
        _plusButton.Opacity = _bpm < MaxBpm ? 1 : 0.45;
        SyncSlider();
    }

    private void RefreshSignature()
    {
        foreach (var seg in _signatureRefs) ApplySegState(seg, seg.Value == _signatureIndex);
        var signature = CurrentSignature;
        _unitNoteText.Text = signature.Id == "6/8"
            ? "6/8 · 八分音符 = BPM"
            : $"{signature.Id} · 四分音符 = BPM";
        RefreshBeatDots();
        RefreshPulse();
        RefreshAccentHint();
        RefreshNote();
    }

    private void RefreshSubdivision()
    {
        foreach (var seg in _subdivisionRefs) ApplySegState(seg, seg.Value == _subdivision);
        RefreshSubDots();
        RefreshPulse();
        RefreshAccentHint();
        RefreshNote();
    }

    private void RefreshAccent()
    {
        _accentTrack.Background = Palette.Brush(_accentEnabled ? Palette.Forest : Palette.LineStrong);
        _accentThumb.Background = Palette.Brush(_accentEnabled ? Palette.Amber : Palette.SurfaceStrong);
        _accentThumb.HorizontalAlignment = _accentEnabled ? HorizontalAlignment.Right : HorizontalAlignment.Left;
        _accentStateText.Text = _accentEnabled ? "开" : "关";
        _accentButton.Background = Palette.Brush(_accentEnabled ? Palette.SurfaceStrong : Palette.Surface);
        _accentButton.BorderBrush = Palette.Brush(_accentEnabled ? Palette.LineStrong : Palette.Line);
    }

    private void RefreshAccentHint()
    {
        var signature = CurrentSignature;
        if (!_accentEnabled)
        {
            _accentHint.Text = "重音强调已关闭，所有拍点使用同一种音色";
            return;
        }
        var beats = string.Join("、", signature.Accents.Select(index => index + 1));
        _accentHint.Text = signature.Id == "6/8"
            ? $"重音落在第 {beats} 拍（听成 2 组 × 3：强 · 弱 · 弱 | 次强 · 弱 · 弱）"
            : $"重音落在第 {beats} 拍";
    }

    private void RefreshBeatDots()
    {
        _beatsPanel.Children.Clear();
        _beatDots.Clear();
        var signature = CurrentSignature;
        for (var i = 0; i < signature.Beats; i += 1)
        {
            var accent = _accentEnabled && signature.Accents.Contains(i);
            var number = Ui.T((i + 1).ToString(), 12.5, Palette.Muted, FontWeight.Bold, wrap: false, alignment: TextAlignment.Center);
            var circle = new Border
            {
                Width = 38,
                Height = 38,
                CornerRadius = new CornerRadius(19),
                BorderThickness = new Thickness(1),
                Background = Palette.Brush(Palette.SurfaceStrong),
                BorderBrush = Palette.Brush(Palette.Line),
                Child = number,
                VerticalAlignment = VerticalAlignment.Center,
            };
            var item = new Border
            {
                Child = circle,
                VerticalAlignment = VerticalAlignment.Center,
                Margin = signature.Id == "6/8" && i == 3 ? new Thickness(8, 0, 0, 0) : new Thickness(0),
            };
            _beatDots.Add(new BeatDotRefs { Index = i, Accent = accent, Circle = circle, Number = number });
            _beatsPanel.Children.Add(item);
        }
        UpdateBeatColors();
    }

    private void UpdateBeatColors()
    {
        foreach (var dot in _beatDots)
        {
            var active = dot.Index == _currentBeat;
            if (active)
            {
                dot.Circle.Background = Palette.Brush(dot.Accent ? Palette.Amber : Palette.Forest);
                dot.Circle.BorderBrush = Palette.Brush(dot.Accent ? Palette.Amber : Palette.Forest);
                dot.Number.Foreground = Palette.Brush(dot.Accent ? Palette.Forest : Palette.Cream);
            }
            else if (dot.Accent)
            {
                dot.Circle.Background = Palette.Brush(Palette.AmberSoft);
                dot.Circle.BorderBrush = Palette.Brush(Palette.Amber);
                dot.Number.Foreground = Palette.Brush(Palette.AmberInk);
            }
            else
            {
                dot.Circle.Background = Palette.Brush(Palette.SurfaceStrong);
                dot.Circle.BorderBrush = Palette.Brush(Palette.Line);
                dot.Number.Foreground = Palette.Brush(Palette.Muted);
            }
        }
    }

    private void RefreshSubDots()
    {
        _subDots.Clear();
        _subPulsePanel.Children.Clear();
        if (_subdivision <= 1)
        {
            _subPulsePanel.IsVisible = false;
            return;
        }
        _subPulsePanel.IsVisible = true;
        var label = Ui.T("子拍", 9, Palette.Muted, FontWeight.Bold, wrap: false);
        label.VerticalAlignment = VerticalAlignment.Center;
        label.Margin = new Thickness(0, 0, 2, 0);
        _subPulsePanel.Children.Add(label);
        for (var i = 0; i < _subdivision; i += 1)
        {
            var dot = new Border
            {
                Width = 7,
                Height = 7,
                CornerRadius = new CornerRadius(4),
                Background = Palette.Brush(Palette.PaperDeep),
                VerticalAlignment = VerticalAlignment.Center,
            };
            _subDots.Add(dot);
            _subPulsePanel.Children.Add(dot);
        }
        UpdateSubColors();
    }

    private void UpdateSubColors()
    {
        for (var i = 0; i < _subDots.Count; i += 1)
        {
            var on = _isRunning && _currentBeat >= 0 && i == _currentSub;
            _subDots[i].Background = Palette.Brush(on ? Palette.Amber : Palette.PaperDeep);
            _subDots[i].Width = on ? 9 : 7;
            _subDots[i].Height = on ? 9 : 7;
            _subDots[i].CornerRadius = new CornerRadius(on ? 5 : 4);
        }
    }

    private void ApplyBeat(int beat, int sub, int bar)
    {
        _currentBeat = beat;
        _currentSub = sub;
        _bar = bar;
        UpdateBeatColors();
        UpdateSubColors();
        _barText.Text = $"第 {bar} 小节";
        if (beat < 0)
        {
            _readout.Text = _isRunning ? "准备…" : "等待开始";
        }
        else if (_subdivision > 1 && sub >= 0)
        {
            _readout.Text = $"第 {beat + 1} 拍 · 子拍 {sub + 1}/{_subdivision}";
        }
        else
        {
            _readout.Text = $"第 {beat + 1} 拍";
        }
    }

    private void RefreshPulse()
    {
        ApplyBeat(_currentBeat, _currentSub, _bar);
    }

    private void RefreshTransport()
    {
        _statusText.Text = _isRunning ? "正在打拍" : "已停止";
        _statusText.Foreground = Palette.Brush(_isRunning ? Palette.AmberInk : Palette.Muted);
        _statusDot.Background = Palette.Brush(_isRunning ? Palette.Amber : Palette.MutedLight);
        _statusPill.Background = Palette.Brush(_isRunning ? Palette.AmberSoft : Palette.PaperDeep);

        if (_isRunning)
        {
            _startButton.Background = Palette.Brush(Palette.Forest);
            _startIcon.IconName = "square";
            _startIcon.Color = Palette.Amber;
            _startIcon.Filled = true;
            _startLabel.Text = "停止";
            _startLabel.Foreground = Palette.Brush(Palette.Cream);
            AutomationProperties.SetName(_startButton, "停止节拍器");
        }
        else
        {
            _startButton.Background = Palette.Brush(Palette.Amber);
            _startIcon.IconName = "play";
            _startIcon.Color = Palette.Forest;
            _startIcon.Filled = true;
            _startLabel.Text = "开始节拍";
            _startLabel.Foreground = Palette.Brush(Palette.Forest);
            AutomationProperties.SetName(_startButton, "开始节拍器");
        }
        _startIcon.InvalidateVisual();
    }

    private void RefreshTimer()
    {
        _timerValue.Text = FormatClock(_elapsedSeconds);
        if (_isRunning)
            _timerNote.Text = _elapsedSeconds >= RecordMinSeconds ? "停止后自动记入档案" : "满 5 秒后停止即记录";
        else if (_lastRecorded)
            _timerNote.Text = "本次练习已记入档案";
        else if (_elapsedSeconds > 0)
            _timerNote.Text = "未满 5 秒，未记录";
        else
            _timerNote.Text = "满 5 秒自动记入档案";
    }

    private void RefreshNote()
    {
        var (title, body, pattern, caption) = NoteFor(CurrentSignature.Id, _subdivision);
        var dots = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 5, VerticalAlignment = VerticalAlignment.Center };
        foreach (var value in pattern)
        {
            dots.Children.Add(new Border
            {
                Width = 9,
                Height = 9,
                CornerRadius = new CornerRadius(5),
                Background = Palette.Brush(value == 2 ? Palette.Amber : "#55F7F2E7"),
                VerticalAlignment = VerticalAlignment.Center,
            });
        }
        var captionText = Ui.T(caption, 10, Palette.OnDarkMuted, FontWeight.SemiBold, wrap: false);
        captionText.VerticalAlignment = VerticalAlignment.Center;
        var patternRow = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8 };
        patternRow.Children.Add(dots);
        patternRow.Children.Add(captionText);

        _noteHost.Content = Ui.VStack(8,
            Ui.Display(title, 19, Palette.Cream, lineHeight: 1.32),
            patternRow,
            Ui.T(body, 10.5, Palette.OnDarkMuted, lineHeight: 1.72));
    }

    private void RefreshPresets()
    {
        foreach (var preset in _presetRefs)
        {
            var active = preset.Bpm == _bpm;
            preset.Button.Background = Palette.Brush(active ? Palette.AmberSoft : Palette.SurfaceStrong);
            preset.Button.BorderBrush = Palette.Brush(active ? Palette.Amber : Palette.Line);
            preset.Number.Foreground = Palette.Brush(active ? Palette.AmberInk : Palette.Ink);
            preset.Sub.Foreground = Palette.Brush(active ? Palette.AmberInk : Palette.MutedLight);
            preset.Icon.IconName = active ? "check" : "chevron-right";
            preset.Icon.Color = active ? Palette.AmberInk : Palette.MutedLight;
            preset.Icon.InvalidateVisual();
        }
    }

    private void RefreshStats()
    {
        var state = _services.State;
        var rhythm = state.RhythmProgress;
        var today = DateHelpers.ToDateKey();
        var todaySeconds = state.Sessions
            .Where(session => session.Type == SessionType.Rhythm && session.Date == today)
            .Sum(session => Math.Max(0, session.Seconds));

        _statSessions.Text = rhythm.Sessions.ToString();
        _statBest.Text = rhythm.BestBpm > 0 ? rhythm.BestBpm.ToString() : "—";
        if (todaySeconds <= 0)
        {
            _statToday.Text = "0";
            _statTodayUnit.Text = "分钟";
        }
        else if (todaySeconds < 60)
        {
            _statToday.Text = Math.Round(todaySeconds).ToString(CultureInfo.InvariantCulture);
            _statTodayUnit.Text = "秒";
        }
        else
        {
            _statToday.Text = Math.Round(todaySeconds / 60.0, 1).ToString("0.#", CultureInfo.InvariantCulture);
            _statTodayUnit.Text = "分钟";
        }

        _headerBestText.Text = $"最佳 {(rhythm.BestBpm > 0 ? $"{rhythm.BestBpm} BPM" : "—")}";
        _headerSessionsText.Text = $"已练 {rhythm.Sessions} 次";
    }

    private static (string Title, string Body, int[] Pattern, string Caption) NoteFor(string signatureId, int subdivision)
    {
        if (signatureId == "6/8") return RhythmNotes[0];
        if (subdivision == 3) return RhythmNotes[1];
        if (subdivision == 4) return RhythmNotes[2];
        if (signatureId == "3/4") return RhythmNotes[3];
        if (signatureId == "2/4") return RhythmNotes[4];
        return RhythmNotes[5];
    }

    private static string FormatClock(int seconds)
    {
        var safe = Math.Max(0, seconds);
        return $"{safe / 60:00}:{safe % 60:00}";
    }

    private static string MinutesText(int seconds)
    {
        var minutes = seconds / 60.0;
        var rounded = seconds < 60 ? Math.Max(0.1, Math.Round(minutes, 1)) : Math.Round(minutes, 1);
        return rounded.ToString("0.#", CultureInfo.InvariantCulture);
    }

    // ------------------------------------------------------------------
    //  Controls: BPM / signature / subdivision / accent
    // ------------------------------------------------------------------

    private void SetBpm(int value, bool fromSlider = false)
    {
        var next = Math.Clamp(value, MinBpm, MaxBpm);
        if (next == _bpm)
        {
            if (!fromSlider) SyncSlider();
            RefreshBpm();
            return;
        }
        _bpm = next;
        if (!fromSlider) SyncSlider();
        if (_isRunning) RestartLoop();
        RefreshBpm();
        RefreshPresets();
    }

    private void SetSignature(int index)
    {
        var next = Math.Clamp(index, 0, Signatures.Length - 1);
        if (next == _signatureIndex) return;
        _signatureIndex = next;
        if (_isRunning) RestartLoop();
        RefreshSignature();
    }

    private void SetSubdivision(int value)
    {
        var next = Math.Clamp(value, 1, 4);
        if (next == _subdivision) return;
        _subdivision = next;
        if (_isRunning) RestartLoop();
        RefreshSubdivision();
    }

    private void ToggleAccent()
    {
        _accentEnabled = !_accentEnabled;
        if (_isRunning) RestartLoop();
        RefreshAccent();
        RefreshBeatDots();
        RefreshPulse();
        RefreshAccentHint();
    }

    // ------------------------------------------------------------------
    //  Tap tempo
    // ------------------------------------------------------------------

    private void HandleTap()
    {
        var now = Environment.TickCount64;
        if (_tapTicks.Count > 0 && now - _tapTicks[^1] > 2000) _tapTicks.Clear();
        _tapTicks.Add(now);
        if (_tapTicks.Count > 5) _tapTicks.RemoveRange(0, _tapTicks.Count - 5);

        _tapTimer.Stop();
        _tapTimer.Start();

        if (_tapTicks.Count >= 2)
        {
            double total = 0;
            for (var i = 1; i < _tapTicks.Count; i += 1) total += _tapTicks[i] - _tapTicks[i - 1];
            var average = total / (_tapTicks.Count - 1);
            var raw = (int)Math.Round(60000.0 / Math.Max(1, average));
            var clamped = Math.Clamp(raw, MinBpm, MaxBpm);
            SetBpm(clamped);
            var intervals = Math.Min(_tapTicks.Count - 1, 4);
            _tapHint.Text = $"≈ {clamped} BPM · 取最近 {intervals} 个间隔平均" +
                            (raw != clamped ? $"（原始 {raw}，已限制在 {MinBpm}–{MaxBpm}）" : string.Empty);
        }
        else
        {
            _tapHint.Text = "再点一下，马上算出 BPM";
        }
    }

    private void ResetTap()
    {
        _tapTimer.Stop();
        _tapTicks.Clear();
        _tapHint.Text = "连续点按 2 次以上，测出你的速度";
    }

    // ------------------------------------------------------------------
    //  Metronome transport
    // ------------------------------------------------------------------

    private AudioClip BuildMetronomeClip()
    {
        var signature = CurrentSignature;
        var accents = _accentEnabled ? signature.Accents : Array.Empty<int>();
        return _services.Synth.RenderMetronomeBar(signature.Beats, _subdivision, _bpm, accents);
    }

    private void StartMetronome()
    {
        if (_isRunning) return;
        _services.StopAudio();

        _lastRecorded = false;
        _elapsedSeconds = 0;
        _currentBeat = -1;
        _currentSub = -1;
        _bar = 1;

        var clip = BuildMetronomeClip();
        _sessionClock.Restart();
        _beatClock.Restart();
        _isRunning = true;
        _services.PlayClip(clip, loop: true);
        _timer.Start();
        ApplyBeat(0, 0, 1);
        RefreshTransport();
        RefreshTimer();
    }

    private void StopMetronome()
    {
        if (!_isRunning) return;
        _timer.Stop();
        _services.StopAudio();
        _beatClock.Stop();
        _sessionClock.Stop();
        _isRunning = false;

        var seconds = Math.Max(0, (int)Math.Round(_sessionClock.Elapsed.TotalSeconds));
        _elapsedSeconds = seconds;
        _lastRecorded = false;
        ApplyBeat(-1, -1, 1);

        if (seconds >= RecordMinSeconds)
        {
            var session = _services.Store.RecordRhythm(seconds, _bpm);
            if (session is not null)
            {
                _lastRecorded = true;
                _services.Toast($"已记录 {MinutesText(seconds)} 分钟节奏练习");
            }
        }

        RefreshTransport();
        RefreshTimer();
        RefreshStats();
    }

    private void ToggleMetronome()
    {
        if (_isRunning) StopMetronome();
        else StartMetronome();
    }

    /// <summary>Stop the old loop and start the new one from beat 1 without losing practice time.</summary>
    private void RestartLoop()
    {
        if (!_isRunning) return;
        _services.StopAudio();
        var clip = BuildMetronomeClip();
        _services.PlayClip(clip, loop: true);
        _beatClock.Restart();
        ApplyBeat(0, 0, 1);
    }

    private void OnTick()
    {
        if (!_isRunning) return;
        var signature = CurrentSignature;
        var beatSeconds = 60.0 / _bpm;
        var position = _beatClock.Elapsed.TotalSeconds / beatSeconds;
        var beat = ((int)Math.Floor(position)) % signature.Beats;
        var sub = Math.Clamp((int)Math.Floor((position - Math.Floor(position)) * _subdivision), 0, _subdivision - 1);
        var bar = (int)Math.Floor(position / signature.Beats) + 1;
        if (beat != _currentBeat || sub != _currentSub || bar != _bar) ApplyBeat(beat, sub, bar);

        var elapsed = (int)Math.Floor(_sessionClock.Elapsed.TotalSeconds);
        if (elapsed != _elapsedSeconds)
        {
            _elapsedSeconds = elapsed;
            RefreshTimer();
        }
    }

    // ------------------------------------------------------------------
    //  Lifetime & keyboard
    // ------------------------------------------------------------------

    private TopLevel? _topLevel;

    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        // Listen at the window level as well, so Space still works when nothing in the
        // page currently holds focus. The handler is removed again on detach.
        _topLevel = TopLevel.GetTopLevel(this);
        if (_topLevel is not null)
        {
            _topLevel.KeyDown -= OnTopLevelKeyDown;
            _topLevel.KeyDown += OnTopLevelKeyDown;
        }
        Dispatcher.UIThread.Post(() => Focus(), DispatcherPriority.Input);
    }

    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        if (_topLevel is not null)
        {
            _topLevel.KeyDown -= OnTopLevelKeyDown;
            _topLevel = null;
        }
        _timer.Stop();
        _tapTimer.Stop();
        _sessionClock.Stop();
        _beatClock.Stop();
        _isRunning = false;
        _services.StopAudio();
        base.OnDetachedFromVisualTree(e);
    }

    private void OnTopLevelKeyDown(object? sender, KeyEventArgs e) => HandleSpaceKey(e);

    protected override void OnKeyDown(KeyEventArgs e)
    {
        if (!HandleSpaceKey(e)) base.OnKeyDown(e);
    }

    /// <summary>
    /// Toggle the metronome on Space, but never while typing, dragging a slider, choosing
    /// from a list or activating a focused button — those controls own the Space key.
    /// Returns true when the key was consumed.
    /// </summary>
    private bool HandleSpaceKey(KeyEventArgs e)
    {
        if (e.Key != Key.Space || e.KeyModifiers != KeyModifiers.None || e.Handled) return false;
        if (e.Source is TextBox or ComboBox or Slider or Button or ToggleButton or CheckBox or RadioButton or ListBoxItem or ListBox)
            return false;

        e.Handled = true;
        ToggleMetronome();
        return true;
    }
}
