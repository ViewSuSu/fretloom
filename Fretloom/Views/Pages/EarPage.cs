using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Threading;
using Fretloom.Controls;
using Fretloom.Core;
using Fretloom.Core.State;
using Fretloom.Services;

namespace Fretloom.Views.Pages;

/// <summary>
/// Ear lab: interval, note-name and scale-degree listening drills.
/// Code-built Avalonia port of the prototype's <c>Ear.tsx</c> (no XAML, no React).
/// Each round is ten questions; the round is recorded once from the "next / see result" click.
/// </summary>
public sealed class EarPage : UserControl
{
    private const int RoundLength = 10;

    // ------------------------------------------------------------------
    //  Round model
    // ------------------------------------------------------------------

    private sealed record EarOption(int Value, string Main, string Sub, string AriaLabel);

    private sealed class EarQuestion
    {
        public string Kind { get; init; } = "interval";
        public int RootMidi { get; init; }
        public int Interval { get; init; }
        public int TargetKey { get; init; }
        public int TargetMidi { get; init; }
        public int[] Playback { get; init; } = [];
        public List<EarOption> Options { get; init; } = [];
        public int CorrectIndex { get; init; }
        public string AnswerText { get; init; } = string.Empty;
    }

    private sealed record ModeInfo(
        string Id,
        string Label,
        string En,
        string TabDesc,
        string PromptTitle,
        string PromptDesc,
        string ListenLabel,
        string GuideTitle,
        string[] GuideSteps,
        (string Title, string Body)[] Tips,
        string Icon);

    private static readonly ModeInfo[] Modes =
    [
        new(
            "interval", "音程听辨", "Interval", "两个音之间的距离",
            "这两个音，相距多远？", "先听根音，再听目标音，判断它们之间的音程。", "根音 → 目标音",
            "先听根音，再听目标音",
            [
                "先听根音，记住它所在的高度。",
                "再听目标音，试着把两音之间的距离哼出来。",
                "从低到高：小二度一路到纯八度；别数半音，先听“颜色”。",
            ],
            [
                ("先听根音，再听目标音", "根音是锚点。目标音离它越远，张力越明显。"),
                ("不要猜，先哼出来", "把两个音连起来哼一遍，距离会从“感觉”变成答案。"),
                ("答错时，再听一次", "对比正确答案与自己的选择，耳朵会记得更牢。"),
            ],
            "activity"),
        new(
            "note", "听音辨名", "Note", "C 大调里的七个音名",
            "你听到的是哪个音？", "先听参照音 C，再听目标音，从 C D E F G A B 中选出它的音名。", "参照音 C → 目标音",
            "用 C 大调给声音定位",
            [
                "先听参照音 C4，把它当作“家”。",
                "再听目标音，判断它是 C D E F G A B 中的哪一个。",
                "目标音在 C4–C5 之间；如果答案是 C，会以高八度 C5 出现，避免和参照音太近。",
            ],
            [
                ("先听参照音 C", "每次播放都会先响 C4，用它在心里校准音高。"),
                ("不要猜，先哼出来", "哼出目标音，再对照 C 大调音阶，看它站在哪个音名上。"),
                ("用熟悉的歌帮忙", "C 到 G 是《小星星》的开头；把音程当路标，比死记更快。"),
            ],
            "music"),
        new(
            "degree", "音阶度数", "Degree", "在 C 大调里听出 1–7 级",
            "它是 C 大调的第几级？", "先听主音 C（第 1 级），再听目标音，判断它落在 C 大调的哪一级。", "主音 C → 目标音",
            "在 C 大调里找到它的位置",
            [
                "先听主音 C（第 1 级），把它当作“家”。",
                "再听目标音，判断它离主音有多远：2 级是全音，3 级是大三度……",
                "1–7 级对应 Do Re Mi Fa Sol La Si，目标音在 C4–B4 之间。",
            ],
            [
                ("先听主音 C", "主音是家的位置。目标音落在哪里，级数就在哪里。"),
                ("不要猜，先哼出来", "把目标音和主音连起来哼，感受它落在音阶的哪一级。"),
                ("用级数唱歌", "Do-Re-Mi 的阶梯就是 1–7 级，唱出来比数出来更快。"),
            ],
            "list"),
    ];

    private static readonly int[] CMajorPcs = MusicTheory.GetScalePcs(0, ScaleId.Major);
    private static readonly string[] Solfege = ["Do", "Re", "Mi", "Fa", "Sol", "La", "Si"];

    private static readonly (int Min, string Title, string Note)[] ResultTiers =
    [
        (10, "满分。耳朵先于手指找到了音。", "十道题全部听对，音与音之间的距离已经很清晰。可以换个模式，或者把速度再提一点。"),
        (8, "很稳，只差一点点。", "大多数声音都被你准确抓住了。把答错的题再听一遍，那种“差一点”的感觉会变成经验。"),
        (6, "轮廓已经出来了。", "已经能辨认大半的声音。别急着加速，先哼出来，再选答案，准确率会慢慢涨上去。"),
        (4, "方向对了，再听一遍。", "你已经开始听出声音的形状。答错时多听一次，对比正确答案与自己的选择，耳朵会记得更牢。"),
        (0, "别急，耳朵正在热身。", "听不出不是问题，猜不出才是。先听根音，再哼出目标音，慢一点反而更快。"),
    ];

    private static readonly double[] WaveHeights =
    [
        0.34, 0.58, 0.42, 0.76, 0.54, 0.90, 0.62, 0.44, 0.82,
        0.50, 0.70, 0.38, 0.64, 0.86, 0.48, 0.72, 0.40, 0.56,
    ];

    // ------------------------------------------------------------------
    //  Runtime state
    // ------------------------------------------------------------------

    private readonly AppServices _services;
    private string _mode;

    private List<EarQuestion> _questions = [];
    private int _index;
    private int _selected = -1;
    private readonly List<bool> _answers = [];
    private int _correct;
    private bool _hasPlayed;
    private bool _phaseResult;
    private bool _recorded;
    private bool _isPlaying;
    private DateTime _startedAt;
    private double _finishedSeconds;
    private bool _focusPlayAfterRefresh;

    // ------------------------------------------------------------------
    //  Control references
    // ------------------------------------------------------------------

    private sealed class ModeTabRefs
    {
        public required string Id { get; init; }
        public required Button Button { get; init; }
        public required Border IconWrap { get; init; }
        public required IconControl Icon { get; init; }
        public required TextBlock Label { get; init; }
        public required TextBlock En { get; init; }
        public required TextBlock Desc { get; init; }
    }

    private readonly List<ModeTabRefs> _modeTabs = [];
    private readonly List<TextBlock> _modeDescriptions = [];
    private readonly List<TextBlock> _modeEnLabels = [];
    private readonly List<Border> _progressDots = [];
    private readonly DispatcherTimer _playbackTimer = new();

