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
/// 转调练习：选择乐句与目标调，5 题一轮计算半音品数差并查看转调后的六线谱。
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
                _root.Children.Add(BuildOriginalCard(withPreviewPlay: true));
                break;
        }
        _building = false;
    }

    private Control BuildHeader()
    {
        const string title = "转调练习";
        const string subtitle = "计算目标调与原调的半音品数差，并在指板上整体平移乐句。";
        var progress = _services.State.TransposeProgress;
        if (progress.Rounds <= 0) return Ui.PageTitle(string.Empty, title, subtitle);
        var badge = Ui.BadgeWithIcon($"最佳 {BestScore()}/{RoundLength}", "trophy", "sage");
        AutomationProperties.SetAutomationId(badge, "transpose-best");
        return Ui.PageTitle(string.Empty, title, subtitle, badge);
    }

    private Control BuildSetupCard()
    {
        var sourcePc = MusicTheory.NormalizePc(_lick.RootPc);
        var sourceKey = MusicTheory.ScaleLabel(sourcePc, _lick.ScaleId);

        var fields = new AdaptiveGrid { MinItemWidth = 260, MaxColumns = 2, ColumnSpacing = 16, RowSpacing = 12 };

        var lickCombo = new ComboBox
        {
            ItemsSource = LickLibrary.All.Select(lick => $"{lick.Style} · {lick.Title}").ToList(),
            SelectedIndex = Math.Max(0, IndexOfLick(_lick)),
            MinHeight = 34,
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
            Ui.T("选择原句", 11, Palette.Muted, FontWeight.SemiBold, wrap: false),
            lickCombo,
            Ui.Mono($"原调 {sourceKey} · {_lick.Bpm} BPM · {_lick.Bars} 小节", 10.5, Palette.Muted, FontWeight.Medium)));

        var chips = new FlowPanel { HorizontalSpacing = 5, VerticalSpacing = 5 };
        chips.Children.Add(TargetChip(-1, "随机"));
        foreach (var root in MusicTheory.Roots)
        {
            if (root.Pc == sourcePc) continue;
            chips.Children.Add(TargetChip(root.Pc, root.Name));
        }
        fields.Children.Add(Ui.VStack(5,
            Ui.T("目标调", 11, Palette.Muted, FontWeight.SemiBold, wrap: false),
            chips,
            Ui.T(_targetPc < 0 ? "随机抽取 5 个不同调性。" : $"首题使用 {MusicTheory.RootName(_targetPc)} 调，其余 4 题随机。", 11, Palette.Muted)));

        var start = Ui.Btn("开始 5 题测试", "amber", "play", StartRound, automationId: "transpose-start");
        var footer = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto"), ColumnSpacing = 12 };
        footer.Children.Add(Ui.T("相隔几个半音即平移几品，答题后可对照转调后的六线谱并 A/B 试听。", 11.5, Palette.Muted));
        Grid.SetColumn(start, 1);
        start.VerticalAlignment = VerticalAlignment.Center;
        footer.Children.Add(start);

        return Ui.Card(Ui.VStack(14, fields, Ui.Divider(1, 0), footer), padding: 16, radius: 10);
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

    private Control BuildOriginalCard(bool withPreviewPlay = false)
    {
        var sourceKey = MusicTheory.ScaleLabel(_lick.RootPc, _lick.ScaleId);
        var left = Ui.VStack(2,
            Ui.HStack(8, Ui.T($"原句：《{_lick.Title}》", 15, Palette.Ink, FontWeight.SemiBold, wrap: false), Ui.Badge(_lick.Style ?? "乐句", "outline")),
            Ui.Mono($"原调 {sourceKey} · {_lick.Bpm} BPM · {_lick.Bars} 小节", 11, Palette.Muted, FontWeight.Medium));

        var head = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto"), ColumnSpacing = 10 };
        head.Children.Add(left);
        if (withPreviewPlay)
        {
            var play = Ui.Btn("试听原句", "secondary", "volume", PlayOriginal, small: true);
            play.VerticalAlignment = VerticalAlignment.Center;
            Grid.SetColumn(play, 1);
            head.Children.Add(play);
        }

        return Ui.Card(Ui.VStack(10, head, BuildTab(_lick, "transpose-tab-original")), padding: 16, radius: 10);
    }

    private Control BuildQuestionCard()
    {
        var question = _questions[_index];
        var answered = _selected >= 0;
        var sourceKey = MusicTheory.ScaleLabel(_lick.RootPc, _lick.ScaleId);
        var targetKey = MusicTheory.ScaleLabel(question.TargetPc, _lick.ScaleId);

        var content = new StackPanel { Spacing = 12 };

        var top = new Grid { ColumnDefinitions = new ColumnDefinitions("Auto,*,Auto"), ColumnSpacing = 12 };
        top.Children.Add(Ui.Mono($"{_index + 1} / {RoundLength}", 13, Palette.Ink, FontWeight.Bold));

        var dots = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 4, VerticalAlignment = VerticalAlignment.Center };
        for (var i = 0; i < RoundLength; i += 1)
        {
            var color = i < _answers.Count ? (_answers[i] ? Palette.Success : Palette.Danger) : i == _index ? Palette.Amber : Palette.Line;
            dots.Children.Add(new Border { Width = 7, Height = 7, CornerRadius = new CornerRadius(2), Background = Palette.Brush(color), VerticalAlignment = VerticalAlignment.Center });
        }
        Grid.SetColumn(dots, 1);
        top.Children.Add(dots);

        var streak = Ui.Mono($"连对 {_streak}", 11, _streak >= 2 ? Palette.AmberDeep : Palette.Muted, FontWeight.SemiBold);
        Grid.SetColumn(streak, 2);
        top.Children.Add(streak);
        content.Children.Add(top);
        content.Children.Add(new LineProgress((_index + (answered ? 1 : 0)) / (double)RoundLength, Palette.Amber, Palette.PaperDeep, 4));

        var prompt = Ui.VStack(3,
            Ui.T($"原调：{sourceKey}", 12, Palette.Muted, FontWeight.Medium),
            Ui.T($"将《{_lick.Title}》整体向上移至 {targetKey}，需要移动几品？", 17, Palette.Ink, FontWeight.SemiBold));
        AutomationProperties.SetAutomationId(prompt.Children[1], "transpose-question");
        content.Children.Add(prompt);

        var options = new AdaptiveGrid { MinItemWidth = 118, MaxColumns = 4, ColumnSpacing = 10, RowSpacing = 10 };
        for (var i = 0; i < question.Options.Count; i += 1) options.Children.Add(BuildOption(i, question, answered));
        content.Children.Add(options);

        if (answered) content.Children.Add(BuildFeedback(question, sourceKey, targetKey));
        else content.Children.Add(Ui.T("选择半音品数差，答题后立即展示转调后的完整 TAB。", 11.5, Palette.Muted));

        return Ui.Card(content, padding: 18, radius: 10);
    }

    private Button BuildOption(int optionIndex, TransposeQuestion question, bool answered)
    {
        var value = question.Options[optionIndex];
        var isCorrect = optionIndex == question.CorrectIndex;
        var chosen = _selected == optionIndex;

        var bg = Palette.Surface;
        var border = Palette.LineStrong;
        var fg = Palette.Ink;
        var opacity = 1.0;
        string? mark = null;
        if (answered)
        {
            if (isCorrect) { bg = Palette.Success; border = Palette.Success; fg = Palette.White; mark = "check"; }
            else if (chosen) { bg = Palette.Danger; border = Palette.Danger; fg = Palette.White; mark = "x"; }
            else opacity = 0.45;
        }

        var label = Ui.Mono($"{value} 品", 16, fg, FontWeight.Bold, alignment: TextAlignment.Center);
        Control body = mark is null
            ? label
            : new StackPanel { Orientation = Orientation.Horizontal, Spacing = 5, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center, Children = { label, new IconControl(mark, 14, Palette.White, false, 2.5) } };

        var button = new Button
        {
            Background = Palette.Brush(bg),
            BorderBrush = Palette.Brush(border),
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(8),
            Padding = new Thickness(10, 12),
            MinHeight = 50,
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
        if (!answered)
        {
            button.PointerEntered += (_, _) => { button.Background = Palette.Brush(Palette.PaperSoft); button.BorderBrush = Palette.Brush(Palette.Amber); };
            button.PointerExited += (_, _) => { button.Background = Palette.Brush(bg); button.BorderBrush = Palette.Brush(border); };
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
            ? $"{sourceKey} → {targetKey} 相差 {delta} 个半音，上移 {delta} 品。" + (canLower ? $"也可下移 {lowShift} 品低八度演奏。" : string.Empty)
            : $"{sourceKey} → {targetKey} 相差 {delta} 个半音，正确答案为上移 {delta} 品。";

        var icon = new Border
        {
            Width = 26, Height = 26, CornerRadius = new CornerRadius(6),
            Background = Palette.Brush(isCorrect ? Palette.Success : Palette.Danger),
            Child = new IconControl(isCorrect ? "check" : "x", 14, Palette.White, false, 2.5),
            VerticalAlignment = VerticalAlignment.Center,
        };
        var copy = Ui.VStack(1,
            Ui.T(isCorrect ? "正确" : "错误", 13, isCorrect ? Palette.Success : Palette.Danger, FontWeight.SemiBold),
            Ui.T(text, 11.5, Palette.InkSoft, lineHeight: 1.55));
        var next = Ui.Btn(_index + 1 >= _questions.Count ? "查看结果" : "下一题", "primary", "arrow-right", GoNext, automationId: "transpose-next");
        _nextButton = next;
        next.VerticalAlignment = VerticalAlignment.Center;

        var head = new Grid { ColumnDefinitions = new ColumnDefinitions("Auto,*,Auto"), ColumnSpacing = 10 };
        head.Children.Add(icon);
        Grid.SetColumn(copy, 1);
        head.Children.Add(copy);
        Grid.SetColumn(next, 2);
        head.Children.Add(next);

        return new Border
        {
            Background = Palette.Brush(isCorrect ? Palette.SuccessSoft : Palette.DangerSoft),
            BorderBrush = Palette.Brush(isCorrect ? "#402C7A4B" : "#40C13B2E"),
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(8),
            Padding = new Thickness(13),
            Child = Ui.VStack(12, head, BuildTransposedSection(question, targetKey)),
        };
    }

    private Control BuildTransposedSection(TransposeQuestion question, string targetKey)
    {
        var transposed = TransposeExercise(_lick, question.TargetPc, question.Delta);
        var maxFret = transposed.Notes.Count > 0 ? transposed.Notes.Max(note => note.Fret) : 0;

        var label = Ui.HStack(8, Ui.T($"转调后 · {targetKey}", 12, Palette.Ink, FontWeight.SemiBold, wrap: false), Ui.Badge($"+{question.Delta} 品", "amber"));
        var listen = Ui.HStack(6,
            Ui.Btn("听原调", "secondary", "volume", PlayOriginal, small: true, automationId: "transpose-play-original"),
            Ui.Btn("听转调", "secondary", "volume", () => PlayExercise(transposed), small: true, automationId: "transpose-play-target"));
        var head = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto"), ColumnSpacing = 10 };
        head.Children.Add(label);
        Grid.SetColumn(listen, 1);
        head.Children.Add(listen);

        var section = new StackPanel { Spacing = 8 };
        section.Children.Add(head);
        section.Children.Add(BuildTab(transposed, "transpose-tab-target"));
        if (maxFret > ComfortableMaxFret)
            section.Children.Add(Ui.T(OverflowNote(_lick, question.Delta), 11, Palette.AmberInk, lineHeight: 1.5));
        return section;
    }

    private static Control BuildTab(Exercise exercise, string automationId)
    {
        var tab = new TabViewControl { Exercise = exercise, CurrentBeat = -1, ShowPlayhead = false, HorizontalAlignment = HorizontalAlignment.Left };
        AutomationProperties.SetAutomationId(tab, automationId);
        var scroll = new ScrollViewer { Content = tab, HorizontalScrollBarVisibility = ScrollBarVisibility.Auto, VerticalScrollBarVisibility = ScrollBarVisibility.Disabled };
        return new Border
        {
            Background = Palette.Brush(Palette.Surface),
            BorderBrush = Palette.Brush(Palette.Line),
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(8),
            ClipToBounds = true,
            Child = scroll,
        };
    }

    private Control BuildResultCard()
    {
        var total = RoundLength;
        var accuracy = _correct / (double)total;
        var best = Math.Max(BestScore(), _correct);

        var ring = new ProgressRingControl
        {
            Value = accuracy, RingSize = 116, StrokeWidth = 7.5, Color = Palette.Amber, TrackColor = Palette.PaperDeep,
            CenterMain = _correct.ToString(), CenterSub = $"/ {total}", MainSize = 34, MainColor = Palette.Ink, SubColor = Palette.Muted,
        };

        var copy = Ui.VStack(8,
            Ui.T($"本轮完成 · 《{_lick.Title}》", 18, Palette.Ink, FontWeight.SemiBold),
            Ui.Mono($"得分 {_correct}/{total} · 正确率 {Math.Round(accuracy * 100)}% · 用时 {_elapsed:0} 秒", 12, Palette.Muted, FontWeight.Medium));

        var stats = new AdaptiveGrid { MinItemWidth = 90, MaxColumns = 4, ColumnSpacing = 8, RowSpacing = 8 };
        stats.Children.Add(ResultStat("正确率", $"{Math.Round(accuracy * 100)}%"));
        stats.Children.Add(ResultStat("最长连对", $"{_bestStreak} 题"));
        stats.Children.Add(ResultStat("用时", $"{_elapsed:0} 秒"));
        stats.Children.Add(ResultStat("历史最佳", $"{best} / {total}"));
        copy.Children.Add(stats);

        var actions = new FlowPanel { HorizontalSpacing = 8, VerticalSpacing = 8 };
        actions.Children.Add(Ui.Btn("再来一轮", "amber", "rotate", StartRound, automationId: "transpose-restart"));
        actions.Children.Add(Ui.Btn("返回乐句库", "secondary", "arrow-right", () => { _services.StopAudio(); _services.Navigate("/licks"); }, automationId: "transpose-goto-licks"));
        actions.Children.Add(Ui.Btn("换一句", "ghost", null, BackToSetup, automationId: "transpose-change-lick"));
        copy.Children.Add(actions);

        var main = new SplitLayout { SideWidth = 148, Gap = 20, Breakpoint = 600, Children = { copy, new Border { Child = ring, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center } } };
        var card = Ui.Card(main, padding: 20, radius: 10);
        AutomationProperties.SetAutomationId(card, "transpose-result");
        return card;
    }

    private static Control ResultStat(string label, string value) =>
        Ui.Card(Ui.VStack(2, Ui.T(label, 10.5, Palette.Muted, FontWeight.Medium, wrap: false), Ui.Mono(value, 15, Palette.Ink, FontWeight.Bold)), padding: 9, radius: 8, background: Palette.PaperSoft);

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
        if (isCorrect) { _correct += 1; _streak += 1; _bestStreak = Math.Max(_bestStreak, _streak); }
        else _streak = 0;
        Build();
        Dispatcher.UIThread.Post(() => { if (_phase == "playing" && _selected >= 0) _nextButton?.Focus(); }, DispatcherPriority.Input);
    }

    private void GoNext()
    {
        if (_phase != "playing" || _selected < 0 || _index < 0 || _index >= _questions.Count) return;
        _services.StopAudio();
        if (_index + 1 >= _questions.Count) { FinishRound(); return; }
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
        _services.Toast($"转调练习完成 · {_correct}/{RoundLength} 正确");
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
        _services.PlayClip(_services.Synth.RenderExerciseSegment(exercise, 0, ExerciseLibrary.LengthBeats(exercise), exercise.Bpm, 1.0, guide: true, metronome: true, backing: false));
    }

    private static List<TransposeQuestion> GenerateQuestions(Exercise lick, int preferredTargetPc)
    {
        var sourcePc = MusicTheory.NormalizePc(lick.RootPc);
        var targets = new List<int>();
        if (preferredTargetPc >= 0 && preferredTargetPc < 12 && preferredTargetPc != sourcePc) targets.Add(preferredTargetPc);
        var pool = Enumerable.Range(0, 12).Where(pc => pc != sourcePc && !targets.Contains(pc)).OrderBy(_ => Random.Shared.Next()).ToList();
        foreach (var pc in pool) { if (targets.Count >= RoundLength) break; targets.Add(pc); }
        return targets.Select(pc => BuildQuestion(sourcePc, pc)).ToList();
    }

    private static TransposeQuestion BuildQuestion(int sourcePc, int targetPc)
    {
        var delta = SemitoneDistance(sourcePc, targetPc);
        var options = new List<int> { delta };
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

    private static Exercise TransposeExercise(Exercise lick, int targetPc, int delta)
    {
        var notes = lick.Notes.Select(note => new ExerciseNote
        {
            String = note.String, Fret = note.Fret + delta, Beat = note.Beat, Duration = note.Duration,
            Finger = note.Finger, Right = note.Right, Technique = note.Technique,
        }).ToList();
        var chords = lick.Chords?.Select(chord => TransposeChord(chord, delta)).ToList();
        return new Exercise
        {
            Id = lick.Id, Title = $"{lick.Title} · {MusicTheory.RootName(targetPc)} 调", Subtitle = lick.Subtitle,
            Style = lick.Style, Category = lick.Category, Level = lick.Level, RootPc = targetPc, ScaleId = lick.ScaleId,
            Tuning = lick.Tuning, Bpm = lick.Bpm, BeatsPerBar = lick.BeatsPerBar, Bars = lick.Bars,
            DurationMin = lick.DurationMin, Tone = lick.Tone, Focus = lick.Focus, Description = lick.Description,
            Goals = lick.Goals, Tips = lick.Tips, Steps = lick.Steps, Tags = lick.Tags, Notes = notes, Chords = chords, Featured = lick.Featured,
        };
    }

    private static BackingChord TransposeChord(BackingChord chord, int delta)
    {
        var rootPrefix = string.Empty;
        foreach (var root in MusicTheory.Roots)
            if (chord.Name.StartsWith(root.Name, StringComparison.Ordinal) && root.Name.Length > rootPrefix.Length) rootPrefix = root.Name;
        var suffix = rootPrefix.Length > 0 ? chord.Name[rootPrefix.Length..] : string.Empty;
        var rootPc = MusicTheory.NormalizePc(chord.RootPc + delta);
        return new BackingChord { Beat = chord.Beat, RootPc = rootPc, Quality = chord.Quality, Name = MusicTheory.RootName(rootPc) + suffix };
    }

    private static bool CanShiftDownWhole(Exercise lick, int delta)
    {
        var lowShift = 12 - delta;
        return lick.Notes.Count > 0 && lick.Notes.All(note => note.Fret >= lowShift);
    }

    private static string OverflowNote(Exercise lick, int delta)
    {
        var lowShift = 12 - delta;
        var text = $"最高品位超过 {ComfortableMaxFret} 品，实际演奏可改为下移 {lowShift} 品的低八度把位。";
        if (!CanShiftDownWhole(lick, delta)) text += "（原句含空弦音，低八度时需替换为同音低把位）";
        return text;
    }

    private int BestScore()
    {
        var best = 0;
        foreach (var session in _services.State.Sessions)
            if (session.Type == SessionType.Transpose && session.Score is { } score) best = Math.Max(best, score);
        return best;
    }
}
