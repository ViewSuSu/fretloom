using Fretloom.Core;

namespace Fretloom.Core.Data;

/// <summary>
/// Short, style-specific fretboard phrases. Each lick is a real four-bar
/// exercise object, so the practice room, TAB view and audio synth can play it
/// without any special casing. Licks live beside — not inside — the main
/// exercise library and are reached through the phrase workshop.
/// </summary>
public static class LickLibrary
{
    public static readonly string[] Styles = ["布鲁斯", "摇滚", "乡村", "爵士", "民谣指弹", "放克"];

    public static IReadOnlyList<Exercise> All { get; } =
    [
        BuildBluesBoxRun(),
        BuildBluesTurnaround(),
        BuildRockPentatonicRace(),
        BuildRockDoubleStops(),
        BuildCountryRun(),
        BuildCountryBanjoRoll(),
        BuildJazzTwoFive(),
        BuildJazzArpeggio(),
        BuildFolkTravis(),
        BuildFolkDadgad(),
        BuildFunkE9(),
        BuildFunkDorian(),
    ];

    public static IReadOnlyDictionary<string, Exercise> ById { get; } =
        All.ToDictionary(exercise => exercise.Id, StringComparer.Ordinal);

    public static Exercise? Get(string? id) =>
        string.IsNullOrEmpty(id) ? null : ById.TryGetValue(id, out var exercise) ? exercise : null;

    // ------------------------------------------------------------------
    //  Helpers
    // ------------------------------------------------------------------

    private static ExerciseNote N(
        int stringNumber,
        int fret,
        double beat,
        double duration = 0.5,
        Technique technique = Technique.Normal,
        RightHand? right = null) => new()
        {
            String = stringNumber,
            Fret = fret,
            Beat = beat,
            Duration = duration,
            Technique = technique,
            Right = right,
        };

    private static BackingChord Chord(double beat, string name, int rootPc, ChordQuality quality) => new()
    {
        Beat = beat,
        Name = name,
        RootPc = rootPc,
        Quality = quality,
    };

    private static Exercise Build(
        string id,
        string title,
        string subtitle,
        string style,
        ExerciseCategory category,
        int level,
        int rootPc,
        ScaleId scaleId,
        TuningId tuning,
        int bpm,
        ExerciseTone tone,
        string focus,
        string description,
        string[] goals,
        string[] tips,
        string[] steps,
        string[] tags,
        ExerciseNote[] notes,
        BackingChord[] chords) => new()
        {
            Id = id,
            Title = title,
            Subtitle = subtitle,
            Style = style,
            Category = category,
            Level = level,
            RootPc = rootPc,
            ScaleId = scaleId,
            Tuning = tuning,
            Bpm = bpm,
            BeatsPerBar = 4,
            Bars = 4,
            DurationMin = 3,
            Tone = tone,
            Focus = focus,
            Description = description,
            Goals = goals,
            Tips = tips,
            Steps = steps,
            Tags = tags,
            Notes = notes.ToList(),
            Chords = chords.ToList(),
        };

    // ------------------------------------------------------------------
    //  Blues
    // ------------------------------------------------------------------

    private static Exercise BuildBluesBoxRun() => Build(
        "lick-blues-box-run", "蓝调起手式", "A 小调布鲁斯 · 第 5 品盒子", "布鲁斯",
        ExerciseCategory.Technique, 1, 9, ScaleId.Blues, TuningId.Standard, 84, ExerciseTone.Clay,
        "第 5 品 · 五声盒子 + ♭5 经过音",
        "最常用的 A 小调布鲁斯起手句：第五品的五声盒子，加上一个 ♭5 经过音，再落回根音 A。把这一句弹熟，你就有了即兴的第一块积木。",
        ["记住第 5 品的 A 小调布鲁斯盒子", "把 ♭5（D♯）当作经过音，而不是停留音", "在 A7–D7–E7 的伴奏里保持摇摆感"],
        ["♭5 只占半拍，滑向下一个 E 时最有味道", "根音 A 落在第 4 弦 7 品、第 2 弦 10 品", "先慢速 60 BPM，再回到 84 BPM"],
        ["只弹第 1 小节，熟悉盒子", "接上第 2–4 小节", "84 BPM 跟示范两遍"],
        ["布鲁斯", "小调五声", "♭5"],
        [
            N(4, 7, 0), N(3, 5, 0.5), N(3, 7, 1), N(3, 8, 1.5), N(2, 5, 2, 1), N(2, 8, 3), N(2, 5, 3.5),
            N(3, 7, 4), N(3, 5, 4.5), N(4, 7, 5), N(3, 5, 5.5), N(4, 7, 6, 1.5),
            N(2, 10, 8), N(2, 8, 8.5), N(2, 5, 9), N(3, 7, 9.5), N(3, 8, 10), N(2, 5, 10.5), N(2, 8, 11), N(2, 10, 11.5),
            N(4, 7, 12, 1), N(3, 5, 13), N(4, 7, 13.5, 1), N(5, 0, 15, 1),
        ],
        [
            Chord(0, "A7", 9, ChordQuality.Dominant7),
            Chord(4, "A7", 9, ChordQuality.Dominant7),
            Chord(8, "D7", 2, ChordQuality.Dominant7),
            Chord(12, "E7", 4, ChordQuality.Dominant7),
        ]);