    private TextBlock _bestBadgeText = null!;
    private Border _quizCard = null!;
    private Border _resultCard = null!;
    private TextBlock _questionIndexText = null!;
    private TextBlock _correctBadgeText = null!;
    private LineProgress _progressBar = null!;
    private TextBlock _promptEyebrow = null!;
    private TextBlock _promptTitle = null!;
    private TextBlock _promptDesc = null!;
    private Button _playButton = null!;
    private Border _playCircle = null!;
    private IconControl _playIcon = null!;
    private WaveBarsControl _wave = null!;
    private TextBlock _stageKicker = null!;
    private TextBlock _stageTitle = null!;
    private TextBlock _stageHint = null!;
    private ContentControl _optionsHost = null!;
    private ContentControl _feedbackHost = null!;
    private AdaptiveGrid _asideHost = null!;
    private Button? _nextButton;

    public EarPage(AppServices services)
    {
        _services = services;
        var query = AppServices.ParseRoute(_services.CurrentRoute).Query;
        _mode = query.TryGetValue("mode", out var requested) && Modes.Any(mode => mode.Id == requested)
            ? requested
            : "interval";

        Focusable = true;
        AutomationProperties.SetAutomationId(this, "ear-page");
        _playbackTimer.Tick += (_, _) =>
        {
            _playbackTimer.Stop();
            _isPlaying = false;
            RefreshStage();
        };

        Content = BuildRoot();
        SizeChanged += (_, _) => UpdateResponsive();
        StartRound();
    }

    private ModeInfo CurrentInfo => Modes.First(mode => mode.Id == _mode);

    private ModeInfo NextInfo => Modes[(Array.FindIndex(Modes, mode => mode.Id == _mode) + 1) % Modes.Length];

    // ------------------------------------------------------------------
    //  Page scaffold
    // ------------------------------------------------------------------

