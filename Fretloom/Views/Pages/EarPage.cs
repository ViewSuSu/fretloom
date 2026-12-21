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
/// 耳力训练：音程听辨、听音辨名、音阶度数三种模式，每轮 10 题。
/// </summary>
public sealed class EarPage : UserControl
{
    private const int RoundLength = 10;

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
        string TabDesc,
        string PromptTitle,
        string PromptDesc,
        string ListenLabel,
        string Icon);

    private static readonly ModeInfo[] Modes =
    [
        new("interval", "音程听辨", "两音之间的音程距离", "判断这两个音的音程", "先播放根音，再播放目标音。", "根音 → 目标音", "activity"),
        new("note", "听音辨名", "C 大调七个音名", "判断目标音的音名", "先播放参照音 C，再播放目标音。", "参照音 C → 目标音", "music"),
        new("degree", "音阶度数", "C 大调 1–7 级", "判断目标音的级数", "先播放主音 C（1 级），再播放目标音。", "主音 C → 目标音", "list"),
    ];

    private static readonly int[] CMajorPcs = MusicTheory.GetScalePcs(0, ScaleId.Major);
    private static readonly string[] Solfege = ["Do", "Re", "Mi", "Fa", "Sol", "La", "Si"];

    private static readonly double[] WaveHeights =
    [
        0.34, 0.58, 0.42, 0.76, 0.54, 0.90, 0.62, 0.44, 0.82,
        0.50, 0.70, 0.38, 0.64, 0.86, 0.48, 0.72, 0.40, 0.56,
    ];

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

    private sealed class ModeTabRefs
    {
        public required string Id { get; init; }
        public required Button Button { get; init; }
        public required IconControl Icon { get; init; }
        public required TextBlock Label { get; init; }
        public required TextBlock Desc { get; init; }
    }

    private readonly List<ModeTabRefs> _modeTabs = [];
    private readonly List<TextBlock> _modeDescriptions = [];
    private readonly List<Border> _progressDots = [];
    private readonly DispatcherTimer _playbackTimer = new();

    private TextBlock _statsText = null!;
    private Border _quizCard = null!;
    private Border _resultCard = null!;
    private TextBlock _questionIndexText = null!;
    private TextBlock _correctBadgeText = null!;
    private LineProgress _progressBar = null!;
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

    private Control BuildRoot()
    {
        _statsText = Ui.Mono("累计 0 轮 · 最佳 —", 11, Palette.Muted, FontWeight.Medium);
        AutomationProperties.SetAutomationId(_statsText, "ear-stats");

        var header = Ui.PageTitle(
            string.Empty,
            "耳力训练",
            "音程听辨、听音辨名与音阶度数测试，每轮 10 题。",
            _statsText);

        _quizCard = BuildQuizCard();

        _resultCard = new Border
        {
            IsVisible = false,
            CornerRadius = new CornerRadius(10),
            Padding = new Thickness(20),
            Background = Palette.Brush(Palette.Surface),
            BorderBrush = Palette.Brush(Palette.Line),
            BorderThickness = new Thickness(1),
            Focusable = true,
        };
        AutomationProperties.SetAutomationId(_resultCard, "ear-result");

        var mainHost = new Grid();
        mainHost.Children.Add(_quizCard);
        mainHost.Children.Add(_resultCard);

        var body = new StackPanel
        {
            Orientation = Orientation.Vertical,
            Spacing = 14,
            MaxWidth = 920,
            HorizontalAlignment = HorizontalAlignment.Left,
            Children = { BuildModeTabs(), mainHost },
        };

        return Ui.VStack(16, header, body);
    }

    private Control BuildModeTabs()
    {
        var grid = new Grid { ColumnDefinitions = new ColumnDefinitions("*,*,*"), ColumnSpacing = 8 };
        for (var index = 0; index < Modes.Length; index += 1)
        {
            var info = Modes[index];
            var icon = new IconControl(info.Icon, 15, Palette.Muted);
            var label = Ui.T(info.Label, 13, Palette.Ink, FontWeight.SemiBold, wrap: false);
            var desc = Ui.T(info.TabDesc, 11, Palette.Muted, lineHeight: 1.4);
            _modeDescriptions.Add(desc);

            var copy = Ui.VStack(3, Ui.HStack(7, icon, label), desc);
            var button = new Button
            {
                Background = Palette.Brush(Palette.Surface),
                BorderBrush = Palette.Brush(Palette.Line),
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(8),
                Padding = new Thickness(12, 10),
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
            button.PointerEntered += (_, _) => { if (_mode != id) button.BorderBrush = Palette.Brush(Palette.LineStrong); };
            button.PointerExited += (_, _) => RefreshModeTabs();

            _modeTabs.Add(new ModeTabRefs { Id = id, Button = button, Icon = icon, Label = label, Desc = desc });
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
            tab.Icon.Color = active ? Palette.Amber : Palette.Muted;
            tab.Icon.InvalidateVisual();
            tab.Label.Foreground = Palette.Brush(active ? Palette.Cream : Palette.Ink);
            tab.Desc.Foreground = Palette.Brush(active ? Palette.OnDarkMuted : Palette.Muted);
        }
    }

    private void UpdateResponsive()
    {
        var compact = Bounds.Width > 0 && Bounds.Width < 560;
        foreach (var desc in _modeDescriptions) desc.IsVisible = !compact;
        if (_wave is not null) _wave.IsVisible = !compact;
    }

    private Border BuildQuizCard()
    {
        var progressRow = new Grid { ColumnDefinitions = new ColumnDefinitions("Auto,*,Auto"), ColumnSpacing = 12 };

        _questionIndexText = Ui.Mono("1 / 10", 13, Palette.Ink, FontWeight.Bold);
        AutomationProperties.SetAutomationId(_questionIndexText, "ear-question-index");
        Grid.SetColumn(_questionIndexText, 0);
        progressRow.Children.Add(_questionIndexText);

        var dots = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = 4,
            VerticalAlignment = VerticalAlignment.Center,
            HorizontalAlignment = HorizontalAlignment.Left,
        };
        for (var i = 0; i < RoundLength; i += 1)
        {
            var dot = new Border { Width = 8, Height = 8, CornerRadius = new CornerRadius(2), Background = Palette.Brush(Palette.PaperDeep), VerticalAlignment = VerticalAlignment.Center };
            _progressDots.Add(dot);
            dots.Children.Add(dot);
        }
        Grid.SetColumn(dots, 1);
        progressRow.Children.Add(dots);

        _correctBadgeText = Ui.Mono("答对 0", 11, Palette.SageDeep, FontWeight.SemiBold);
        var correctBadge = new Border
        {
            Background = Palette.Brush(Palette.Sage),
            CornerRadius = new CornerRadius(5),
            Padding = new Thickness(8, 3),
            Child = _correctBadgeText,
        };
        AutomationProperties.SetAutomationId(correctBadge, "ear-correct-count");
        Grid.SetColumn(correctBadge, 2);
        progressRow.Children.Add(correctBadge);

        _progressBar = new LineProgress(0, Palette.Amber, Palette.PaperDeep, 4) { HorizontalAlignment = HorizontalAlignment.Stretch };
        AutomationProperties.SetAutomationId(_progressBar, "ear-progress");

        _promptTitle = Ui.T("判断这两个音的音程", 17, Palette.Ink, FontWeight.SemiBold);
        AutomationProperties.SetAutomationId(_promptTitle, "ear-prompt-title");
        _promptDesc = Ui.T("先播放根音，再播放目标音。", 12, Palette.Muted);
        var prompt = Ui.VStack(3, _promptTitle, _promptDesc);

        // Dark audio playback bar
        _playIcon = new IconControl("play", 19, Palette.White, true);
        _playCircle = new Border
        {
            Width = 44,
            Height = 44,
            CornerRadius = new CornerRadius(8),
            Background = Palette.Brush(Palette.Amber),
            Child = _playIcon,
            VerticalAlignment = VerticalAlignment.Center,
        };
        _stageKicker = Ui.Mono("根音 → 目标音", 10, Palette.Amber, FontWeight.SemiBold);
        _stageTitle = Ui.T("播放题目音频", 15, Palette.Cream, FontWeight.SemiBold, wrap: false);
        AutomationProperties.SetAutomationId(_stageTitle, "ear-play-title");
        _stageHint = Ui.T("点击播放，可重复试听", 11, Palette.OnDarkMuted);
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
        _playButton.PointerEntered += (_, _) => _playCircle.Background = Palette.Brush(Palette.AmberDeep);
        _playButton.PointerExited += (_, _) => _playCircle.Background = Palette.Brush(Palette.Amber);

        _wave = new WaveBarsControl();
        var stageGrid = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto"), ColumnSpacing = 10 };
        Grid.SetColumn(_playButton, 0);
        Grid.SetColumn(_wave, 1);
        stageGrid.Children.Add(_playButton);
        stageGrid.Children.Add(_wave);

        var stage = new Border
        {
            CornerRadius = new CornerRadius(8),
            Padding = new Thickness(14, 12),
            Background = Palette.Brush(Palette.StudioDark),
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

        return Ui.Card(Ui.VStack(12, progressRow, _progressBar, prompt, stage, _optionsHost, feedbackWrap), padding: 18, radius: 10);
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

        _questionIndexText.Text = $"{_index + 1} / {RoundLength}";
        for (var i = 0; i < _progressDots.Count; i += 1)
        {
            var color = i < _answers.Count ? (_answers[i] ? Palette.Success : Palette.Danger) : i == _index ? Palette.Amber : Palette.PaperDeep;
            _progressDots[i].Background = Palette.Brush(color);
        }

        _correctBadgeText.Text = $"答对 {_correct}";
        _progressBar.Value = (_index + (answered ? 1 : 0)) / (double)RoundLength;
        _progressBar.InvalidateVisual();

        _promptTitle.Text = info.PromptTitle;
        _promptDesc.Text = info.PromptDesc;

        RefreshStage();
        RefreshOptions(question, answered);
        RefreshFeedback(question, answered);
        RefreshHeader();

        if (_focusPlayAfterRefresh)
        {
            _focusPlayAfterRefresh = false;
            Dispatcher.UIThread.Post(() => { if (!_phaseResult && _selected < 0) _playButton.Focus(); }, DispatcherPriority.Input);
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
            _stageHint.Text = "聆听并辨别音高关系";
            _playIcon.IconName = "volume";
            _playIcon.Filled = false;
        }
        else if (answered)
        {
            _stageTitle.Text = "重听本题";
            _stageHint.Text = "对照正确答案再次聆听";
            _playIcon.IconName = "play";
            _playIcon.Filled = true;
        }
        else if (_hasPlayed)
        {
            _stageTitle.Text = "再听一次";
            _stageHint.Text = "确认后在下方选择答案";
            _playIcon.IconName = "play";
            _playIcon.Filled = true;
        }
        else
        {
            _stageTitle.Text = "播放题目音频";
            _stageHint.Text = "点击播放，可重复试听";
            _playIcon.IconName = "play";
            _playIcon.Filled = true;
        }
        _playIcon.Color = Palette.White;
        _playIcon.InvalidateVisual();
        _wave.Active = _isPlaying;
        _wave.InvalidateVisual();

        AutomationProperties.SetName(_playButton, _isPlaying ? "正在播放" : _hasPlayed ? "再听一次" : "播放题目");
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

            var bg = Palette.Surface;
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
                    mainColor = Palette.White;
                    subColor = "#D9FFFFFF";
                    mark = "check";
                }
                else if (chosen)
                {
                    bg = Palette.Danger;
                    border = Palette.Danger;
                    mainColor = Palette.White;
                    subColor = "#D9FFFFFF";
                    mark = "x";
                }
                else opacity = 0.45;
            }

            var main = intervalMode
                ? Ui.T(option.Main, 13.5, mainColor, FontWeight.SemiBold, wrap: false)
                : Ui.Mono(option.Main, 18, mainColor, FontWeight.Bold);
            var sub = Ui.Mono(option.Sub, intervalMode ? 11 : 9.5, subColor, FontWeight.Medium);

            Control body = intervalMode
                ? new StackPanel { Orientation = Orientation.Horizontal, Spacing = 6, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center, Children = { main, sub } }
                : new StackPanel { Orientation = Orientation.Vertical, Spacing = 1, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center, Children = { main, sub } };

            var content = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto"), ColumnSpacing = 2 };
            Grid.SetColumn(body, 0);
            content.Children.Add(body);
            if (mark is not null)
            {
                var markIcon = new IconControl(mark, 13, Palette.White, false, 2.5) { VerticalAlignment = VerticalAlignment.Center };
                Grid.SetColumn(markIcon, 1);
                content.Children.Add(markIcon);
            }

            var button = new Button
            {
                Background = Palette.Brush(bg),
                BorderBrush = Palette.Brush(border),
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(8),
                Padding = new Thickness(intervalMode ? 10 : 6, intervalMode ? 12 : 10),
                MinHeight = intervalMode ? 52 : 64,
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
            if (!answered)
            {
                button.PointerEntered += (_, _) => { button.Background = Palette.Brush(Palette.PaperSoft); button.BorderBrush = Palette.Brush(Palette.Amber); };
                button.PointerExited += (_, _) => { button.Background = Palette.Brush(bg); button.BorderBrush = Palette.Brush(border); };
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
            _feedbackHost.Content = Ui.T("聆听音频后选择对应答案。", 11.5, Palette.Muted);
            return;
        }

        var isCorrect = _selected == question.CorrectIndex;
        var accent = isCorrect ? Palette.Success : Palette.Danger;
        var title = isCorrect ? $"正确 · {question.AnswerText}" : $"错误 · 正确答案为 {question.AnswerText}";
        var body = isCorrect
            ? "点击继续下一题。"
            : $"已选 {question.Options[_selected].AriaLabel}，可点击上方重听对比。";

        var iconWrap = new Border
        {
            Width = 26,
            Height = 26,
            CornerRadius = new CornerRadius(6),
            Background = Palette.Brush(accent),
            Child = new IconControl(isCorrect ? "check" : "x", 14, Palette.White, false, 2.5),
            VerticalAlignment = VerticalAlignment.Center,
        };
        var copy = Ui.VStack(1, Ui.T(title, 13, accent, FontWeight.SemiBold), Ui.T(body, 11.5, Palette.Muted));

        var feedback = new Grid { ColumnDefinitions = new ColumnDefinitions("Auto,*"), ColumnSpacing = 10 };
        Grid.SetColumn(iconWrap, 0);
        Grid.SetColumn(copy, 1);
        feedback.Children.Add(iconWrap);
        feedback.Children.Add(copy);

        var isLast = _index == RoundLength - 1;
        var next = Ui.Btn(isLast ? "查看结果" : "下一题", "primary", "arrow-right", onClick: HandleNext, automationId: "ear-next");
        _nextButton = next;
        next.VerticalAlignment = VerticalAlignment.Center;

        var row = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto"), ColumnSpacing = 12 };
        Grid.SetColumn(feedback, 0);
        Grid.SetColumn(next, 1);
        row.Children.Add(feedback);
        row.Children.Add(next);
        _feedbackHost.Content = row;
    }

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
        Dispatcher.UIThread.Post(() => { if (!_phaseResult && _selected >= 0) _nextButton?.Focus(); }, DispatcherPriority.Input);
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
            _services.Toast($"本轮完成 · 答对 {_correct}/{RoundLength} ({Math.Round(accuracy * 100)}%)");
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
        RefreshHeader();
    }

    private void RefreshHeader()
    {
        var info = CurrentInfo;
        var progress = _services.State.EarProgress;
        var modeBest = progress.ByMode.TryGetValue(_mode, out var stat) && stat.Total > 0
            ? $"{(int)Math.Round(stat.Correct * 100.0 / stat.Total)}%"
            : "—";
        var overallBest = progress.Rounds > 0 ? $"{(int)Math.Round(progress.BestAccuracy * 100)}%" : "—";
        _statsText.Text = $"{info.Label}最佳 {modeBest} · 累计 {progress.Rounds} 轮 · 总最佳 {overallBest}";
    }

    private Control BuildResult()
    {
        var info = CurrentInfo;
        var next = NextInfo;
        var accuracy = _correct / (double)RoundLength;

        var ring = new ProgressRingControl
        {
            RingSize = 118,
            StrokeWidth = 7.5,
            Value = accuracy,
            Color = Palette.Amber,
            TrackColor = Palette.PaperDeep,
            CenterMain = _correct.ToString(),
            CenterSub = $"/ {RoundLength}",
            MainSize = 34,
            MainColor = Palette.Ink,
            SubColor = Palette.Muted,
        };

        var copy = Ui.VStack(6,
            Ui.T($"本轮完成 · {info.Label}", 18, Palette.Ink, FontWeight.SemiBold),
            Ui.Mono($"正确率 {Math.Round(accuracy * 100)}% · 用时 {FormatSeconds(_finishedSeconds)}", 12, Palette.Muted, FontWeight.Medium));
        copy.VerticalAlignment = VerticalAlignment.Center;

        var top = new Grid { ColumnDefinitions = new ColumnDefinitions("Auto,*"), ColumnSpacing = 20 };
        top.Children.Add(ring);
        Grid.SetColumn(copy, 1);
        top.Children.Add(copy);

        var reviewDots = new FlowPanel { HorizontalSpacing = 6, VerticalSpacing = 6 };
        for (var i = 0; i < RoundLength; i += 1)
        {
            var ok = i < _answers.Count && _answers[i];
            reviewDots.Children.Add(new Border
            {
                Width = 24,
                Height = 24,
                CornerRadius = new CornerRadius(6),
                Background = Palette.Brush(ok ? Palette.Success : Palette.Danger),
                Child = new IconControl(ok ? "check" : "x", 12, Palette.White, false, 2.5),
            });
        }

        var actions = new FlowPanel { HorizontalSpacing = 8, VerticalSpacing = 8 };
        actions.Children.Add(Ui.Btn("再来一轮", "amber", "rotate", onClick: RestartRound, automationId: "ear-restart"));
        actions.Children.Add(Ui.Btn($"切换至 {next.Label}", "secondary", "arrow-right", onClick: () => SwitchMode(next.Id), automationId: "ear-change-mode"));

        return Ui.VStack(14, top, Ui.Divider(), Ui.VStack(6, Ui.T("逐题结果", 12, Palette.Muted, FontWeight.SemiBold), reviewDots), Ui.Divider(), actions);
    }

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
        while (interval == previousInterval && guard < 40) { interval = pool[Random.Shared.Next(pool.Length)]; guard += 1; }

        var root = 48 + Random.Shared.Next(12);
        guard = 0;
        while (root == previousRoot && guard < 40) { root = 48 + Random.Shared.Next(12); guard += 1; }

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
            Kind = "interval", RootMidi = root, Interval = interval, TargetKey = interval, TargetMidi = root + interval,
            Playback = [root, root + interval], Options = options, CorrectIndex = values.IndexOf(interval),
            AnswerText = $"{answer.Cn} ({answer.Abbr})",
        };
    }

    private static EarQuestion MakeNoteQuestion(EarQuestion? previous)
    {
        var previousPc = previous is { Kind: "note" } ? previous.TargetKey : -1;
        var index = Random.Shared.Next(CMajorPcs.Length);
        var guard = 0;
        while (CMajorPcs[index] == previousPc && guard < 40) { index = Random.Shared.Next(CMajorPcs.Length); guard += 1; }

        var pc = CMajorPcs[index];
        var targetMidi = pc == 0 ? 72 : 60 + pc;
        var options = new List<EarOption>(CMajorPcs.Length);
        for (var i = 0; i < CMajorPcs.Length; i += 1)
        {
            var name = MusicTheory.PitchNamesSharp[CMajorPcs[i]];
            options.Add(new EarOption(CMajorPcs[i], name, Solfege[i], $"{name}，{Solfege[i]}"));
        }

        return new EarQuestion
        {
            Kind = "note", TargetKey = pc, TargetMidi = targetMidi, Playback = [60, targetMidi],
            Options = options, CorrectIndex = index, AnswerText = $"{MusicTheory.PitchNamesSharp[pc]} ({Solfege[index]})",
        };
    }

    private static EarQuestion MakeDegreeQuestion(EarQuestion? previous)
    {
        var previousDegree = previous is { Kind: "degree" } ? previous.TargetKey : -1;
        var index = Random.Shared.Next(CMajorPcs.Length);
        var guard = 0;
        while (index + 1 == previousDegree && guard < 40) { index = Random.Shared.Next(CMajorPcs.Length); guard += 1; }

        var pc = CMajorPcs[index];
        var targetMidi = 60 + pc;
        var options = new List<EarOption>(CMajorPcs.Length);
        for (var i = 0; i < CMajorPcs.Length; i += 1)
        {
            var name = MusicTheory.PitchNamesSharp[CMajorPcs[i]];
            options.Add(new EarOption(i + 1, (i + 1).ToString(), $"{Solfege[i]} · {name}", $"第 {i + 1} 级，{Solfege[i]}，{name}"));
        }

        return new EarQuestion
        {
            Kind = "degree", TargetKey = index + 1, TargetMidi = targetMidi, Playback = [60, targetMidi],
            Options = options, CorrectIndex = index, AnswerText = $"第 {index + 1} 级 · {Solfege[index]} ({MusicTheory.PitchNamesSharp[pc]})",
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

    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        UpdateResponsive();
        Dispatcher.UIThread.Post(() => Focus(), DispatcherPriority.Input);
    }

    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        _playbackTimer.Stop();
        if (_isPlaying) { _services.StopAudio(); _isPlaying = false; }
        base.OnDetachedFromVisualTree(e);
    }

    private sealed class WaveBarsControl : Control
    {
        public bool Active { get; set; }

        public WaveBarsControl()
        {
            Width = 86;
            Height = 36;
            IsHitTestVisible = false;
            VerticalAlignment = VerticalAlignment.Center;
            HorizontalAlignment = HorizontalAlignment.Right;
        }

        public override void Render(DrawingContext context)
        {
            if (Bounds.Width <= 0 || Bounds.Height <= 0) return;
            var brush = Active ? Palette.Brush(Palette.Amber) : Draw.Alpha(Palette.Cream, 55);
            const double barWidth = 2.5;
            const double gap = 2;
            var total = WaveHeights.Length * barWidth + (WaveHeights.Length - 1) * gap;
            var startX = Math.Max(0, (Bounds.Width - total) / 2);
            var centerY = Bounds.Height / 2;
            for (var i = 0; i < WaveHeights.Length; i += 1)
            {
                var height = Math.Max(3, WaveHeights[i] * Bounds.Height);
                var rect = new Rect(startX + i * (barWidth + gap), centerY - height / 2, barWidth, height);
                context.DrawRectangle(brush, null, rect, 1, 1);
            }
        }
    }
}