    private static Exercise BuildBluesTurnaround() => Build(
        "lick-blues-turnaround", "蓝调回旋", "A 小调布鲁斯 · 回旋终止句", "布鲁斯",
        ExerciseCategory.Technique, 2, 9, ScaleId.Blues, TuningId.Standard, 76, ExerciseTone.Gold,
        "第 0–8 品 · 低音到高音的来回",
        "一段从低音区绕回高音区的 4 小节回旋句：A7 起、D7 答、A7 转、E7 收。它把第 2 品到第 8 品的音连起来，是 12 小节布鲁斯里最常用的收尾方式。",
        ["在 A7–D7–E7 之间把回旋句弹顺", "听出高音 A 与低音 A 的呼应", "收尾时稳稳落在 A 上"],
        ["第 2 小节的 D♯ 只经过一下，马上回到 E", "第 3 小节的高音 A 在第 2 弦 10 品", "低音 A 在第 5 弦空弦，弹完让它响足"],
        ["先弹第 1、3 小节的 A7 句", "再接第 2、4 小节", "76 BPM 跟示范，最后一遍不跟伴奏"],
        ["布鲁斯", "回旋句", "12 小节"],
        [
            N(4, 7, 0), N(3, 5, 0.5), N(4, 7, 1), N(4, 5, 1.5), N(4, 2, 2), N(4, 5, 2.5), N(4, 7, 3), N(3, 5, 3.5),
            N(3, 7, 4), N(3, 5, 4.5), N(4, 7, 5), N(3, 5, 5.5), N(3, 7, 6, 1), N(3, 8, 7), N(2, 5, 7.5),
            N(2, 5, 8), N(2, 8, 8.5), N(2, 5, 9), N(3, 7, 9.5), N(3, 5, 10), N(4, 7, 10.5), N(3, 5, 11), N(4, 7, 11.5),
            N(4, 2, 12), N(4, 5, 12.5), N(4, 7, 13), N(3, 5, 13.5), N(4, 7, 14, 1), N(4, 2, 15, 1),
        ],
        [
            Chord(0, "A7", 9, ChordQuality.Dominant7),
            Chord(4, "D7", 2, ChordQuality.Dominant7),
            Chord(8, "A7", 9, ChordQuality.Dominant7),
            Chord(12, "E7", 4, ChordQuality.Dominant7),
        ]);

    // ------------------------------------------------------------------
    //  Rock
    // ------------------------------------------------------------------

    private static Exercise BuildRockPentatonicRace() => Build(
        "lick-rock-pentatonic-race", "五声冲刺", "E 小调五声 · 0–12 品跑动", "摇滚",
        ExerciseCategory.Technique, 2, 4, ScaleId.MinorPentatonic, TuningId.Standard, 104, ExerciseTone.Ink,
        "全指板 · 0–12 品 · 开放把位到十二品",
        "从 6 弦空弦的 E 一路冲到 1 弦 12 品，再折返。用一条最直接的 E 小调五声跑动，把开放把位和十二品高把位连成同一个动作。",
        ["从空弦 E 一口气跑到 1 弦 12 品", "换弦时不中断节拍", "最后落回 E 根音，收得干净"],
        ["记住每根弦上的位置：6 弦 0-3-5、5 弦 0-2-5、4 弦 0-2-5、3 弦 0-2-4-7", "不要只靠眼睛找品：先看下一个音在哪根弦", "104 BPM 之前先用 80 BPM 把换弦练顺"],
        ["先弹前两小节（0–8 品）", "接上高把位再折返", "104 BPM 跟示范两遍"],
        ["摇滚", "小调五声", "全指板"],
        [
            N(6, 0, 0), N(6, 3, 0.5), N(6, 5, 1), N(5, 0, 1.5), N(5, 2, 2), N(5, 5, 2.5), N(4, 0, 3), N(4, 2, 3.5), N(4, 5, 4), N(3, 0, 4.5), N(3, 2, 5), N(3, 4, 5.5), N(3, 7, 6), N(2, 3, 6.5), N(2, 5, 7), N(2, 8, 7.5),
            N(1, 0, 8), N(1, 3, 8.5), N(1, 5, 9), N(1, 7, 9.5), N(1, 10, 10), N(1, 12, 10.5, 1),
            N(1, 10, 11.5), N(1, 7, 12), N(1, 5, 12.5), N(1, 3, 13), N(1, 0, 13.5), N(2, 8, 14), N(2, 5, 14.5), N(2, 3, 15), N(3, 7, 15.5),
        ],
        [
            Chord(0, "E5", 4, ChordQuality.Power5),
            Chord(4, "E5", 4, ChordQuality.Power5),
            Chord(8, "E5", 4, ChordQuality.Power5),
            Chord(12, "E5", 4, ChordQuality.Power5),
        ]);