    private Control BuildRoot()
    {
        var header = Ui.PageTitle(
            "耳力训练 · EAR LAB",
            "让耳朵，先于手指找到音。",
            "不靠猜。先听根音，再听目标音，把两音之间的距离、音名与级数，一点一点听成直觉。每轮十题，慢慢来。");

        var best = CreateBadge("trophy", "本模式最佳 —", "sage");
        _bestBadgeText = best.Text;
        AutomationProperties.SetAutomationId(best.Badge, "ear-best");
        var badges = new FlowPanel
        {
            HorizontalSpacing = 8,
            VerticalSpacing = 6,
            Children =
            {
                best.Badge,
                Ui.BadgeWithIcon("10 题 · 约 3 分钟", "headphones", "amber"),
            },
        };

        _quizCard = BuildQuizCard();

        _resultCard = new Border
        {
            IsVisible = false,
            CornerRadius = new CornerRadius(22),
            Padding = new Thickness(22),
            Background = DarkBrush(),
            BorderBrush = Palette.Brush("#22F7F2E7"),
            BorderThickness = new Thickness(1),
            BoxShadow = BoxShadows.Parse("0 14 36 0 #1A183B2D"),
            Focusable = true,
        };
        AutomationProperties.SetAutomationId(_resultCard, "ear-result");

        var mainHost = new Grid();
        mainHost.Children.Add(_quizCard);
        mainHost.Children.Add(_resultCard);

        _asideHost = new AdaptiveGrid
        {
            MinItemWidth = 270,
            MaxColumns = 2,
            ColumnSpacing = 14,
            RowSpacing = 14,
        };

        var mainColumn = Ui.VStack(14, BuildModeTabs(), mainHost);
        var layout = new SplitLayout { SideWidth = 320, Gap = 17, Breakpoint = 940 };
        layout.Children.Add(mainColumn);
        layout.Children.Add(_asideHost);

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
            new GradientStop(Color.Parse("#1C4233"), 0),
            new GradientStop(Color.Parse("#122E23"), 1),
        },
    };

    private static IBrush StageBrush() => new LinearGradientBrush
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

    // ------------------------------------------------------------------
    //  Mode tabs
    // ------------------------------------------------------------------

    private Control BuildModeTabs()
    {
        var grid = new Grid { ColumnDefinitions = new ColumnDefinitions("*,*,*"), ColumnSpacing = 10 };
        for (var index = 0; index < Modes.Length; index += 1)
        {
            var info = Modes[index];
            var icon = new IconControl(info.Icon, 15, Palette.InkSoft);
            var iconWrap = new Border
            {
                Width = 28,
                Height = 28,
                CornerRadius = new CornerRadius(9),
                Background = Palette.Brush(Palette.Paper),
                Child = icon,
                HorizontalAlignment = HorizontalAlignment.Left,
            };
            var label = Ui.T(info.Label, 12.5, Palette.Ink, FontWeight.Bold, wrap: false);
            var en = Ui.T(info.En, 9, Palette.MutedLight, FontWeight.Bold, wrap: false, letterSpacing: 0.8);
            var desc = Ui.T(info.TabDesc, 10, Palette.Muted, lineHeight: 1.45);
            _modeDescriptions.Add(desc);
            _modeEnLabels.Add(en);

            var labelRow = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 5 };
            labelRow.Children.Add(label);
            labelRow.Children.Add(en);

            var copy = Ui.VStack(6, iconWrap, labelRow, desc);
            var button = new Button
            {
                Background = Palette.Brush(Palette.Surface),
                BorderBrush = Palette.Brush(Palette.Line),
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(16),
                Padding = new Thickness(10, 10),
                Content = copy,
                HorizontalContentAlignment = HorizontalAlignment.Stretch,
                VerticalContentAlignment = VerticalAlignment.Top,
                HorizontalAlignment = HorizontalAlignment.Stretch,
                Cursor = new Cursor(StandardCursorType.Hand),
                Focusable = true,
            };
            AutomationProperties.SetName(button, $"切换到{info.Label}模式");
            AutomationProperties.SetAutomationId(button, $"ear-mode-{info.Id}");
            var id = info.Id;
            button.Click += (_, _) => SwitchMode(id);
            button.PointerEntered += (_, _) =>
            {
                if (_mode != id) button.BorderBrush = Palette.Brush(Palette.Forest3);
            };
            button.PointerExited += (_, _) => RefreshModeTabs();

            _modeTabs.Add(new ModeTabRefs
            {
                Id = id,
                Button = button,
                IconWrap = iconWrap,
                Icon = icon,
                Label = label,
                En = en,
                Desc = desc,
            });
            Grid.SetColumn(button, index);
            grid.Children.Add(button);
        }
        return grid;
    }

    private void RefreshModeTabs()
    {
        foreach (var tab in _modeTabs)
        {
            var active = tab.Id == _mode;
            tab.Button.Background = Palette.Brush(active ? Palette.Forest : Palette.Surface);
            tab.Button.BorderBrush = Palette.Brush(active ? Palette.Forest : Palette.Line);
            tab.IconWrap.Background = Palette.Brush(active ? Palette.Amber : Palette.Paper);
            tab.Icon.Color = active ? Palette.Forest : Palette.InkSoft;
            tab.Icon.InvalidateVisual();
            tab.Label.Foreground = Palette.Brush(active ? Palette.Cream : Palette.Ink);
            tab.En.Foreground = Palette.Brush(active ? Palette.Amber : Palette.MutedLight);
            tab.Desc.Foreground = Palette.Brush(active ? "#CCF7F2E7" : Palette.Muted);
            tab.Desc.Opacity = active ? 1 : 1;
        }
    }

    private void UpdateResponsive()
    {
        var compact = Bounds.Width > 0 && Bounds.Width < 560;
        foreach (var desc in _modeDescriptions) desc.IsVisible = !compact;
        foreach (var en in _modeEnLabels) en.IsVisible = !compact;
        if (_wave is not null) _wave.IsVisible = !compact;
    }

    // ------------------------------------------------------------------
    //  Quiz card
    // ------------------------------------------------------------------

    private Border BuildQuizCard()
    {
        // Progress row: 03 / 10  •  •  •  ...  [已答对 2]
        var progressRow = new Grid
        {
            ColumnDefinitions = new ColumnDefinitions("Auto,*,Auto"),
            ColumnSpacing = 10,
        };

        _questionIndexText = Ui.Display("1", 24, Palette.Ink, lineHeight: 1);
        AutomationProperties.SetAutomationId(_questionIndexText, "ear-question-index");
        var counter = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 4, VerticalAlignment = VerticalAlignment.Center };
        counter.Children.Add(_questionIndexText);
        var ofLabel = Ui.T($"/ {RoundLength}", 10.5, Palette.Muted, FontWeight.Bold, wrap: false);
        ofLabel.VerticalAlignment = VerticalAlignment.Bottom;
        ofLabel.Margin = new Thickness(0, 0, 0, 3);
        counter.Children.Add(ofLabel);
        Grid.SetColumn(counter, 0);
        progressRow.Children.Add(counter);

        var dots = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = 4,
            VerticalAlignment = VerticalAlignment.Center,
            HorizontalAlignment = HorizontalAlignment.Left,
            Margin = new Thickness(8, 0, 0, 0),
        };
        for (var i = 0; i < RoundLength; i += 1)
        {
            var dot = new Border
            {
                Width = 8,
                Height = 8,
                CornerRadius = new CornerRadius(4),
                Background = Palette.Brush(Palette.PaperDeep),
                VerticalAlignment = VerticalAlignment.Center,
            };
            _progressDots.Add(dot);
            dots.Children.Add(dot);
        }
        Grid.SetColumn(dots, 1);
        progressRow.Children.Add(dots);

        var correctBadge = CreateBadge("check", "已答对 0", "sage");
        _correctBadgeText = correctBadge.Text;
        AutomationProperties.SetAutomationId(correctBadge.Badge, "ear-correct-count");
        Grid.SetColumn(correctBadge.Badge, 2);
        progressRow.Children.Add(correctBadge.Badge);

        _progressBar = new LineProgress(0, Palette.Amber, Palette.PaperDeep, 5) { HorizontalAlignment = HorizontalAlignment.Stretch };
        AutomationProperties.SetAutomationId(_progressBar, "ear-progress");

        _promptEyebrow = Ui.Eyebrow("Interval · 音程听辨");
        _promptTitle = Ui.Display("这两个音，相距多远？", 27, lineHeight: 1.18);
        AutomationProperties.SetAutomationId(_promptTitle, "ear-prompt-title");
        _promptDesc = Ui.T("先听根音，再听目标音，判断它们之间的音程。", 11.5, Palette.Muted, lineHeight: 1.65);
        var prompt = Ui.VStack(4, _promptEyebrow, _promptTitle, _promptDesc);

        // Listening stage (dark panel with the big play trigger).
        _playIcon = new IconControl("play", 22, Palette.Forest, true);
        _playCircle = new Border
        {
            Width = 56,
            Height = 56,
            CornerRadius = new CornerRadius(28),
            Background = Palette.Brush(Palette.Amber),
            Child = _playIcon,
            VerticalAlignment = VerticalAlignment.Center,
        };
        _stageKicker = Ui.T("根音 → 目标音", 9.5, Palette.Amber, FontWeight.Bold, wrap: false, letterSpacing: 0.7);
        _stageTitle = Ui.Display("点击播放", 21, Palette.Cream, lineHeight: 1.12);
        AutomationProperties.SetAutomationId(_stageTitle, "ear-play-title");
        _stageHint = Ui.T("不会自动出声，准备好了再点", 10, Palette.OnDarkMuted, lineHeight: 1.5);
        var stageCopy = Ui.VStack(1, _stageKicker, _stageTitle, _stageHint);
        stageCopy.VerticalAlignment = VerticalAlignment.Center;
        var playContent = new Grid { ColumnDefinitions = new ColumnDefinitions("Auto,*"), ColumnSpacing = 12 };
        Grid.SetColumn(_playCircle, 0);
        Grid.SetColumn(stageCopy, 1);
        playContent.Children.Add(_playCircle);
        playContent.Children.Add(stageCopy);

        _playButton = new Button
        {
            Background = Palette.Brush(Palette.Transparent),
            BorderThickness = new Thickness(0),
            Padding = new Thickness(0),
            Content = playContent,
            HorizontalContentAlignment = HorizontalAlignment.Stretch,
            VerticalContentAlignment = VerticalAlignment.Center,
            HorizontalAlignment = HorizontalAlignment.Stretch,
            Cursor = new Cursor(StandardCursorType.Hand),
            Focusable = true,
        };
        AutomationProperties.SetAutomationId(_playButton, "ear-play");
        AutomationProperties.SetName(_playButton, "播放题目");
        _playButton.Click += (_, _) => HandlePlay();
        _playButton.PointerEntered += (_, _) => _playCircle.Background = Palette.Brush("#F0A15D");
        _playButton.PointerExited += (_, _) => _playCircle.Background = Palette.Brush(Palette.Amber);

        _wave = new WaveBarsControl();
        var stageGrid = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto"), ColumnSpacing = 10 };
        Grid.SetColumn(_playButton, 0);
        Grid.SetColumn(_wave, 1);
        stageGrid.Children.Add(_playButton);
        stageGrid.Children.Add(_wave);

        var stage = new Border
        {
            CornerRadius = new CornerRadius(18),
            Padding = new Thickness(16, 14),
            Background = StageBrush(),
            BorderBrush = Palette.Brush("#22F7F2E7"),
            BorderThickness = new Thickness(1),
            Child = stageGrid,
        };

        _optionsHost = new ContentControl();
        AutomationProperties.SetAutomationId(_optionsHost, "ear-options");
        _feedbackHost = new ContentControl();
        AutomationProperties.SetAutomationId(_feedbackHost, "ear-feedback");
        var feedbackWrap = new Border
        {
            BorderBrush = Palette.Brush(Palette.Line),
            BorderThickness = new Thickness(0, 1, 0, 0),
            Padding = new Thickness(0, 12, 0, 0),
            Child = _feedbackHost,
        };

        var root = Ui.VStack(13, progressRow, _progressBar, prompt, stage, _optionsHost, feedbackWrap);
        return Ui.Card(root, padding: 20, radius: 22, shadow: true);
    }

    private void RefreshQuiz()
    {
        if (_phaseResult)
        {
            _quizCard.IsVisible = false;
            _resultCard.IsVisible = true;
            _resultCard.Child = BuildResult();
            return;
        }

        _quizCard.IsVisible = true;
        _resultCard.IsVisible = false;

        var info = CurrentInfo;
        var question = _questions[_index];
        var answered = _selected >= 0;

        _questionIndexText.Text = (_index + 1).ToString();
        for (var i = 0; i < _progressDots.Count; i += 1)
        {
            string color;
            if (i < _answers.Count) color = _answers[i] ? Palette.Success : Palette.Danger;
            else if (i == _index) color = Palette.Amber;
            else color = Palette.PaperDeep;
            _progressDots[i].Background = Palette.Brush(color);
        }

        _correctBadgeText.Text = $"已答对 {_correct}";
        _progressBar.Value = (_index + (answered ? 1 : 0)) / (double)RoundLength;
        _progressBar.InvalidateVisual();

        _promptEyebrow.Text = $"{info.En} · {info.Label}";
        _promptTitle.Text = info.PromptTitle;
        _promptDesc.Text = info.PromptDesc;

        RefreshStage();
        RefreshOptions(question, answered);
        RefreshFeedback(question, answered);
        RefreshHeader();

        if (_focusPlayAfterRefresh)
        {
            _focusPlayAfterRefresh = false;
            Dispatcher.UIThread.Post(() =>
            {
                if (!_phaseResult && _selected < 0) _playButton.Focus();
            }, DispatcherPriority.Input);
        }
    }

    private void RefreshStage()
    {
        var info = CurrentInfo;
        var answered = _selected >= 0;

        _stageKicker.Text = info.ListenLabel;
        if (_isPlaying)
        {
            _stageTitle.Text = "正在播放…";
            _stageHint.Text = "先听完，再作答";
            _playIcon.IconName = "volume";
            _playIcon.Filled = false;
        }
        else if (answered)
        {
            _stageTitle.Text = "再听一次";
            _stageHint.Text = "对比正确答案，再听一遍";
            _playIcon.IconName = "play";
            _playIcon.Filled = true;
        }
        else if (_hasPlayed)
        {
            _stageTitle.Text = "再听一次";
            _stageHint.Text = "没听清？再听一次，不着急";
            _playIcon.IconName = "play";
            _playIcon.Filled = true;
        }
        else
        {
            _stageTitle.Text = "点击播放";
            _stageHint.Text = "不会自动出声，准备好了再点";
            _playIcon.IconName = "play";
            _playIcon.Filled = true;
        }
        _playIcon.Color = Palette.Forest;
        _playIcon.InvalidateVisual();
        _wave.Active = _isPlaying;
        _wave.InvalidateVisual();

        AutomationProperties.SetName(
            _playButton,
            _isPlaying ? "正在播放，请聆听" : _hasPlayed ? "再听一次" : "播放题目");
    }

    private void RefreshOptions(EarQuestion question, bool answered)
    {
        var intervalMode = _mode == "interval";
        var grid = new AdaptiveGrid
        {
            MinItemWidth = intervalMode ? 150 : 68,
            MaxColumns = intervalMode ? 4 : 7,
            ColumnSpacing = intervalMode ? 10 : 8,
            RowSpacing = intervalMode ? 10 : 8,
        };

        for (var i = 0; i < question.Options.Count; i += 1)
        {
            var option = question.Options[i];
            var chosen = _selected == i;
            var isCorrect = i == question.CorrectIndex;

            var bg = Palette.SurfaceStrong;
            var border = Palette.LineStrong;
            var mainColor = Palette.Ink;
            var subColor = Palette.Muted;
            var opacity = 1.0;
            string? mark = null;

            if (answered)
            {
                if (isCorrect)
                {
                    bg = Palette.Success;
                    border = Palette.Success;
                    mainColor = Palette.Cream;
                    subColor = "#D9F7F2E7";
                    mark = "check";
                }
                else if (chosen)
                {
                    bg = Palette.Danger;
                    border = Palette.Danger;
                    mainColor = Palette.Cream;
                    subColor = "#D9F7F2E7";
                    mark = "x";
                }
                else
                {
                    opacity = 0.48;
                }
            }

            var main = Ui.T(option.Main, intervalMode ? 13.5 : 21, mainColor, FontWeight.Bold, display: !intervalMode, wrap: false);
            var sub = Ui.T(option.Sub, intervalMode ? 10.5 : 9.5, subColor, FontWeight.SemiBold, wrap: false);

            Control body;
            if (intervalMode)
            {
                var row = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 6, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
                row.Children.Add(main);
                row.Children.Add(sub);
                body = row;
            }
            else
            {
                var stack = new StackPanel { Orientation = Orientation.Vertical, Spacing = 0, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
                stack.Children.Add(main);
                stack.Children.Add(sub);
                body = stack;
            }

            var content = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto"), ColumnSpacing = 2 };
            Grid.SetColumn(body, 0);
            content.Children.Add(body);
            if (mark is not null)
            {
                var markIcon = new IconControl(mark, 13, Palette.Cream, false, 2.8);
                markIcon.VerticalAlignment = VerticalAlignment.Center;
                Grid.SetColumn(markIcon, 1);
                content.Children.Add(markIcon);
            }

            var button = new Button
            {
                Background = Palette.Brush(bg),
                BorderBrush = Palette.Brush(border),
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(14),
                Padding = new Thickness(intervalMode ? 10 : 6, intervalMode ? 12 : 10),
                MinHeight = intervalMode ? 58 : 70,
                HorizontalAlignment = HorizontalAlignment.Stretch,
                HorizontalContentAlignment = HorizontalAlignment.Stretch,
                VerticalContentAlignment = VerticalAlignment.Center,
                Content = content,
                Cursor = new Cursor(StandardCursorType.Hand),
                Focusable = !answered,
                IsHitTestVisible = !answered,
                Opacity = opacity,
            };
            AutomationProperties.SetAutomationId(button, $"ear-option-{i}");
            var spokenState = answered
                ? isCorrect
                    ? "，正确答案"
                    : chosen
                        ? "，你的选择，回答错误"
                        : string.Empty
                : string.Empty;
            AutomationProperties.SetName(button, $"{option.AriaLabel}{spokenState}");

            if (!answered)
            {
                button.PointerEntered += (_, _) =>
                {
                    button.Background = Palette.Brush(Palette.White);
                    button.BorderBrush = Palette.Brush(Palette.InkSoft);
                };
                button.PointerExited += (_, _) =>
                {
                    button.Background = Palette.Brush(bg);
                    button.BorderBrush = Palette.Brush(border);
                };
            }

            var optionIndex = i;
            button.Click += (_, _) => HandleSelect(optionIndex);
            grid.Children.Add(button);
        }

        _optionsHost.Content = grid;
    }

    private void RefreshFeedback(EarQuestion question, bool answered)
    {
        _nextButton = null;

        if (!answered)
        {
            var hintGrid = new Grid { ColumnDefinitions = new ColumnDefinitions("Auto,*"), ColumnSpacing = 7 };
            var infoIcon = new IconControl("info", 13, Palette.MutedLight);
            infoIcon.VerticalAlignment = VerticalAlignment.Top;
            infoIcon.Margin = new Thickness(0, 2, 0, 0);
            Grid.SetColumn(infoIcon, 0);
            var hintText = Ui.T("听完后，从上面选出你的答案。选错也没关系，先相信耳朵。", 11, Palette.Muted, lineHeight: 1.6);
            Grid.SetColumn(hintText, 1);
            hintGrid.Children.Add(infoIcon);
            hintGrid.Children.Add(hintText);
            _feedbackHost.Content = hintGrid;
            return;
        }

        var isCorrect = _selected == question.CorrectIndex;
        var accent = isCorrect ? Palette.Success : Palette.Danger;
        var title = isCorrect ? "答对了。" : "差一点。";
        var body = isCorrect
            ? $"答案就是 {question.AnswerText}。"
            : $"正确答案是 {question.AnswerText}，你选的是 {question.Options[_selected].AriaLabel}。 点「再听一次」对比两个音，再继续。";

        var iconWrap = new Border
        {
            Width = 28,
            Height = 28,
            CornerRadius = new CornerRadius(14),
            Background = Palette.Brush(accent),
            Child = new IconControl(isCorrect ? "check" : "x", 14, Palette.Cream, false, 2.8),
            VerticalAlignment = VerticalAlignment.Top,
        };
        var copy = Ui.VStack(2,
            Ui.T(title, 12.5, accent, FontWeight.Bold),
            Ui.T(body, 11, Palette.InkSoft, lineHeight: 1.65));

        var feedback = new Grid { ColumnDefinitions = new ColumnDefinitions("Auto,*"), ColumnSpacing = 9 };
        Grid.SetColumn(iconWrap, 0);
        Grid.SetColumn(copy, 1);
        feedback.Children.Add(iconWrap);
        feedback.Children.Add(copy);

        var isLast = _index == RoundLength - 1;
        var next = Ui.Btn(
            isLast ? "查看结果" : "下一题",
            "primary",
            "arrow-right",
            onClick: HandleNext,
            large: true,
            automationId: "ear-next");
        _nextButton = next;
        next.VerticalAlignment = VerticalAlignment.Center;

        var row = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto"), ColumnSpacing = 12 };
        Grid.SetColumn(feedback, 0);
        Grid.SetColumn(next, 1);
        row.Children.Add(feedback);
        row.Children.Add(next);
        _feedbackHost.Content = row;
    }

    // ------------------------------------------------------------------
    //  Answer flow
    // ------------------------------------------------------------------

    private void HandlePlay()
    {
        if (_phaseResult) return;
        var question = _questions[_index];

        _playbackTimer.Stop();
        _services.StopAudio();

        var clip = _services.Synth.RenderSequence(question.Playback, 0.62, 1.2);
        _hasPlayed = true;
        _services.PlayClip(clip);
        _isPlaying = true;
        _playbackTimer.Interval = TimeSpan.FromSeconds(Math.Max(0.4, clip.DurationSeconds));
        _playbackTimer.Start();
        RefreshStage();
    }

    private void StopPlayback()
    {
        _playbackTimer.Stop();
        if (_isPlaying)
        {
            _services.StopAudio();
            _isPlaying = false;
        }
    }

    private void HandleSelect(int optionIndex)
    {
        if (_phaseResult || _selected >= 0) return;
        var question = _questions[_index];
        if (optionIndex < 0 || optionIndex >= question.Options.Count) return;

        StopPlayback();
        var isCorrect = optionIndex == question.CorrectIndex;
        _selected = optionIndex;
        _answers.Add(isCorrect);
        if (isCorrect) _correct += 1;

        RefreshQuiz();
        Dispatcher.UIThread.Post(() =>
        {
            if (!_phaseResult && _selected >= 0) _nextButton?.Focus();
        }, DispatcherPriority.Input);
    }

    private void HandleNext()
    {
        if (_phaseResult || _selected < 0) return;
        StopPlayback();

        if (_index >= RoundLength - 1)
        {
            if (_recorded) return;
            _recorded = true;
            _finishedSeconds = Math.Max(1, Math.Round((DateTime.UtcNow - _startedAt).TotalSeconds));
            _phaseResult = true;
            var accuracy = _correct / (double)RoundLength;
            _services.Store.RecordEarRound(_mode, _correct, RoundLength, _finishedSeconds, accuracy);
            _services.Toast($"本轮完成 · 答对 {_correct}/{RoundLength}，正确率 {Math.Round(accuracy * 100)}%");
            RefreshAll();
            Dispatcher.UIThread.Post(() => _resultCard.Focus(), DispatcherPriority.Input);
            return;
        }

        _index += 1;
        _selected = -1;
        _hasPlayed = false;
        _focusPlayAfterRefresh = true;
        RefreshQuiz();
    }

    private void StartRound()
    {
        StopPlayback();
        _questions = BuildQuestions(_mode);
        _index = 0;
        _selected = -1;
        _answers.Clear();
        _correct = 0;
        _hasPlayed = false;
        _phaseResult = false;
        _recorded = false;
        _finishedSeconds = 0;
        _startedAt = DateTime.UtcNow;
        RefreshAll();
    }

    private void RestartRound()
    {
        _focusPlayAfterRefresh = true;
        StartRound();
    }

    private void SwitchMode(string id)
    {
        if (id == _mode) return;
        _mode = id;
        _focusPlayAfterRefresh = true;
        StartRound();
    }

    private void RefreshAll()
    {
        RefreshModeTabs();
        RefreshQuiz();
        RefreshAside();
        RefreshHeader();
    }

    private void RefreshHeader()
    {
        var info = CurrentInfo;
        var progress = _services.State.EarProgress;
        var best = progress.ByMode.TryGetValue(_mode, out var stat) && stat.Total > 0
            ? (int)Math.Round(stat.Correct * 100.0 / stat.Total)
            : (int?)null;
        _bestBadgeText.Text = $"{info.Label}最佳 {(best is null ? "—" : $"{best}%")}";
    }

    // ------------------------------------------------------------------
    //  Result card
    // ------------------------------------------------------------------

    private Control BuildResult()
    {
        var info = CurrentInfo;
        var next = NextInfo;
        var accuracy = _correct / (double)RoundLength;
        var tier = ResultTiers.First(entry => _correct >= entry.Min);

        var ring = new ProgressRingControl
        {
            RingSize = 156,
            StrokeWidth = 10,
            Value = accuracy,
            Color = Palette.Amber,
            TrackColor = "#26F7F2E7",
            CenterMain = _correct.ToString(),
            CenterSub = $"/ {RoundLength} 正确",
            MainSize = 44,
            MainColor = Palette.Cream,
            SubColor = Palette.OnDarkMuted,
            Width = 156,
            Height = 156,
            HorizontalAlignment = HorizontalAlignment.Left,
            VerticalAlignment = VerticalAlignment.Center,
        };

        var badges = new FlowPanel { HorizontalSpacing = 6, VerticalSpacing = 6 };
        badges.Children.Add(Ui.BadgeWithIcon($"正确率 {Math.Round(accuracy * 100)}%", "target", "onDark"));
        badges.Children.Add(Ui.BadgeWithIcon($"用时 {FormatSeconds(_finishedSeconds)}", "clock", "onDark"));
        var progress = _services.State.EarProgress;
        if (progress.ByMode.TryGetValue(_mode, out var stat) && stat.Total > 0)
            badges.Children.Add(Ui.BadgeWithIcon($"本模式最佳 {(int)Math.Round(stat.Correct * 100.0 / stat.Total)}%", "trophy", "onDark"));

        var copy = Ui.VStack(7,
            Ui.Eyebrow($"Round Complete · {info.En} · {info.Label}", Palette.OnDarkMuted),
            Ui.Display(tier.Title, 27, Palette.Cream, lineHeight: 1.2),
            Ui.T(tier.Note, 11.5, Palette.OnDarkMuted, lineHeight: 1.7),
            badges);
        copy.VerticalAlignment = VerticalAlignment.Center;

        // Two columns on desktop, stacked ring-over-copy on phones.
        var top = new AdaptiveGrid
        {
            MinItemWidth = 180,
            MaxColumns = 2,
            ColumnSpacing = 20,
            RowSpacing = 12,
        };
        top.Children.Add(ring);
        top.Children.Add(copy);

        // Per-question review.
        var reviewHead = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto") };
        var reviewEyebrow = Ui.Eyebrow("Review · 逐题回顾", Palette.OnDarkMuted, plain: true);
        var reviewCount = Ui.T($"答对 {_correct} 题 · 答错 {RoundLength - _correct} 题", 10, Palette.OnDarkMuted, FontWeight.SemiBold, wrap: false);
        Grid.SetColumn(reviewEyebrow, 0);
        Grid.SetColumn(reviewCount, 1);
        reviewHead.Children.Add(reviewEyebrow);
        reviewHead.Children.Add(reviewCount);

        var reviewDots = new FlowPanel { HorizontalSpacing = 6, VerticalSpacing = 6 };
        for (var i = 0; i < RoundLength; i += 1)
        {
            var ok = i < _answers.Count && _answers[i];
            var dot = new Border
            {
                Width = 24,
                Height = 24,
                CornerRadius = new CornerRadius(12),
                Background = Palette.Brush(ok ? Palette.Success : Palette.Danger),
                Child = new IconControl(ok ? "check" : "x", 12, Palette.Cream, false, 2.6),
                HorizontalAlignment = HorizontalAlignment.Left,
            };
            AutomationProperties.SetName(dot, $"第 {i + 1} 题，{(ok ? "答对" : "答错")}");
            reviewDots.Children.Add(dot);
        }

        var review = Ui.VStack(8, reviewHead, reviewDots);

        var actions = new FlowPanel { HorizontalSpacing = 10, VerticalSpacing = 8 };
        actions.Children.Add(Ui.Btn("再来一轮", "amber", "rotate", onClick: RestartRound, large: true, automationId: "ear-restart"));
        actions.Children.Add(Ui.Btn($"换个模式 · {next.Label}", "onDark", "arrow-right", onClick: () => SwitchMode(next.Id), large: true, automationId: "ear-change-mode"));

        return Ui.VStack(16, top, DarkDivider(), review, DarkDivider(), actions);
    }

    private static Border DarkDivider() => new()
    {
        Height = 1,
        Background = Palette.Brush("#26F7F2E7"),
        HorizontalAlignment = HorizontalAlignment.Stretch,
    };

    // ------------------------------------------------------------------
    //  Aside cards (rebuilt when the mode or stats change)
    // ------------------------------------------------------------------

    private void RefreshAside()
    {
        var info = CurrentInfo;
        _asideHost.Children.Clear();
        _asideHost.Children.Add(BuildGuideCard(info));
        _asideHost.Children.Add(BuildTipsCard(info));
        _asideHost.Children.Add(BuildStatsCard(info));
    }

    private static Control BuildGuideCard(ModeInfo info)
    {
        var iconWrap = new Border
        {
            Width = 30,
            Height = 30,
            CornerRadius = new CornerRadius(10),
            Background = Palette.Brush(Palette.ForestSoft),
            Child = new IconControl(info.Icon, 15, Palette.Forest),
            VerticalAlignment = VerticalAlignment.Center,
        };
        var head = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto") };
        var eyebrow = Ui.Eyebrow("Mode Guide");
        Grid.SetColumn(eyebrow, 0);
        Grid.SetColumn(iconWrap, 1);
        head.Children.Add(eyebrow);
        head.Children.Add(iconWrap);

        var steps = new StackPanel { Spacing = 8 };
        for (var i = 0; i < info.GuideSteps.Length; i += 1)
        {
            var num = new Border
            {
                Width = 20,
                Height = 20,
                CornerRadius = new CornerRadius(10),
                Background = Palette.Brush(Palette.PaperDeep),
                Child = Ui.T($"0{i + 1}", 8.5, Palette.Muted, FontWeight.Bold, wrap: false, alignment: TextAlignment.Center),
                VerticalAlignment = VerticalAlignment.Top,
            };
            var row = new Grid { ColumnDefinitions = new ColumnDefinitions("Auto,*"), ColumnSpacing = 8 };
            Grid.SetColumn(num, 0);
            var text = Ui.T(info.GuideSteps[i], 11, Palette.InkSoft, lineHeight: 1.65);
            Grid.SetColumn(text, 1);
            row.Children.Add(num);
            row.Children.Add(text);
            steps.Children.Add(row);
        }

        var extra = new StackPanel { Spacing = 7 };
        if (info.Id == "interval")
        {
            extra.Children.Add(Ui.T($"本轮音程池 · {MusicTheory.EarIntervalPool.Length} 种", 9.5, Palette.Muted, FontWeight.Bold, wrap: false, letterSpacing: 0.5));
            var chips = new FlowPanel { HorizontalSpacing = 5, VerticalSpacing = 5 };
            foreach (var semitones in MusicTheory.EarIntervalPool)
            {
                var interval = MusicTheory.IntervalNames[semitones];
                var chip = new Border
                {
                    Background = Palette.Brush(Palette.PaperSoft),
                    BorderBrush = Palette.Brush(Palette.Line),
                    BorderThickness = new Thickness(1),
                    CornerRadius = new CornerRadius(8),
                    Padding = new Thickness(6, 3),
                    Child = Ui.HStack(4,
                        Ui.T(interval.Abbr, 9.5, Palette.Ink, FontWeight.Bold, wrap: false),
                        Ui.T(interval.Cn, 8.5, Palette.Muted, wrap: false)),
                };
                chips.Children.Add(chip);
            }
            extra.Children.Add(chips);
        }
        else
        {
            extra.Children.Add(Ui.T("C 大调音阶阶梯", 9.5, Palette.Muted, FontWeight.Bold, wrap: false, letterSpacing: 0.5));
            var ladder = new Grid { ColumnDefinitions = new ColumnDefinitions("*,*,*,*,*,*,*") };
            for (var i = 0; i < CMajorPcs.Length; i += 1)
            {
                var pc = CMajorPcs[i];
                var cell = Ui.VStack(0,
                    Ui.T((i + 1).ToString(), 8.5, Palette.Muted, FontWeight.Bold, wrap: false, alignment: TextAlignment.Center),
                    Ui.T(MusicTheory.PitchNamesSharp[pc], 14, Palette.Ink, FontWeight.SemiBold, display: true, wrap: false, alignment: TextAlignment.Center),
                    Ui.T(Solfege[i], 8, Palette.MutedLight, wrap: false, alignment: TextAlignment.Center));
                cell.HorizontalAlignment = HorizontalAlignment.Stretch;
                foreach (var child in cell.Children) child.HorizontalAlignment = HorizontalAlignment.Center;
                Grid.SetColumn(cell, i);
                ladder.Children.Add(cell);
            }
            extra.Children.Add(ladder);
        }

        var body = Ui.VStack(9,
            head,
            Ui.Display(info.GuideTitle, 20, lineHeight: 1.28),
            Ui.T($"{info.TabDesc}。", 11, Palette.Muted, lineHeight: 1.6),
            steps,
            Ui.Divider(2, 0),
            extra);
        return Ui.Card(body, padding: 18, radius: 22);
    }

    private static Control BuildTipsCard(ModeInfo info)
    {
        var iconWrap = new Border
        {
            Width = 30,
            Height = 30,
            CornerRadius = new CornerRadius(10),
            Background = Palette.Brush(Palette.AmberSoft),
            Child = new IconControl("sparkles", 15, Palette.AmberDeep),
            VerticalAlignment = VerticalAlignment.Center,
        };
        var head = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto") };
        var eyebrow = Ui.Eyebrow("Practice Notes");
        Grid.SetColumn(eyebrow, 0);
        Grid.SetColumn(iconWrap, 1);
        head.Children.Add(eyebrow);
        head.Children.Add(iconWrap);

        var list = new StackPanel { Spacing = 10 };
        for (var i = 0; i < info.Tips.Length; i += 1)
        {
            var tip = info.Tips[i];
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

        var body = Ui.VStack(9, head, Ui.Display("给耳朵的三个小提示", 20, lineHeight: 1.28), list);
        return Ui.Card(body, padding: 18, radius: 22);
    }

    private Control BuildStatsCard(ModeInfo info)
    {
        var progress = _services.State.EarProgress;
        var overall = progress.TotalQuestions > 0
            ? (int?)Math.Round(progress.TotalCorrect * 100.0 / progress.TotalQuestions)
            : null;
        var best = progress.Rounds > 0 ? (int?)Math.Round(progress.BestAccuracy * 100) : null;
        progress.ByMode.TryGetValue(_mode, out var mine);
        var mineAccuracy = mine is { Total: > 0 } ? (int?)Math.Round(mine.Correct * 100.0 / mine.Total) : null;

        var iconWrap = new Border
        {
            Width = 30,
            Height = 30,
            CornerRadius = new CornerRadius(10),
            Background = Palette.Brush(Palette.Sage),
            Child = new IconControl("target", 15, Palette.SageDeep),
            VerticalAlignment = VerticalAlignment.Center,
        };
        var head = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto") };
        var eyebrow = Ui.Eyebrow("Ear Archive");
        Grid.SetColumn(eyebrow, 0);
        Grid.SetColumn(iconWrap, 1);
        head.Children.Add(eyebrow);
        head.Children.Add(iconWrap);

        var grid = new Grid
        {
            ColumnDefinitions = new ColumnDefinitions("*,*"),
            RowDefinitions = new RowDefinitions("Auto,Auto"),
            ColumnSpacing = 8,
            RowSpacing = 8,
        };
        var cells = new (string Label, string Value, string Unit)[]
        {
            ("累计轮数", progress.Rounds.ToString(), "轮"),
            ("最佳正确率", best is null ? "—" : best.Value.ToString(), best is null ? "" : "%"),
            ("累计答对", progress.TotalCorrect.ToString(), $"/ {progress.TotalQuestions}"),
            ("综合正确率", overall is null ? "—" : overall.Value.ToString(), overall is null ? "" : "%"),
        };
        for (var i = 0; i < cells.Length; i += 1)
        {
            var cell = cells[i];
            var valueRow = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 3 };
            valueRow.Children.Add(Ui.Display(cell.Value, 21, Palette.Ink, lineHeight: 1.1));
            if (cell.Unit.Length > 0)
            {
                var unit = Ui.T(cell.Unit, 9.5, Palette.Muted, FontWeight.Bold, wrap: false);
                unit.VerticalAlignment = VerticalAlignment.Bottom;
                unit.Margin = new Thickness(0, 0, 0, 2);
                valueRow.Children.Add(unit);
            }
            var box = new Border
            {
                Background = Palette.Brush(Palette.PaperSoft),
                CornerRadius = new CornerRadius(12),
                Padding = new Thickness(10, 8),
                Child = Ui.VStack(1, Ui.T(cell.Label, 9.5, Palette.Muted, FontWeight.Bold, wrap: false), valueRow),
            };
            Grid.SetRow(box, i / 2);
            Grid.SetColumn(box, i % 2);
            grid.Children.Add(box);
        }

        // Current-mode accuracy block.
        var modeIcon = new IconControl(info.Icon, 13, Palette.InkSoft);
        var modeName = Ui.HStack(5, modeIcon, Ui.T(info.Label, 11, Palette.Ink, FontWeight.Bold, wrap: false));
        var modeRounds = Ui.T(mine is null ? "尚未挑战" : $"{mine.Rounds} 轮", 9.5, Palette.Muted, FontWeight.SemiBold, wrap: false);
        var modeHead = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto") };
        Grid.SetColumn(modeName, 0);
        Grid.SetColumn(modeRounds, 1);
        modeHead.Children.Add(modeName);
        modeHead.Children.Add(modeRounds);

        var modeBar = new LineProgress((mineAccuracy ?? 0) / 100.0, Palette.Amber, Palette.PaperDeep, 5);
        var modeFoot = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto,Auto"), ColumnSpacing = 8 };
        var footLabel = Ui.T("本模式正确率", 9.5, Palette.Muted, wrap: false);
        var footAccuracy = Ui.T(mineAccuracy is null ? "—" : $"{mineAccuracy}%", 11.5, Palette.Ink, FontWeight.Bold, wrap: false);
        var footFraction = Ui.T(mine is null ? "0 / 0" : $"{mine.Correct} / {mine.Total}", 9.5, Palette.MutedLight, FontWeight.SemiBold, wrap: false);
        Grid.SetColumn(footLabel, 0);
        Grid.SetColumn(footAccuracy, 1);
        Grid.SetColumn(footFraction, 2);
        modeFoot.Children.Add(footLabel);
        modeFoot.Children.Add(footAccuracy);
        modeFoot.Children.Add(footFraction);

        var modeBlock = new Border
        {
            Background = Palette.Brush(Palette.PaperSoft),
            CornerRadius = new CornerRadius(14),
            Padding = new Thickness(11, 9),
            Child = Ui.VStack(6, modeHead, modeBar, modeFoot),
        };

        var emptyNote = new Grid { ColumnDefinitions = new ColumnDefinitions("Auto,*"), ColumnSpacing = 6 };
        var spark = new IconControl("sparkles", 12, Palette.AmberDeep);
        spark.VerticalAlignment = VerticalAlignment.Top;
        spark.Margin = new Thickness(0, 2, 0, 0);
        Grid.SetColumn(spark, 0);
        var noteText = Ui.T(
            progress.Rounds == 0
                ? "完成第一轮 10 题，这里就会留下你的耳力曲线。"
                : "每完成一轮 10 题，会自动记入你的练习档案。",
            10,
            Palette.Muted,
            lineHeight: 1.6);
        Grid.SetColumn(noteText, 1);
        emptyNote.Children.Add(spark);
        emptyNote.Children.Add(noteText);

        var body = Ui.VStack(9, head, Ui.Display("练习档案", 20, lineHeight: 1.28), grid, modeBlock, emptyNote);
        var card = Ui.Card(body, padding: 18, radius: 22);
        AutomationProperties.SetAutomationId(card, "ear-stats");
        return card;
    }

    // ------------------------------------------------------------------
    //  Question generation (same rules as the prototype)
    // ------------------------------------------------------------------

    private static List<EarQuestion> BuildQuestions(string mode)
    {
        var list = new List<EarQuestion>(RoundLength);
        for (var i = 0; i < RoundLength; i += 1)
        {
            var previous = i > 0 ? list[i - 1] : null;
            list.Add(mode switch
            {
                "interval" => MakeIntervalQuestion(previous),
                "note" => MakeNoteQuestion(previous),
                _ => MakeDegreeQuestion(previous),
            });
        }
        return list;
    }

    private static EarQuestion MakeIntervalQuestion(EarQuestion? previous)
    {
        var pool = MusicTheory.EarIntervalPool;
        var previousInterval = previous is { Kind: "interval" } ? previous.Interval : -1;
        var previousRoot = previous is { Kind: "interval" } ? previous.RootMidi : -1;

        var interval = pool[Random.Shared.Next(pool.Length)];
        var guard = 0;
        while (interval == previousInterval && guard < 40)
        {
            interval = pool[Random.Shared.Next(pool.Length)];
            guard += 1;
        }

        var root = 48 + Random.Shared.Next(12);
        guard = 0;
        while (root == previousRoot && guard < 40)
        {
            root = 48 + Random.Shared.Next(12);
            guard += 1;
        }

        var distractors = pool.Where(value => value != interval).ToList();
        Shuffle(distractors);
        var values = new List<int> { interval, distractors[0], distractors[1], distractors[2] };
        Shuffle(values);

        var options = values.Select(value =>
        {
            var name = MusicTheory.IntervalNames[value];
            return new EarOption(value, name.Cn, name.Abbr, $"{name.Cn}，{name.Abbr}");
        }).ToList();
        var answer = MusicTheory.IntervalNames[interval];

        return new EarQuestion
        {
            Kind = "interval",
            RootMidi = root,
            Interval = interval,
            TargetKey = interval,
            TargetMidi = root + interval,
            Playback = [root, root + interval],
            Options = options,
            CorrectIndex = values.IndexOf(interval),
            AnswerText = $"{answer.Cn} {answer.Abbr}",
        };
    }

    private static EarQuestion MakeNoteQuestion(EarQuestion? previous)
    {
        var previousPc = previous is { Kind: "note" } ? previous.TargetKey : -1;
        var index = Random.Shared.Next(CMajorPcs.Length);
        var guard = 0;
        while (CMajorPcs[index] == previousPc && guard < 40)
        {
            index = Random.Shared.Next(CMajorPcs.Length);
            guard += 1;
        }

        var pc = CMajorPcs[index];
        // C4 is the reference, so a C answer is played an octave up (C5) to keep it distinct.
        var targetMidi = pc == 0 ? 72 : 60 + pc;
        var options = new List<EarOption>(CMajorPcs.Length);
        for (var i = 0; i < CMajorPcs.Length; i += 1)
        {
            var optionPc = CMajorPcs[i];
            var name = MusicTheory.PitchNamesSharp[optionPc];
            options.Add(new EarOption(optionPc, name, Solfege[i], $"{name}，{Solfege[i]}"));
        }

        return new EarQuestion
        {
            Kind = "note",
            TargetKey = pc,
            TargetMidi = targetMidi,
            Playback = [60, targetMidi],
            Options = options,
            CorrectIndex = index,
            AnswerText = $"{MusicTheory.PitchNamesSharp[pc]}（{Solfege[index]}）",
        };
    }

    private static EarQuestion MakeDegreeQuestion(EarQuestion? previous)
    {
        var previousDegree = previous is { Kind: "degree" } ? previous.TargetKey : -1;
        var index = Random.Shared.Next(CMajorPcs.Length);
        var guard = 0;
        while (index + 1 == previousDegree && guard < 40)
        {
            index = Random.Shared.Next(CMajorPcs.Length);
            guard += 1;
        }

        var pc = CMajorPcs[index];
        var targetMidi = 60 + pc;
        var options = new List<EarOption>(CMajorPcs.Length);
        for (var i = 0; i < CMajorPcs.Length; i += 1)
        {
            var optionPc = CMajorPcs[i];
            var name = MusicTheory.PitchNamesSharp[optionPc];
            options.Add(new EarOption(
                i + 1,
                (i + 1).ToString(),
                $"{Solfege[i]} · {name}",
                $"第 {i + 1} 级，{Solfege[i]}，{name}"));
        }

        return new EarQuestion
        {
            Kind = "degree",
            TargetKey = index + 1,
            TargetMidi = targetMidi,
            Playback = [60, targetMidi],
            Options = options,
            CorrectIndex = index,
            AnswerText = $"第 {index + 1} 级 · {Solfege[index]}（{MusicTheory.PitchNamesSharp[pc]}）",
        };
    }

    private static void Shuffle<T>(IList<T> list)
    {
        for (var i = list.Count - 1; i > 0; i -= 1)
        {
            var j = Random.Shared.Next(i + 1);
            (list[i], list[j]) = (list[j], list[i]);
        }
    }

    private static string FormatSeconds(double seconds)
    {
        var safe = Math.Max(0, (int)Math.Round(seconds));
        return $"{safe / 60}:{safe % 60:00}";
    }

    // ------------------------------------------------------------------
    //  Lifetime & keyboard
    // ------------------------------------------------------------------

    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        UpdateResponsive();
        Dispatcher.UIThread.Post(() => Focus(), DispatcherPriority.Input);
    }

    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        _playbackTimer.Stop();
        if (_isPlaying)
        {
            _services.StopAudio();
            _isPlaying = false;
        }
        base.OnDetachedFromVisualTree(e);
    }

    protected override void OnKeyDown(KeyEventArgs e)
    {
        // Options, play and next are real buttons, so Tab / Enter / Space already work.
        // Let the focused control handle its own keys; nothing extra is bound here.
        base.OnKeyDown(e);
    }

    // ------------------------------------------------------------------
    //  Decorative waveform
    // ------------------------------------------------------------------

    private sealed class WaveBarsControl : Control
    {
        public bool Active { get; set; }

        public WaveBarsControl()
        {
            Width = 90;
            Height = 42;
            IsHitTestVisible = false;
            VerticalAlignment = VerticalAlignment.Center;
            HorizontalAlignment = HorizontalAlignment.Right;
        }

        public override void Render(DrawingContext context)
        {
            if (Bounds.Width <= 0 || Bounds.Height <= 0) return;
            var brush = Active ? Palette.Brush(Palette.Amber) : Draw.Alpha(Palette.Cream, 70);
            const double barWidth = 3;
            const double gap = 2;
            var total = WaveHeights.Length * barWidth + (WaveHeights.Length - 1) * gap;
            var startX = Math.Max(0, (Bounds.Width - total) / 2);
            var centerY = Bounds.Height / 2;
            for (var i = 0; i < WaveHeights.Length; i += 1)
            {
                var height = Math.Max(3, WaveHeights[i] * Bounds.Height);
                var rect = new Rect(startX + i * (barWidth + gap), centerY - height / 2, barWidth, height);
                context.DrawRectangle(brush, null, rect, 1.5, 1.5);
            }
        }
    }
}
