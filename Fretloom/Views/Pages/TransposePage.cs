using System.Diagnostics;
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

/// <summary>
/// Transposition lab: a round is five questions. Each question asks how far a
/// four-bar lick has to move up the neck to reach a target key; after answering,
/// the lick is drawn again with every fret shifted by the same distance.
/// </summary>
public sealed class TransposePage : UserControl
{
    private const int RoundLength = 5;
    private const int ComfortableMaxFret = 15;

    private sealed record TransposeQuestion(int TargetPc, int Delta, List<int> Options, int CorrectIndex);

    private readonly AppServices _services;
    private readonly StackPanel _root = new() { Spacing = 14 };
    private readonly Stopwatch _clock = new();

    private Exercise _lick;
    /// <summary>-1 = all five targets random; otherwise the chosen key opens the round.</summary>
    private int _targetPc = -1;
    private string _phase = "setup";
    private List<TransposeQuestion> _questions = [];
    private int _index;
    private int _selected = -1;
    private readonly List<bool> _answers = [];
    private int _correct;
    private int _streak;
    private int _bestStreak;
    private bool _recorded;
    private double _elapsed;
    private bool _building;
    private Button? _nextButton;

    public TransposePage(AppServices services)
    {
        _services = services;
        var query = AppServices.ParseRoute(services.CurrentRoute).Query;
        _lick = LickLibrary.Get(query.GetValueOrDefault("lick")) ?? LickLibrary.All[0];
        AutomationProperties.SetAutomationId(this, "transpose-page");
        Content = _root;
        Build();
    }

    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnDetachedFromVisualTree(e);
        _services.StopAudio();
    }

    // ------------------------------------------------------------------
    //  Page scaffold
    // ------------------------------------------------------------------

    private void Build()
    {
        _building = true;
        if (_phase == "playing" && (_questions.Count == 0 || _index < 0 || _index >= _questions.Count)) _phase = "setup";
        _root.Children.Clear();
        _nextButton = null;
        _root.Children.Add(BuildHeader());
        switch (_phase)
        {
            case "playing":
                _root.Children.Add(BuildOriginalCard());
                _root.Children.Add(BuildQuestionCard());
                break;
            case "result":
                _root.Children.Add(BuildResultCard());
                break;
            default:
                _root.Children.Add(BuildSetupCard());
                break;
        }
        _building = false;
    }

    private Control BuildHeader()
    {
        const string eyebrow = "转调练习 · TRANSPOSE LAB";
        const string title = "换个调，还是同一句话。";
        const string subtitle = "转调不是换一套指法，而是把同一句乐句在指板上整体平移。先算清移动几品，再让手在琴颈上找到新的位置。";
        var progress = _services.State.TransposeProgress;
        if (progress.Rounds <= 0) return Ui.PageTitle(eyebrow, title, subtitle);
        var badge = Ui.BadgeWithIcon($"最佳 {BestScore()}/{RoundLength}", "trophy", "sage");
        AutomationProperties.SetAutomationId(badge, "transpose-best");
        return Ui.PageTitle(eyebrow, title, subtitle, badge);
    }

    // ------------------------------------------------------------------
    //  Setup
    // ------------------------------------------------------------------

    private Control BuildSetupCard()
    {
        var sourcePc = MusicTheory.NormalizePc(_lick.RootPc);
        var sourceKey = MusicTheory.ScaleLabel(sourcePc, _lick.ScaleId);

        var fields = new AdaptiveGrid { MinItemWidth = 250, MaxColumns = 2, ColumnSpacing = 14, RowSpacing = 12 };

        var lickCombo = new ComboBox
        {
            ItemsSource = LickLibrary.All.Select(lick => $"{lick.Style} · {lick.Title}").ToList(),
            SelectedIndex = Math.Max(0, IndexOfLick(_lick)),
            MinHeight = 38,
            HorizontalAlignment = HorizontalAlignment.Stretch,
        };
        AutomationProperties.SetAutomationId(lickCombo, "transpose-lick");
        lickCombo.SelectionChanged += (_, _) =>
        {
            if (_building || lickCombo.SelectedIndex < 0) return;
            var picked = LickLibrary.All[lickCombo.SelectedIndex];
            if (picked.Id == _lick.Id) return;
            _services.StopAudio();
            _lick = picked;
            if (_targetPc == MusicTheory.NormalizePc(_lick.RootPc)) _targetPc = -1;
            _selected = -1;
            _phase = "setup";
            _clock.Reset();
            _services.CurrentRoute = $"/transpose?lick={Uri.EscapeDataString(_lick.Id)}";
            Build();
        };
        fields.Children.Add(Ui.VStack(5,
            Ui.T("原句", 9.5, Palette.Muted, FontWeight.Bold, wrap: false, letterSpacing: 0.6),
            lickCombo,
            Ui.T($"原调 {sourceKey} · {_lick.Bpm} BPM · {_lick.Bars} 小节", 10, Palette.Muted, lineHeight: 1.5)));

        var chips = new FlowPanel { HorizontalSpacing = 5, VerticalSpacing = 5 };
        chips.Children.Add(TargetChip(-1, "随机"));
        foreach (var root in MusicTheory.Roots)
        {
            if (root.Pc == sourcePc) continue;
            chips.Children.Add(TargetChip(root.Pc, root.Name));
        }
        fields.Children.Add(Ui.VStack(5,
            Ui.T("目标调", 9.5, Palette.Muted, FontWeight.Bold, wrap: false, letterSpacing: 0.6),
            chips,
            Ui.T(_targetPc < 0 ? "随机：5 题抽 5 个不同的调。" : $"首题用 {MusicTheory.RootName(_targetPc)} 调，其余 4 题随机。", 10, Palette.Muted, lineHeight: 1.5)));

        var start = Ui.Btn("开始 5 题", "primary", "play", StartRound, large: true, automationId: "transpose-start");
        var footer = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto"), ColumnSpacing = 12 };
        footer.Children.Add(HintLine("相隔几个半音，就移动几品；CAGED 形状在琴颈上整体平移。"));
        Grid.SetColumn(start, 1);
        start.VerticalAlignment = VerticalAlignment.Center;
        footer.Children.Add(start);

        return Ui.Card(Ui.VStack(13, fields, Ui.Divider(2, 0), footer), padding: 16, radius: 20);
    }

    private static int IndexOfLick(Exercise lick)
    {
        for (var i = 0; i < LickLibrary.All.Count; i += 1)
            if (LickLibrary.All[i].Id == lick.Id) return i;
        return 0;
    }

    private Button TargetChip(int pc, string label)
    {
        var active = _targetPc == pc;
        return Ui.Btn(label, active ? "amber" : "secondary", null, () =>
        {
            _targetPc = pc;
            _services.StopAudio();
            Build();
        }, small: true, automationId: pc < 0 ? "transpose-target-random" : $"transpose-target-{pc}");
    }

    // ------------------------------------------------------------------
    //  Playing — original phrase + question
    // ------------------------------------------------------------------

    private Control BuildOriginalCard()
    {
        var sourceKey = MusicTheory.ScaleLabel(_lick.RootPc, _lick.ScaleId);
        var info = Ui.VStack(2,
            Ui.T($"原句 · {_lick.Style ?? "乐句"}", 9.5, Palette.Muted, FontWeight.Bold, wrap: false, letterSpacing: 0.7),
            Ui.Display($"《{_lick.Title}》", 23, lineHeight: 1.2),
            Ui.T($"原调 {sourceKey} · {_lick.Bpm} BPM · {_lick.Bars} 小节", 10.5, Palette.Muted, lineHeight: 1.5));
        return Ui.Card(Ui.VStack(8, info, BuildTab(_lick, "transpose-tab-original")), padding: 16, radius: 20);
    }

    private Control BuildQuestionCard()
    {
        var question = _questions[_index];
        var answered = _selected >= 0;
        var sourceKey = MusicTheory.ScaleLabel(_lick.RootPc, _lick.ScaleId);
        var targetKey = MusicTheory.ScaleLabel(question.TargetPc, _lick.ScaleId);

        var content = new StackPanel { Spacing = 12 };

        var top = new Grid { ColumnDefinitions = new ColumnDefinitions("Auto,*,Auto"), ColumnSpacing = 10 };
        var counter = Ui.HStack(4,
            Ui.T("第", 10.5, Palette.Muted, FontWeight.Bold, wrap: false),
            Ui.Display((_index + 1).ToString(), 19, lineHeight: 20),
            Ui.T($"/ {RoundLength} 题", 10.5, Palette.Muted, FontWeight.Bold, wrap: false));
        top.Children.Add(counter);
        var dots = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = 5,
            VerticalAlignment = VerticalAlignment.Center,
            HorizontalAlignment = HorizontalAlignment.Left,
            Margin = new Thickness(6, 0, 0, 0),
        };
        for (var i = 0; i < RoundLength; i += 1)
        {
            var color = i < _answers.Count ? (_answers[i] ? Palette.Success : Palette.Danger) : i == _index ? Palette.Amber : Palette.Line;
            dots.Children.Add(new Border { Width = 7, Height = 7, CornerRadius = new CornerRadius(4), Background = Palette.Brush(color), VerticalAlignment = VerticalAlignment.Center });
        }
        Grid.SetColumn(dots, 1);
        top.Children.Add(dots);
        var streak = Ui.HStack(4,
            new IconControl("sparkles", 12, _streak >= 2 ? Palette.AmberDeep : Palette.Muted),
            Ui.T($"连对 {_streak}", 10, _streak >= 2 ? Palette.AmberDeep : Palette.Muted, FontWeight.Bold, wrap: false));
        Grid.SetColumn(streak, 2);
        top.Children.Add(streak);
        content.Children.Add(top);
        content.Children.Add(new LineProgress((_index + (answered ? 1 : 0)) / (double)RoundLength, Palette.Forest, Palette.Line, 4));

        var prompt = Ui.VStack(5,
            Ui.T($"《{_lick.Title}》原本在 {sourceKey}。", 12, Palette.InkSoft, FontWeight.SemiBold, lineHeight: 1.6),
            Ui.Display($"把它整体向上移到 {targetKey}，最少要移动几品？", 27, lineHeight: 1.28));
        AutomationProperties.SetAutomationId(prompt.Children[1], "transpose-question");
        content.Children.Add(prompt);

        var options = new AdaptiveGrid { MinItemWidth = 118, MaxColumns = 4, ColumnSpacing = 9, RowSpacing = 9 };
        for (var i = 0; i < question.Options.Count; i += 1) options.Children.Add(BuildOption(i, question, answered));
        content.Children.Add(options);

        if (answered) content.Children.Add(BuildFeedback(question, sourceKey, targetKey));
        else content.Children.Add(HintLine("先数半音，再选品数。答完就能看到转调后的整句 TAB。"));

        return Ui.Card(content, padding: 18, radius: 22);
    }

    private Button BuildOption(int optionIndex, TransposeQuestion question, bool answered)
    {
        var value = question.Options[optionIndex];
        var isCorrect = optionIndex == question.CorrectIndex;
        var chosen = _selected == optionIndex;

        var bg = Palette.SurfaceStrong;
        var border = Palette.LineStrong;
        var fg = Palette.Ink;
        var opacity = 1.0;
        string? mark = null;
        if (answered)
        {
            if (isCorrect)
            {
                bg = Palette.Success;
                border = Palette.Success;
                fg = Palette.Cream;
                mark = "check";
            }
            else if (chosen)
            {
                bg = Palette.Danger;
                border = Palette.Danger;
                fg = Palette.Cream;
                mark = "x";
            }
            else
            {
                opacity = 0.45;
            }
        }

        var label = Ui.T($"{value} 品", 21, fg, FontWeight.Bold, display: true, wrap: false, alignment: TextAlignment.Center);
        Control body;
        if (mark is null)
        {
            body = label;
        }
        else
        {
            body = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                Spacing = 5,
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center,
                Children = { label, new IconControl(mark, 14, Palette.Cream, false, 2.8) },
            };
        }

        var button = new Button
        {
            Background = Palette.Brush(bg),
            BorderBrush = Palette.Brush(border),
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(14),
            Padding = new Thickness(10, 12),
            MinHeight = 56,
            HorizontalAlignment = HorizontalAlignment.Stretch,
            HorizontalContentAlignment = HorizontalAlignment.Stretch,
            VerticalContentAlignment = VerticalAlignment.Center,
            Content = body,
            Cursor = new Cursor(StandardCursorType.Hand),
            Focusable = !answered,
            IsHitTestVisible = !answered,
            Opacity = opacity,
        };
        AutomationProperties.SetAutomationId(button, $"transpose-option-{optionIndex}");
        AutomationProperties.SetName(button, answered
            ? $"{value} 品{(isCorrect ? "，正确答案" : chosen ? "，你的选择，回答错误" : string.Empty)}"
            : $"{value} 品");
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
        button.Click += (_, _) => HandleAnswer(optionIndex);
        return button;
    }

    private Control BuildFeedback(TransposeQuestion question, string sourceKey, string targetKey)
    {
        var isCorrect = _selected == question.CorrectIndex;
        var delta = question.Delta;
        var lowShift = 12 - delta;
        var canLower = CanShiftDownWhole(_lick, delta);
        var text = isCorrect
            ? $"正确。{sourceKey} → {targetKey} 相差 {delta} 个半音，所以上移 {delta} 品。" +
              (canLower ? $"实际弹奏也可以下移 {lowShift} 品，低一个八度，指法形状不变。" : string.Empty)
            : $"再想想：{sourceKey} → {targetKey} 相差 {delta} 个半音，所以应该上移 {delta} 品。";

        var icon = new Border
        {
            Width = 32,
            Height = 32,
            CornerRadius = new CornerRadius(16),
            Background = Palette.Brush(isCorrect ? Palette.Success : Palette.Danger),
            Child = new IconControl(isCorrect ? "check" : "x", 16, Palette.Cream, false, 2.6),
            VerticalAlignment = VerticalAlignment.Top,
        };
        var copy = Ui.VStack(2,
            Ui.T(isCorrect ? "答对了。" : "再想想。", 12.5, isCorrect ? Palette.Success : Palette.Danger, FontWeight.Bold, lineHeight: 1.5),
            Ui.T(text, 11, Palette.InkSoft, lineHeight: 1.65));
        var feedback = new Grid { ColumnDefinitions = new ColumnDefinitions("Auto,*"), ColumnSpacing = 9 };
        feedback.Children.Add(icon);
        Grid.SetColumn(copy, 1);
        feedback.Children.Add(copy);

        var next = Ui.Btn(_index + 1 >= _questions.Count ? "查看结果" : "下一题", "primary", "arrow-right", GoNext, large: true, automationId: "transpose-next");
        _nextButton = next;
        next.HorizontalAlignment = HorizontalAlignment.Right;

        var stack = new StackPanel { Spacing = 10 };
        stack.Children.Add(feedback);
        stack.Children.Add(next);
        stack.Children.Add(BuildTransposedSection(question, targetKey));
        return new Border
        {
            Background = Palette.Brush(isCorrect ? Palette.SuccessSoft : "#F8E9E3"),
            BorderBrush = Palette.Brush(isCorrect ? "#403C7858" : "#33AD4A3B"),
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(16),
            Padding = new Thickness(13),
            Child = stack,
        };
    }

    private Control BuildTransposedSection(TransposeQuestion question, string targetKey)
    {
        var transposed = TransposeExercise(_lick, question.TargetPc, question.Delta);
        var maxFret = transposed.Notes.Count > 0 ? transposed.Notes.Max(note => note.Fret) : 0;

        // Label + A/B listen buttons share one wrapping row so the payoff block stays compact.
        var label = new FlowPanel { HorizontalSpacing = 8, VerticalSpacing = 4 };
        label.Children.Add(Ui.T($"转调后 · {targetKey}", 11.5, Palette.Ink, FontWeight.Bold, wrap: false));
        label.Children.Add(Ui.Badge($"+{question.Delta} 品", "amber"));
        var listen = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 6, VerticalAlignment = VerticalAlignment.Center };
        listen.Children.Add(Ui.Btn("听原调", "secondary", "volume", PlayOriginal, small: true, automationId: "transpose-play-original"));
        listen.Children.Add(Ui.Btn("听转调", "secondary", "volume", () => PlayExercise(transposed), small: true, automationId: "transpose-play-target"));
        var head = new FlowPanel { HorizontalSpacing = 10, VerticalSpacing = 6 };
        head.Children.Add(label);
        head.Children.Add(listen);

        var section = new StackPanel { Spacing = 8 };
        section.Children.Add(head);
        section.Children.Add(BuildTab(transposed, "transpose-tab-target"));
        if (maxFret > ComfortableMaxFret) section.Children.Add(HintLine(OverflowNote(_lick, question.Delta), "info", Palette.AmberInk));
        return section;
    }

    private static Control BuildTab(Exercise exercise, string automationId)
    {
        var tab = new TabViewControl { Exercise = exercise, HorizontalAlignment = HorizontalAlignment.Left };
        AutomationProperties.SetAutomationId(tab, automationId);
        var scroll = new ScrollViewer
        {
            Content = tab,
            HorizontalScrollBarVisibility = ScrollBarVisibility.Auto,
            VerticalScrollBarVisibility = ScrollBarVisibility.Disabled,
        };
        return new Border
        {
            Background = Palette.Brush(Palette.SurfaceStrong),
            BorderBrush = Palette.Brush(Palette.Line),
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(14),
            ClipToBounds = true,
            Child = scroll,
        };
    }

    // ------------------------------------------------------------------
    //  Result
    // ------------------------------------------------------------------

    private Control BuildResultCard()
    {
        var total = RoundLength;
        var accuracy = _correct / (double)total;
        var comment = accuracy >= 1.0 ? "五个调全对，换调已经是同一句话的平移。"
            : accuracy >= 0.8 ? "只差一题，半音的距离已经很清楚。"
            : accuracy >= 0.6 ? "方向对了，再把半音数稳一点。"
            : accuracy >= 0.4 ? "先数清两个根音之间有几个半音，再动指板。"
            : "别急，把 12 个半音的顺序数熟，下一轮会顺很多。";
        var best = Math.Max(BestScore(), _correct);

        var ring = new ProgressRingControl
        {
            Value = accuracy,
            RingSize = 150,
            StrokeWidth = 10,
            Color = Palette.Amber,
            TrackColor = "#1A183B2D",
            CenterMain = _correct.ToString(),
            CenterSub = $"/ {total} 正确",
            MainSize = 46,
            MainColor = Palette.Ink,
            SubColor = Palette.Muted,
        };
        var ringHost = new Border { Child = ring, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };

        var copy = new StackPanel { Spacing = 8 };
        copy.Children.Add(Ui.Eyebrow("Round Complete · 转调练习"));
        var score = Ui.HStack(8,
            Ui.Display($"{_correct} / {total}", 40, lineHeight: 1.05),
            Ui.T("本轮得分", 10.5, Palette.Muted, FontWeight.Bold, wrap: false));
        copy.Children.Add(score);
        copy.Children.Add(Ui.Display(comment, 25, lineHeight: 1.28));
        copy.Children.Add(Ui.T($"《{_lick.Title}》 · 用时 {_elapsed:0} 秒 · 已记入练习记录", 10.5, Palette.Muted, lineHeight: 1.6));

        var stats = new AdaptiveGrid { MinItemWidth = 90, MaxColumns = 4, ColumnSpacing = 7, RowSpacing = 7 };
        stats.Children.Add(ResultStat("正确率", $"{Math.Round(accuracy * 100)}%"));
        stats.Children.Add(ResultStat("最长连对", $"{_bestStreak} 题"));
        stats.Children.Add(ResultStat("本轮用时", $"{_elapsed:0} 秒"));
        stats.Children.Add(ResultStat("历史最佳", $"{best} / {total}"));
        copy.Children.Add(stats);

        var actions = new FlowPanel { HorizontalSpacing = 8, VerticalSpacing = 8 };
        actions.Children.Add(Ui.Btn("再来一轮", "primary", "rotate", StartRound, automationId: "transpose-restart"));
        actions.Children.Add(Ui.Btn("去乐句工坊", "secondary", "arrow-right", () =>
        {
            _services.StopAudio();
            _services.Navigate("/licks");
        }, automationId: "transpose-goto-licks"));
        actions.Children.Add(Ui.Btn("换一句", "ghost", null, BackToSetup, automationId: "transpose-change-lick"));
        copy.Children.Add(actions);

        // SplitLayout gives the first child the main column and the second the side column.
        var main = new SplitLayout { SideWidth = 190, Gap = 24, Breakpoint = 600, Children = { copy, ringHost } };
        var card = Ui.Card(main, padding: 24, radius: 24, shadow: true);
        AutomationProperties.SetAutomationId(card, "transpose-result");
        return card;
    }

    private static Control ResultStat(string label, string value) =>
        Ui.Card(Ui.VStack(2, Ui.T(label, 8.5, Palette.Muted, FontWeight.Bold, wrap: false), Ui.Display(value, 18, lineHeight: 21)), padding: 9, radius: 12, background: Palette.SurfaceStrong);

    // ------------------------------------------------------------------
    //  Flow
    // ------------------------------------------------------------------

    private void StartRound()
    {
        if (_lick.Notes.Count == 0) return;
        _services.StopAudio();
        _questions = GenerateQuestions(_lick, _targetPc);
        _index = 0;
        _selected = -1;
        _answers.Clear();
        _correct = 0;
        _streak = 0;
        _bestStreak = 0;
        _recorded = false;
        _elapsed = 0;
        _clock.Restart();
        _phase = "playing";
        Build();
    }

    private void HandleAnswer(int optionIndex)
    {
        if (_phase != "playing" || _selected >= 0 || _index < 0 || _index >= _questions.Count) return;
        var question = _questions[_index];
        if (optionIndex < 0 || optionIndex >= question.Options.Count) return;

        _services.StopAudio();
        var isCorrect = optionIndex == question.CorrectIndex;
        _selected = optionIndex;
        _answers.Add(isCorrect);
        if (isCorrect)
        {
            _correct += 1;
            _streak += 1;
            _bestStreak = Math.Max(_bestStreak, _streak);
        }
        else
        {
            _streak = 0;
        }
        Build();
        Dispatcher.UIThread.Post(() =>
        {
            if (_phase == "playing" && _selected >= 0) _nextButton?.Focus();
        }, DispatcherPriority.Input);
    }

    private void GoNext()
    {
        if (_phase != "playing" || _selected < 0 || _index < 0 || _index >= _questions.Count) return;
        _services.StopAudio();
        if (_index + 1 >= _questions.Count)
        {
            FinishRound();
            return;
        }
        _index += 1;
        _selected = -1;
        Build();
    }

    private void FinishRound()
    {
        if (_recorded) return;
        _recorded = true;
        _clock.Stop();
        _elapsed = Math.Max(1, Math.Round(_clock.Elapsed.TotalSeconds));
        _phase = "result";
        _services.Store.RecordTransposeRound(_correct, RoundLength, _elapsed, _bestStreak);
        _services.Toast($"转调练习完成 · {_correct}/{RoundLength} 正确，已记录");
        Build();
    }

    private void BackToSetup()
    {
        _services.StopAudio();
        _clock.Reset();
        _phase = "setup";
        _selected = -1;
        _index = 0;
        _answers.Clear();
        _questions = [];
        _elapsed = 0;
        _correct = 0;
        _streak = 0;
        _bestStreak = 0;
        _recorded = false;
        Build();
    }

    private void PlayOriginal() => PlayExercise(_lick);

    private void PlayExercise(Exercise exercise)
    {
        _services.StopAudio();
        _services.PlayClip(_services.Synth.RenderExerciseSegment(
            exercise,
            0,
            ExerciseLibrary.LengthBeats(exercise),
            exercise.Bpm,
            1.0,
            guide: true,
            metronome: true,
            backing: false));
    }

    // ------------------------------------------------------------------
    //  Round model
    // ------------------------------------------------------------------

    private static List<TransposeQuestion> GenerateQuestions(Exercise lick, int preferredTargetPc)
    {
        var sourcePc = MusicTheory.NormalizePc(lick.RootPc);
        var targets = new List<int>();
        if (preferredTargetPc >= 0 && preferredTargetPc < 12 && preferredTargetPc != sourcePc)
            targets.Add(preferredTargetPc);
        var pool = Enumerable.Range(0, 12)
            .Where(pc => pc != sourcePc && !targets.Contains(pc))
            .OrderBy(_ => Random.Shared.Next())
            .ToList();
        foreach (var pc in pool)
        {
            if (targets.Count >= RoundLength) break;
            targets.Add(pc);
        }
        return targets.Select(pc => BuildQuestion(sourcePc, pc)).ToList();
    }

    private static TransposeQuestion BuildQuestion(int sourcePc, int targetPc)
    {
        var delta = SemitoneDistance(sourcePc, targetPc);
        var options = new List<int> { delta };
        // 12 - delta is the "moved down instead" trap; the other two are random fillers.
        var complement = 12 - delta;
        if (complement >= 1 && complement <= 12 && complement != delta) options.Add(complement);
        foreach (var value in Enumerable.Range(1, 12).Where(candidate => !options.Contains(candidate)).OrderBy(_ => Random.Shared.Next()))
        {
            if (options.Count >= 4) break;
            options.Add(value);
        }
        options.Sort();
        return new TransposeQuestion(targetPc, delta, options, options.IndexOf(delta));
    }

    private static int SemitoneDistance(int sourcePc, int targetPc) => ((targetPc - sourcePc) % 12 + 12) % 12;

    /// <summary>Copy of the lick with every note (and chord) shifted up by <paramref name="delta"/> frets.</summary>
    private static Exercise TransposeExercise(Exercise lick, int targetPc, int delta)
    {
        var notes = lick.Notes.Select(note => new ExerciseNote
        {
            String = note.String,
            Fret = note.Fret + delta,
            Beat = note.Beat,
            Duration = note.Duration,
            Finger = note.Finger,
            Right = note.Right,
            Technique = note.Technique,
        }).ToList();
        var chords = lick.Chords?.Select(chord => TransposeChord(chord, delta)).ToList();
        return new Exercise
        {
            Id = lick.Id,
            Title = $"{lick.Title} · {MusicTheory.RootName(targetPc)} 调",
            Subtitle = lick.Subtitle,
            Style = lick.Style,
            Category = lick.Category,
            Level = lick.Level,
            RootPc = targetPc,
            ScaleId = lick.ScaleId,
            Tuning = lick.Tuning,
            Bpm = lick.Bpm,
            BeatsPerBar = lick.BeatsPerBar,
            Bars = lick.Bars,
            DurationMin = lick.DurationMin,
            Tone = lick.Tone,
            Focus = lick.Focus,
            Description = lick.Description,
            Goals = lick.Goals,
            Tips = lick.Tips,
            Steps = lick.Steps,
            Tags = lick.Tags,
            Notes = notes,
            Chords = chords,
            Featured = lick.Featured,
        };
    }

    private static BackingChord TransposeChord(BackingChord chord, int delta)
    {
        var rootPrefix = string.Empty;
        foreach (var root in MusicTheory.Roots)
        {
            if (chord.Name.StartsWith(root.Name, StringComparison.Ordinal) && root.Name.Length > rootPrefix.Length)
                rootPrefix = root.Name;
        }
        var suffix = rootPrefix.Length > 0 ? chord.Name[rootPrefix.Length..] : string.Empty;
        var rootPc = MusicTheory.NormalizePc(chord.RootPc + delta);
        return new BackingChord
        {
            Beat = chord.Beat,
            RootPc = rootPc,
            Quality = chord.Quality,
            Name = MusicTheory.RootName(rootPc) + suffix,
        };
    }

    /// <summary>True when the whole phrase can move down 12 - delta frets and stay on the neck.</summary>
    private static bool CanShiftDownWhole(Exercise lick, int delta)
    {
        var lowShift = 12 - delta;
        return lick.Notes.Count > 0 && lick.Notes.All(note => note.Fret >= lowShift);
    }

    private static string OverflowNote(Exercise lick, int delta)
    {
        var lowShift = 12 - delta;
        var text = $"这段转调后的最高品超过 {ComfortableMaxFret} 品——实际演奏时也可以选择下移 {lowShift} 品的低八度指法。";
        if (!CanShiftDownWhole(lick, delta))
            text += "原句里有空弦或低把位的音，低八度时那些音需要另找同音的低把位位置。";
        return text;
    }

    /// <summary>Best score across recorded transpose sessions (TransposeProgress has no best-score field).</summary>
    private int BestScore()
    {
        var best = 0;
        foreach (var session in _services.State.Sessions)
        {
            if (session.Type == SessionType.Transpose && session.Score is { } score)
                best = Math.Max(best, score);
        }
        return best;
    }

    // ------------------------------------------------------------------
    //  Small shared bits
    // ------------------------------------------------------------------

    private static Control HintLine(string text, string icon = "info", string color = Palette.Muted)
    {
        var grid = new Grid { ColumnDefinitions = new ColumnDefinitions("Auto,*"), ColumnSpacing = 6 };
        var mark = new IconControl(icon, 13, color) { VerticalAlignment = VerticalAlignment.Top, Margin = new Thickness(0, 2, 0, 0) };
        var body = Ui.T(text, 10.5, color, lineHeight: 1.55);
        Grid.SetColumn(body, 1);
        grid.Children.Add(mark);
        grid.Children.Add(body);
        return grid;
    }
}