    private static Exercise BuildRockDoubleStops() => Build(
        "lick-rock-double-stops", "双音推进", "E 小调五声 · 双音摇滚句", "摇滚",
        ExerciseCategory.Technique, 2, 4, ScaleId.MinorPentatonic, TuningId.Standard, 92, ExerciseTone.Clay,
        "第 5–12 品 · 双音与横按",
        "用三度双音把 E 小调五声推着往前走：食指横按、两根弦一起拨，声音立刻变厚。乐句从 5 品一路推到 12 品，是摇滚里最直接的加厚方式。",
        ["把每组双音的两根弦同时拨响", "在第 5–12 品之间保持双音形状不变", "感受反拍重音带来的推进感"],
        ["每组双音都要先按好两根弦再拨，不要扫到旁边的弦", "食指横按时，指尖侧边触弦最省力", "重音放在 1、2 拍之间，会更有摇滚的推动感"],
        ["慢速 70 BPM 把每组双音弹齐", "加上第 3–4 小节的高把位双音", "92 BPM 跟示范两遍"],
        ["摇滚", "双音", "五声"],
        [
            N(3, 7, 0), N(2, 8, 0), N(3, 7, 0.5), N(2, 8, 0.5), N(3, 9, 1), N(2, 10, 1), N(3, 9, 1.5), N(2, 10, 1.5),
            N(2, 8, 2), N(1, 7, 2), N(2, 8, 2.5), N(1, 7, 2.5), N(2, 5, 3), N(1, 5, 3), N(2, 5, 3.5), N(1, 5, 3.5),
            N(3, 9, 4), N(2, 10, 4), N(3, 9, 4.5), N(2, 10, 4.5), N(3, 7, 5), N(2, 8, 5), N(3, 7, 5.5), N(2, 8, 5.5),
            N(2, 8, 6), N(1, 7, 6), N(2, 8, 6.5), N(1, 7, 6.5), N(2, 5, 7), N(1, 5, 7), N(2, 5, 7.5), N(1, 5, 7.5),
            N(3, 12, 8), N(2, 12, 8), N(3, 12, 8.5), N(2, 12, 8.5), N(2, 10, 9), N(1, 10, 9), N(2, 10, 9.5), N(1, 10, 9.5),
            N(2, 8, 10), N(1, 7, 10), N(2, 8, 10.5), N(1, 7, 10.5), N(2, 10, 11), N(1, 10, 11), N(2, 10, 11.5), N(1, 10, 11.5),
            N(3, 9, 12), N(2, 10, 12), N(3, 9, 12.5), N(2, 10, 12.5), N(3, 7, 13), N(2, 8, 13), N(3, 7, 13.5), N(2, 8, 13.5),
            N(2, 8, 14), N(1, 7, 14), N(2, 8, 14.5), N(1, 7, 14.5), N(2, 5, 15), N(1, 5, 15), N(2, 5, 15.5), N(1, 5, 15.5),
        ],
        [
            Chord(0, "E5", 4, ChordQuality.Power5),
            Chord(4, "E5", 4, ChordQuality.Power5),
            Chord(8, "G5", 7, ChordQuality.Power5),
            Chord(12, "A5", 9, ChordQuality.Power5),
        ]);

    // ------------------------------------------------------------------
    //  Country
    // ------------------------------------------------------------------

    private static Exercise BuildCountryRun() => Build(
        "lick-country-g-run", "乡村双音", "G 大调 · 击勾弦滚动句", "乡村",
        ExerciseCategory.Technique, 1, 7, ScaleId.Major, TuningId.Standard, 100, ExerciseTone.Sage,
        "第 0–7 品 · G 大调五声与击勾弦",
        "G 大调五声音阶的乡村小句：从空弦的 G 一路滚到 1 弦 7 品，再落回低音 G。空弦与 2、3 品之间的击勾弦，带着班卓琴式的滚动感。",
        ["用击弦和勾弦把空弦音连起来", "记住 G 大调五声在 0–7 品的位置", "句尾回到低音 G，收得干净"],
        ["击弦用左手手指“敲”在品丝旁，不要靠右手再拨一次", "勾弦时手指带一点向下拨的力量", "空弦要让它响足，不要急着按下一个音"],
        ["先只用空弦与 2、3 品弹前两小节", "加上 5、7 品的高音", "100 BPM 跟示范两遍"],
        ["乡村", "G 大调", "击勾弦"],
        [
            N(3, 0, 0), N(3, 2, 0.5, technique: Technique.Hammer), N(2, 0, 1), N(2, 3, 1.5, technique: Technique.Hammer), N(1, 0, 2), N(2, 3, 2.5, technique: Technique.Pull), N(2, 0, 3), N(3, 2, 3.5, technique: Technique.Pull),
            N(3, 0, 4), N(2, 0, 4.5), N(2, 3, 5, technique: Technique.Hammer), N(1, 3, 5.5), N(1, 5, 6), N(1, 7, 6.5), N(1, 5, 7, technique: Technique.Pull), N(1, 3, 7.5, technique: Technique.Pull),
            N(1, 0, 8), N(2, 3, 8.5), N(2, 0, 9), N(3, 2, 9.5), N(3, 0, 10), N(3, 2, 10.5), N(2, 0, 11), N(2, 3, 11.5),
            N(1, 0, 12), N(2, 3, 12.5), N(2, 0, 13), N(3, 2, 13.5), N(3, 0, 14, 1), N(6, 3, 15, 1),
        ],
        [
            Chord(0, "G", 7, ChordQuality.Major),
            Chord(4, "C", 0, ChordQuality.Major),
            Chord(8, "G", 7, ChordQuality.Major),
            Chord(12, "D", 2, ChordQuality.Major),
        ]);

    private static Exercise BuildCountryBanjoRoll() => Build(
        "lick-country-banjo-roll", "班卓轮指", "C 大调 · 3–12 品滚动句", "乡村",
        ExerciseCategory.Technique, 2, 0, ScaleId.Major, TuningId.Standard, 108, ExerciseTone.Amber,
        "第 3–12 品 · 跨弦轮指",
        "C 大调的班卓琴式滚奏：从 5 弦 3 品一路滚到 1 弦 12 品，每拍都换一根弦。乡村吉他的“流水感”就来自这种跨弦的轮指顺序。",
        ["在 3–12 品之间完成跨弦滚动", "每拍换一根弦，声音不断线", "记住 5 弦 3 品到 1 弦 12 品的路线"],
        ["轮指的关键是右手顺序，先慢速把 p-i-m-a 的顺序练成习惯", "高把位时左手不要用力捏琴颈，拇指轻靠琴颈背面", "跟节拍器时先把每一拍的第一下弹准，再管后面的音"],
        ["只弹第 1 小节，练熟跨弦顺序", "接上 5–12 品的滚动", "108 BPM 跟示范两遍"],
        ["乡村", "C 大调", "跨把位"],
        [
            N(5, 3, 0, right: RightHand.P), N(4, 5, 0.5, right: RightHand.I), N(3, 5, 1, right: RightHand.M), N(2, 5, 1.5, right: RightHand.A), N(2, 8, 2, right: RightHand.M), N(2, 5, 2.5, right: RightHand.I), N(3, 5, 3, right: RightHand.M), N(4, 5, 3.5, right: RightHand.I),
            N(3, 5, 4, right: RightHand.I), N(2, 5, 4.5, right: RightHand.M), N(2, 8, 5, right: RightHand.A), N(1, 8, 5.5, right: RightHand.A), N(1, 10, 6, right: RightHand.A), N(1, 8, 6.5, right: RightHand.M), N(2, 8, 7, right: RightHand.M), N(2, 5, 7.5, right: RightHand.I),
            N(4, 7, 8, right: RightHand.P), N(2, 5, 8.5, right: RightHand.I), N(2, 10, 9, right: RightHand.A), N(1, 8, 9.5, right: RightHand.A), N(1, 7, 10, right: RightHand.A), N(2, 10, 10.5, right: RightHand.M), N(2, 5, 11, right: RightHand.I), N(3, 5, 11.5, right: RightHand.M),
            N(2, 6, 12, right: RightHand.M), N(2, 10, 12.5, right: RightHand.A), N(1, 8, 13, right: RightHand.A), N(1, 12, 13.5, right: RightHand.A), N(1, 10, 14, right: RightHand.A), N(1, 8, 14.5, right: RightHand.M), N(2, 10, 15, right: RightHand.M), N(2, 8, 15.5, right: RightHand.I),
        ],
        [
            Chord(0, "C", 0, ChordQuality.Major),
            Chord(4, "G", 7, ChordQuality.Major),
            Chord(8, "Am", 9, ChordQuality.Minor),
            Chord(12, "F", 5, ChordQuality.Major),
        ]);

    // ------------------------------------------------------------------
    //  Jazz
    // ------------------------------------------------------------------

    private static Exercise BuildJazzTwoFive() => Build(
        "lick-jazz-ii-v", "爵士 II–V", "Dm7–G7–Cmaj7 · 3–10 品", "爵士",
        ExerciseCategory.Technique, 2, 0, ScaleId.Major, TuningId.Standard, 88, ExerciseTone.Ink,
        "第 3–10 品 · II–V–I 线条",
        "Dm7 → G7 → Cmaj7 是爵士里最常见的 II–V–I。这句在第 3 到第 10 品之间走一条平滑的线条，用相邻音连接和弦音，而不是直接跳琶音。",
        ["听出 Dm7–G7–Cmaj7 的和声走向", "用相邻音把三个和弦连成一条线", "句尾落在 C 上，让进行有归属感"],
        ["第 2 小节的 G7 是整句的转折，别急着跳到 Cmaj7", "C 大调音阶就是这句的素材，先把它弹熟", "每个和弦换的时候，左手尽量留在同一片把位"],
        ["只弹 Dm7 与 G7 两小节", "接上 Cmaj7 的解决", "88 BPM 跟伴奏两遍"],
        ["爵士", "II–V–I", "C 大调"],
        [
            N(3, 7, 0), N(2, 6, 0.5), N(2, 10, 1), N(1, 8, 1.5), N(1, 7, 2), N(2, 10, 2.5), N(2, 6, 3), N(3, 7, 3.5),
            N(2, 8, 4), N(1, 7, 4.5), N(1, 10, 5), N(2, 6, 5.5), N(2, 5, 6), N(3, 7, 6.5), N(3, 4, 7), N(4, 5, 7.5),
            N(3, 5, 8), N(2, 5, 8.5), N(2, 8, 9), N(1, 7, 9.5), N(1, 8, 10), N(1, 7, 10.5), N(2, 8, 11), N(2, 5, 11.5),
            N(3, 7, 12), N(2, 5, 12.5), N(2, 8, 13), N(2, 5, 13.5), N(3, 5, 14, 1), N(5, 3, 15, 1),
        ],
        [
            Chord(0, "Dm7", 2, ChordQuality.Minor7),
            Chord(4, "G7", 7, ChordQuality.Dominant7),
            Chord(8, "Cmaj7", 0, ChordQuality.Major7),
            Chord(12, "Cmaj7", 0, ChordQuality.Major7),
        ]);

    private static Exercise BuildJazzArpeggio() => Build(
        "lick-jazz-arpeggio", "七和弦分解", "Cmaj7–Am7–Dm7–G7 · 4–10 品", "爵士",
        ExerciseCategory.Technique, 2, 0, ScaleId.Major, TuningId.Standard, 84, ExerciseTone.Clay,
        "第 4–10 品 · 七和弦琶音",
        "把 Cmaj7、Am7、Dm7、G7 四个七和弦拆成琶音，在 4–10 品之间画出四条不同的线。爵士乐句的骨架就是这些和弦音，先弹清楚骨架，再往里面加经过音。",
        ["分别弹出四个七和弦的 1–3–5–7 音", "在 4–10 品之间找到每个和弦的琶音位置", "换和弦时只移动最少的距离"],
        ["先不跟伴奏，把每个和弦的四个音慢慢弹准", "每个琶音上行再下行，注意 7 音到根音的连接", "84 BPM 时如果乱了，回到 60 BPM 重新建立位置"],
        ["先弹 Cmaj7 与 Am7 两小节", "再接 Dm7 与 G7", "84 BPM 跟示范两遍"],
        ["爵士", "七和弦", "琶音"],
        [
            N(3, 5, 0), N(2, 5, 0.5), N(2, 8, 1), N(1, 7, 1.5), N(1, 8, 2), N(1, 7, 2.5), N(2, 8, 3), N(2, 5, 3.5),
            N(4, 7, 4), N(3, 5, 4.5), N(2, 5, 5), N(2, 8, 5.5), N(2, 10, 6), N(2, 8, 6.5), N(2, 5, 7), N(3, 5, 7.5),
            N(3, 7, 8), N(2, 6, 8.5), N(2, 10, 9), N(1, 8, 9.5), N(1, 10, 10), N(1, 8, 10.5), N(2, 10, 11), N(2, 6, 11.5),
            N(4, 5, 12), N(3, 4, 12.5), N(3, 7, 13), N(2, 6, 13.5), N(2, 8, 14), N(2, 6, 14.5), N(3, 7, 15), N(3, 4, 15.5),
        ],
        [
            Chord(0, "Cmaj7", 0, ChordQuality.Major7),
            Chord(4, "Am7", 9, ChordQuality.Minor7),
            Chord(8, "Dm7", 2, ChordQuality.Minor7),
            Chord(12, "G7", 7, ChordQuality.Dominant7),
        ]);

    // ------------------------------------------------------------------
    //  Folk / fingerstyle
    // ------------------------------------------------------------------

    private static Exercise BuildFolkTravis() => Build(
        "lick-folk-travis", "Travis 小句", "C 大调 · 交替低音 · 0–7 品", "民谣指弹",
        ExerciseCategory.Fingerstyle, 2, 0, ScaleId.Major, TuningId.Standard, 76, ExerciseTone.Forest,
        "第 0–7 品 · p 拇指交替低音",
        "最经典的 Travis 交替低音小句：拇指在 C–G 两根低音弦之间来回，食指与中指在上方补上旋律。它从 0 品走到 7 品，把开放把位的声音织成一张网。",
        ["让拇指在低音弦上保持稳定的交替", "在低音之间加入高音旋律", "从 0 品到 7 品保持右手顺序不乱"],
        ["拇指负责低音，食指、中指、无名指负责高音，不要互相抢", "先只弹拇指的低音，把两拍一换的钟摆练稳", "高音旋律在换和弦时要提前准备好手指"],
        ["只弹拇指低音与空弦高音", "加入 C–Am–F–G 的高音旋律", "76 BPM 跟示范两遍"],
        ["民谣指弹", "Travis", "交替低音"],
        [
            N(5, 3, 0, right: RightHand.P), N(1, 0, 0, right: RightHand.A), N(3, 0, 0.5, right: RightHand.I), N(2, 1, 1, right: RightHand.M), N(3, 0, 1.5, right: RightHand.I), N(4, 2, 2, right: RightHand.P), N(1, 3, 2, right: RightHand.A), N(3, 0, 2.5, right: RightHand.I), N(2, 1, 3, right: RightHand.M), N(3, 0, 3.5, right: RightHand.I),
            N(5, 0, 4, right: RightHand.P), N(1, 0, 4, right: RightHand.A), N(3, 0, 4.5, right: RightHand.I), N(2, 1, 5, right: RightHand.M), N(3, 0, 5.5, right: RightHand.I), N(4, 2, 6, right: RightHand.P), N(1, 5, 6, right: RightHand.A), N(3, 0, 6.5, right: RightHand.I), N(2, 1, 7, right: RightHand.M), N(3, 0, 7.5, right: RightHand.I),
            N(4, 3, 8, right: RightHand.P), N(3, 2, 8, right: RightHand.I), N(2, 1, 8.5, right: RightHand.M), N(2, 6, 9, right: RightHand.M), N(2, 1, 9.5, right: RightHand.M), N(4, 3, 10, right: RightHand.P), N(1, 5, 10, right: RightHand.A), N(2, 1, 10.5, right: RightHand.M), N(3, 2, 11, right: RightHand.I), N(2, 1, 11.5, right: RightHand.M),
            N(3, 0, 12, right: RightHand.I), N(1, 3, 12, right: RightHand.A), N(2, 3, 12.5, right: RightHand.M), N(2, 0, 13, right: RightHand.M), N(2, 3, 13.5, right: RightHand.M), N(3, 0, 14, right: RightHand.I), N(1, 7, 14, right: RightHand.A), N(2, 3, 14.5, right: RightHand.M), N(3, 0, 15, right: RightHand.I), N(2, 0, 15.5, right: RightHand.M),
        ],
        [
            Chord(0, "C", 0, ChordQuality.Major),
            Chord(4, "Am", 9, ChordQuality.Minor),
            Chord(8, "F", 5, ChordQuality.Major),
            Chord(12, "G", 7, ChordQuality.Major),
        ]);

    private static Exercise BuildFolkDadgad() => Build(
        "lick-folk-dadgad", "DADGAD 涟漪", "D 大调 · 空弦与 12 品泛音", "民谣指弹",
        ExerciseCategory.Fingerstyle, 2, 2, ScaleId.Major, TuningId.Dadgad, 72, ExerciseTone.Sage,
        "第 0–12 品 · DADGAD 开放弦与泛音",
        "DADGAD 的开放弦与 12 品泛音，是民谣指弹里最通透的声音。这句只用空弦、12 品泛音与一次低音 D，把第 0 品到第 12 品的空间全部打开。",
        ["记住 DADGAD 六根空弦的音：D A D G A D", "用自然泛音弹出 12 品的清亮音色", "让空弦自然延音，留出呼吸"],
        ["左手轻触 12 品品丝正上方，拨弦后立刻离开", "空弦要让它响足，不要用手掌碰住", "先用慢速把每个空弦音听清楚"],
        ["只弹六根空弦，熟悉 DADGAD 的声音", "加入 12 品泛音", "72 BPM 跟示范两遍"],
        ["民谣指弹", "DADGAD", "泛音"],
        [
            N(6, 0, 0, right: RightHand.P), N(4, 0, 0, right: RightHand.M), N(2, 0, 0.5, right: RightHand.A), N(1, 0, 1, right: RightHand.A), N(2, 0, 1.5, right: RightHand.M), N(3, 0, 2, right: RightHand.I), N(2, 0, 2.5, right: RightHand.M), N(1, 0, 3, right: RightHand.A), N(2, 0, 3.5, right: RightHand.M),
            N(6, 12, 4, technique: Technique.Harmonic), N(5, 12, 4.5, technique: Technique.Harmonic), N(4, 12, 5, technique: Technique.Harmonic), N(3, 12, 5.5, technique: Technique.Harmonic), N(2, 12, 6, technique: Technique.Harmonic), N(1, 12, 6.5, technique: Technique.Harmonic), N(2, 12, 7, technique: Technique.Harmonic), N(1, 12, 7.5, technique: Technique.Harmonic),
            N(4, 0, 8, right: RightHand.P), N(2, 0, 8.5, right: RightHand.A), N(1, 0, 9, right: RightHand.A), N(2, 0, 9.5, right: RightHand.M), N(3, 0, 10, right: RightHand.I), N(2, 0, 10.5, right: RightHand.M), N(1, 0, 11, right: RightHand.A), N(2, 0, 11.5, right: RightHand.M),
            N(6, 0, 12, right: RightHand.P), N(2, 0, 12, right: RightHand.A), N(3, 0, 12.5, right: RightHand.I), N(2, 0, 13, right: RightHand.M), N(1, 0, 13.5, right: RightHand.A), N(2, 0, 14, right: RightHand.M), N(4, 0, 14.5, right: RightHand.M), N(6, 0, 15, 1, right: RightHand.P),
        ],
        [
            Chord(0, "D", 2, ChordQuality.Major),
            Chord(4, "D", 2, ChordQuality.Major),
            Chord(8, "G", 7, ChordQuality.Major),
            Chord(12, "D", 2, ChordQuality.Major),
        ]);

    // ------------------------------------------------------------------
    //  Funk
    // ------------------------------------------------------------------

    private static Exercise BuildFunkE9() => Build(
        "lick-funk-e9", "E9 切分", "E Mixolydian · 0–12 品放克句", "放克",
        ExerciseCategory.Technique, 2, 4, ScaleId.Mixolydian, TuningId.Standard, 100, ExerciseTone.Gold,
        "第 0–12 品 · 16 分切分与反拍",
        "E9 的切分放克句：前两小节在第 0–3 品，后两小节跳到第 5–12 品。16 分音符的断奏、空拍和短促的闷音感，加上高把位的同一条音型，让整条琴颈都能放克。",
        ["把 16 分音符的切分弹得短促干净", "前两小节在低把位、后两小节跳到高把位", "重音落在反拍上，让律动站稳"],
        ["每个音都要弹得短，左手在下一拍前轻轻松开", "先用节拍器 70 BPM 把空拍数清楚", "高把位的小指要放松，用指尖而不是指腹按弦"],
        ["先弹第 1 小节，跟着节拍数出空拍", "接上高把位的第 3–4 小节", "100 BPM 跟示范两遍"],
        ["放克", "E9", "切分", "全指板"],
        [
            N(4, 2, 0, 0.25), N(3, 1, 0.75, 0.25), N(2, 0, 1, 0.25), N(2, 3, 1.5, 0.25), N(2, 0, 2, 0.25), N(3, 1, 2.5, 0.25), N(4, 2, 2.75, 0.25), N(2, 0, 3.25, 0.25), N(2, 3, 3.5, 0.25), N(1, 0, 3.75, 0.25),
            N(4, 2, 4, 0.25), N(3, 1, 4.75, 0.25), N(2, 0, 5, 0.25), N(2, 3, 5.5, 0.25), N(1, 0, 6, 0.25), N(2, 3, 6.5, 0.25), N(2, 0, 6.75, 0.25), N(3, 1, 7.25, 0.25), N(4, 2, 7.5, 0.25), N(2, 3, 7.75, 0.25),
            N(2, 5, 8, 0.25), N(2, 9, 8.5, 0.25), N(1, 7, 8.75, 0.25), N(1, 10, 9.25, 0.25), N(1, 12, 9.5, 0.25), N(1, 10, 10, 0.25), N(1, 7, 10.5, 0.25), N(2, 9, 10.75, 0.25), N(2, 5, 11.25, 0.25), N(1, 10, 11.5, 0.25),
            N(2, 5, 12, 0.25), N(2, 9, 12.5, 0.25), N(1, 7, 12.75, 0.25), N(1, 10, 13.25, 0.25), N(1, 12, 13.5, 0.25), N(1, 10, 14, 0.25), N(1, 7, 14.5, 0.25), N(2, 9, 14.75, 0.25), N(2, 5, 15.25, 0.75),
        ],
        [
            Chord(0, "E9", 4, ChordQuality.Dominant7),
            Chord(4, "E9", 4, ChordQuality.Dominant7),
            Chord(8, "E9", 4, ChordQuality.Dominant7),
            Chord(12, "E9", 4, ChordQuality.Dominant7),
        ]);

    private static Exercise BuildFunkDorian() => Build(
        "lick-funk-dorian", "Dorian 切分", "D Dorian · 第 5–10 品放克句", "放克",
        ExerciseCategory.Technique, 2, 2, ScaleId.Dorian, TuningId.Standard, 96, ExerciseTone.Forest,
        "第 5–10 品 · D Dorian 16 分切分",
        "D Dorian 的放克切分句，集中在第 5–10 品。它用 16 分音符的短促音型，把 Dm7 的根音、♭3 与小 7 度串起来；把重音放在反拍，律动就出来了。",
        ["在 5–10 品里弹出 D Dorian 的切分句", "把 16 分音符弹得短而清晰", "重音放在反拍，保持律动"],
        ["D Dorian 与 C 大调同音，只是把 D 当作根音", "每个短音之间留一点空隙，不要糊成一片", "先跟着节拍器把 16 分音符数成“1-e-and-a”"],
        ["慢速 70 BPM 弹前两小节", "接上第 3–4 小节", "96 BPM 跟示范两遍"],
        ["放克", "Dorian", "切分"],
        [
            N(3, 7, 0, 0.25), N(2, 6, 0.5, 0.25), N(2, 8, 0.75, 0.25), N(2, 10, 1.25, 0.25), N(1, 8, 1.5, 0.25), N(2, 10, 2, 0.25), N(2, 8, 2.5, 0.25), N(2, 6, 2.75, 0.25), N(3, 7, 3.25, 0.25), N(2, 5, 3.5, 0.25),
            N(3, 7, 4, 0.25), N(2, 6, 4.5, 0.25), N(2, 8, 4.75, 0.25), N(2, 10, 5.25, 0.25), N(1, 7, 5.5, 0.25), N(1, 8, 6, 0.25), N(1, 7, 6.5, 0.25), N(2, 10, 6.75, 0.25), N(2, 8, 7.25, 0.25), N(2, 6, 7.5, 0.25),
            N(1, 10, 8, 0.25), N(1, 8, 8.5, 0.25), N(2, 10, 8.75, 0.25), N(2, 8, 9.25, 0.25), N(2, 6, 9.5, 0.25), N(2, 5, 10, 0.25), N(3, 7, 10.5, 0.25), N(2, 6, 10.75, 0.25), N(2, 8, 11.25, 0.25), N(2, 10, 11.5, 0.25),
            N(3, 7, 12, 0.25), N(2, 8, 12.5, 0.25), N(2, 10, 12.75, 0.25), N(1, 8, 13.25, 0.25), N(1, 10, 13.5, 0.25), N(2, 10, 14, 0.25), N(2, 8, 14.5, 0.25), N(2, 6, 14.75, 0.25), N(3, 7, 15.25, 0.75),
        ],
        [
            Chord(0, "Dm7", 2, ChordQuality.Minor7),
            Chord(4, "Dm7", 2, ChordQuality.Minor7),
            Chord(8, "G7", 7, ChordQuality.Dominant7),
            Chord(12, "Dm7", 2, ChordQuality.Minor7),
        ]);
}
