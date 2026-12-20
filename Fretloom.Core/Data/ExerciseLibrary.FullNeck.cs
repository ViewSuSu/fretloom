using Fretloom.Core;

namespace Fretloom.Core.Data;

/// <summary>
/// Whole-neck material added for the "fretboard as a map" curriculum:
/// scale runs that travel from open strings up to the 15th fret, and the five
/// CAGED shapes for C major plus a run that links them from low to high positions.
/// Every exercise stays inside its declared scale and fills whole bars.
/// </summary>
public static partial class ExerciseLibrary
{
    private const int Muted = -1;

    /// <summary>Eighth-note helper for the whole-neck runs; the held notes pass an explicit duration.</summary>
    private static ExerciseNote Run(
        int stringNumber,
        int fret,
        double beat,
        double duration = 0.5,
        int? finger = null,
        RightHand? right = null,
        Technique technique = Technique.Normal) =>
        Note(stringNumber, fret, beat, duration, finger, right, technique);

    private sealed record CagedSpec(
        string Id,
        string Shape,
        string Position,
        string Title,
        string Subtitle,
        int[] Frets,
        int[] Fingers,
        RightHand?[] Right,
        int[] Pattern,
        int Bpm,
        int Level,
        ExerciseTone Tone,
        string RootHint,
        string[] Goals,
        string[] Tips,
        string[] Steps);

    private static CagedSpec[] CagedSpecs =>
    [
        new(
            "caged-c-shape", "C", "0–3 品", "C 型 · 开放把位琶音", "C 大调 · 0–3 品",
            [Muted, 3, 2, 0, 1, 0],
            [0, 3, 2, 0, 1, 0],
            [null, RightHand.P, RightHand.I, RightHand.M, RightHand.A, RightHand.I],
            [0, 1, 2, 3, 4, 3, 2, 1], 72, 1, ExerciseTone.Amber,
            "5 弦 3 品、2 弦 1 品",
            ["认出 C 型：0–3 品的按法与根音位置（5 弦 3 品、2 弦 1 品）", "用分解琶音把 C–E–G 三个音弹匀，不抢拍", "不查图也能在琴颈上摆出 C 型"],
            ["先按好整个 C 型，再逐弦拨响，确认没有闷音", "根音比其余音更重要：每次换型都先找到根音", "60 BPM 慢速两遍，再用原速跟示范"],
            ["只弹 C 型的三个根音，找到它们的位置", "60 BPM 跟弹完整分解琶音", "72 BPM 跟示范两遍"]),
        new(
            "caged-a-shape", "A", "3–5 品", "A 型 · 3–5 品琶音", "C 大调 · 3–5 品",
            [Muted, 3, 5, 5, 5, 3],
            [0, 1, 2, 3, 4, 1],
            [null, RightHand.P, RightHand.I, RightHand.M, RightHand.A, RightHand.I],
            [0, 1, 2, 3, 4, 3, 2, 1], 72, 1, ExerciseTone.Sage,
            "5 弦 3 品、2 弦 5 品",
            ["认出 A 型：3–5 品的按法与根音位置（5 弦 3 品、2 弦 5 品）", "记住 5 品小横按的食指位置", "把 C–G–C–E–G 的琶音弹成一条均匀的线"],
            ["A 型来自开放 A 和弦，只是整体上移三品", "食指横按 5 品时靠近品丝，其余手指立起来", "换到下一型前，先停在根音上听一秒"],
            ["只按 5 弦 3 品与 4–1 弦 5 品，听一遍完整和弦", "60 BPM 跟弹琶音", "72 BPM 跟示范两遍"]),
        new(
            "caged-g-shape", "G", "5–8 品", "G 型 · 5–8 品琶音", "C 大调 · 5–8 品",
            [8, 7, 5, 5, 5, 8],
            [3, 2, 1, 1, 1, 4],
            [RightHand.P, RightHand.I, RightHand.M, RightHand.A, RightHand.M, RightHand.I],
            [0, 1, 2, 3, 4, 5, 4, 3], 76, 2, ExerciseTone.Forest,
            "6 弦 8 品、1 弦 8 品",
            ["认出 G 型：5–8 品的按法与根音位置（6 弦 8 品、1 弦 8 品）", "在 6 根弦之间保持分解琶音的均匀", "从 G 型换回 C 型时先找根音"],
            ["G 型横跨六根弦，是五个形状里最宽的一个", "4–2 弦 5 品用小横按，6 弦 8 品与 1 弦 8 品用小指和无名指", "先弹低音三根弦，再加高音三根弦"],
            ["只弹 6、5、4 弦的低音琶音", "加上高音三根弦，60 BPM 跟弹", "76 BPM 跟示范两遍"]),
        new(
            "caged-e-shape", "E", "8–10 品", "E 型 · 8–10 品琶音", "C 大调 · 8–10 品",
            [8, 10, 10, 9, 8, 8],
            [1, 3, 4, 2, 1, 1],
            [RightHand.P, RightHand.I, RightHand.M, RightHand.A, RightHand.M, RightHand.I],
            [0, 1, 2, 3, 4, 5, 4, 3], 72, 2, ExerciseTone.Clay,
            "6 弦 8 品、1 弦 8 品",
            ["认出 E 型：8–10 品的按法与根音位置（6 弦 8 品、1 弦 8 品）", "食指大横按 8 品时，3 弦 9 品用中指按稳", "把 C–G–C–E–G–C 的分解弹成一条上行线"],
            ["E 型就是开放 E 和弦整体上移八品", "食指大横按要压住 6–1 弦，但别压到指板外", "高把位左手要放松，按弦只需刚好触到品丝"],
            ["只按大横按 8 品，逐弦确认音", "60 BPM 跟弹琶音", "72 BPM 跟示范两遍"]),
        new(
            "caged-d-shape", "D", "10–13 品", "D 型 · 10–13 品琶音", "C 大调 · 10–13 品",
            [Muted, Muted, 10, 12, 13, 12],
            [0, 0, 1, 3, 4, 2],
            [null, null, RightHand.P, RightHand.I, RightHand.M, RightHand.A],
            [0, 1, 2, 3, 2, 1, 2, 3], 70, 2, ExerciseTone.Gold,
            "4 弦 10 品、2 弦 13 品",
            ["认出 D 型：10–13 品的按法与根音位置（4 弦 10 品、2 弦 13 品）", "在只有四根弦发声的形状里保持分解均匀", "从 D 型回到 12 品的 C 型，完成一个循环"],
            ["D 型只弹 4–1 弦，6、5 弦要轻触闷住", "无名指按 2 弦 13 品，中指按 1 弦 12 品，别碰到相邻弦", "这是 CAGED 最靠高把位的形状，弹完可以回到 12 品的 C 型"],
            ["只弹四根弦，确认没有杂音", "60 BPM 跟弹琶音", "70 BPM 跟示范两遍"]),
    ];

    // ------------------------------------------------------------------
    //  Whole-neck scale runs
    // ------------------------------------------------------------------

    private static Exercise BuildLongLadderCMajor()
    {
        // E2 → G5 → E2. Three notes per string from the open low E up to fret 15,
        // then back down. 24 + 23 = 47 notes, 6 bars at 72 BPM.
        ExerciseNote[] up =
        [
            Run(6, 0, 0), Run(6, 1, 0.5), Run(6, 3, 1),
            Run(5, 0, 1.5), Run(5, 2, 2), Run(5, 3, 2.5),
            Run(4, 0, 3), Run(4, 2, 3.5), Run(4, 3, 4),
            Run(3, 0, 4.5), Run(3, 2, 5), Run(3, 4, 5.5),
            Run(2, 1, 6), Run(2, 3, 6.5), Run(2, 5, 7),
            Run(1, 1, 7.5), Run(1, 3, 8), Run(1, 5, 8.5),
            Run(1, 7, 9), Run(1, 8, 9.5), Run(1, 10, 10),
            Run(1, 12, 10.5), Run(1, 13, 11), Run(1, 15, 11.5, 1),
        ];

        ExerciseNote[] down =
        [
            Run(1, 13, 12.5), Run(1, 12, 13), Run(1, 10, 13.5),
            Run(1, 8, 14), Run(1, 7, 14.5), Run(1, 5, 15),
            Run(1, 3, 15.5), Run(1, 1, 16), Run(2, 5, 16.5),
            Run(2, 3, 17), Run(2, 1, 17.5), Run(3, 4, 18),
            Run(3, 2, 18.5), Run(3, 0, 19), Run(4, 3, 19.5),
            Run(4, 2, 20), Run(4, 0, 20.5), Run(5, 3, 21),
            Run(5, 2, 21.5), Run(5, 0, 22), Run(6, 3, 22.5),
            Run(6, 1, 23), Run(6, 0, 23.5),
        ];

        return new Exercise
        {
            Id = "long-ladder-c-major",
            Title = "长阶",
            Subtitle = "C 大调全指板音阶 · 0–15 品",
            Category = ExerciseCategory.Scale,
            Level = 2,
            RootPc = 0,
            ScaleId = ScaleId.Major,
            Tuning = TuningId.Standard,
            Bpm = 72,
            BeatsPerBar = 4,
            Bars = 6,
            DurationMin = 5,
            Tone = ExerciseTone.Amber,
            Tags = ["全指板", "C 大调", "跨把位"],
            Focus = "全指板 · 0–15 品 · 三音一弦",
            Description = "从 6 弦空弦 E 出发，三音一弦一路爬到 1 弦 15 品，再原路返回。它不守任何一个把位——每三四个音就换一次窗口，让整条琴颈连成一条路。",
            Goals =
            [
                "从空弦一路弹到 15 品，再原路返回",
                "每个把位只停一下：先找根音，再找相邻音",
                "高把位（12–15 品）也保持同样的音色与均匀度",
            ],
            Tips =
            [
                "不要只背格子：记住每根弦上的三个音，是 1-2-4 或 1-3-4 的手指组合",
                "换把时先移动拇指，再移动手指，不要整只手跳过去",
                "12 品之后把注意力放在小指，别让它塌下来",
            ],
            Steps =
            [
                "先弹 0–7 品，再接着弹 8–15 品",
                "60 BPM 慢速两遍，听清每一个半音",
                "72 BPM 跟示范一遍",
            ],
            Notes = [.. up, .. down],
            Chords =
            [
                Chord(0, "C", 0, ChordQuality.Major),
                Chord(4, "Am", 9, ChordQuality.Minor),
                Chord(8, "F", 5, ChordQuality.Major),
                Chord(12, "G", 7, ChordQuality.Major),
                Chord(16, "C", 0, ChordQuality.Major),
                Chord(20, "C", 0, ChordQuality.Major),
            ],
        };
    }

    private static Exercise BuildRidgeGMajorFullNeck()
    {
        // G2 (6th string, fret 3) → G5 (1st string, fret 15) and back.
        ExerciseNote[] up =
        [
            Run(6, 3, 0), Run(6, 5, 0.5), Run(6, 7, 1),
            Run(5, 3, 1.5), Run(5, 5, 2), Run(5, 7, 2.5),
            Run(4, 4, 3), Run(4, 5, 3.5), Run(4, 7, 4),
            Run(3, 4, 4.5), Run(3, 5, 5), Run(3, 7, 5.5),
            Run(2, 5, 6), Run(2, 7, 6.5), Run(2, 8, 7),
            Run(1, 5, 7.5), Run(1, 7, 8), Run(1, 8, 8.5),
            Run(1, 10, 9), Run(1, 12, 9.5), Run(1, 14, 10),
            Run(1, 15, 10.5, 1),
        ];

        ExerciseNote[] down =
        [
            Run(1, 14, 11.5), Run(1, 12, 12), Run(1, 10, 12.5),
            Run(1, 8, 13), Run(1, 7, 13.5), Run(1, 5, 14),
            Run(2, 8, 14.5), Run(2, 7, 15), Run(2, 5, 15.5),
            Run(3, 7, 16), Run(3, 5, 16.5), Run(3, 4, 17),
            Run(4, 7, 17.5), Run(4, 5, 18), Run(4, 4, 18.5),
            Run(5, 7, 19), Run(5, 5, 19.5), Run(5, 3, 20),
            Run(6, 7, 20.5), Run(6, 5, 21), Run(6, 3, 21.5, 2.5),
        ];

        return new Exercise
        {
            Id = "ridge-g-major-full",
            Title = "山脊",
            Subtitle = "G 大调全指板音阶 · 0–15 品",
            Category = ExerciseCategory.Scale,
            Level = 2,
            RootPc = 7,
            ScaleId = ScaleId.Major,
            Tuning = TuningId.Standard,
            Bpm = 76,
            BeatsPerBar = 4,
            Bars = 6,
            DurationMin = 5,
            Tone = ExerciseTone.Sage,
            Tags = ["全指板", "G 大调", "跨把位"],
            Focus = "全指板 · 0–15 品 · 三音一弦",
            Description = "从 6 弦 3 品的 G 出发，三音一弦一路爬到 1 弦 15 品，再原路返回。把 G 大调的 F♯ 放在每一根弦上，整条琴颈都会亮起来。",
            Goals =
            [
                "从 6 弦 3 品弹到 1 弦 15 品，再原路返回",
                "在每一根弦上找到 G 大调的 F♯，不被它绊住",
                "换把时保持节拍不断，高把位音色不虚",
            ],
            Tips =
            [
                "先找到每一根弦上的 F♯：4 弦 4 品、2 弦 7 品、1 弦 14 品",
                "上行时用相邻手指依次落位，别让手指提前离开弦",
                "最后的长音留在 6 弦 3 品，让它自然延音",
            ],
            Steps =
            [
                "先弹 3–7 品这一段，确认 F♯ 的位置",
                "接上 8–15 品，60 BPM 慢速",
                "76 BPM 跟示范一遍",
            ],
            Notes = [.. up, .. down],
            Chords =
            [
                Chord(0, "G", 7, ChordQuality.Major),
                Chord(4, "Em", 4, ChordQuality.Minor),
                Chord(8, "C", 0, ChordQuality.Major),
                Chord(12, "D", 2, ChordQuality.Major),
                Chord(16, "G", 7, ChordQuality.Major),
                Chord(20, "G", 7, ChordQuality.Major),
            ],
        };
    }

    private static Exercise BuildTideAMinorPentatonicFullNeck()
    {
        // A2 (5th string open) → G5 (1st string, fret 15) and back.
        ExerciseNote[] up =
        [
            Run(5, 0, 0), Run(5, 3, 0.5), Run(5, 5, 1),
            Run(4, 2, 1.5), Run(4, 5, 2), Run(4, 7, 2.5),
            Run(3, 5, 3), Run(3, 7, 3.5), Run(3, 9, 4),
            Run(2, 8, 4.5), Run(2, 10, 5), Run(2, 13, 5.5),
            Run(1, 10, 6), Run(1, 12, 6.5), Run(1, 15, 7, 1),
        ];

        ExerciseNote[] down =
        [
            Run(1, 12, 8), Run(1, 10, 8.5),
            Run(2, 13, 9), Run(2, 10, 9.5), Run(2, 8, 10),
            Run(3, 9, 10.5), Run(3, 7, 11), Run(3, 5, 11.5),
            Run(4, 7, 12), Run(4, 5, 12.5), Run(4, 2, 13),
            Run(5, 5, 13.5), Run(5, 3, 14), Run(5, 0, 14.5, 1.5),
        ];

        return new Exercise
        {
            Id = "tide-a-minor-pentatonic-full",
            Title = "潮汐",
            Subtitle = "A 小调五声全指板 · 0–15 品",
            Category = ExerciseCategory.Scale,
            Level = 2,
            RootPc = 9,
            ScaleId = ScaleId.MinorPentatonic,
            Tuning = TuningId.Standard,
            Bpm = 72,
            BeatsPerBar = 4,
            Bars = 4,
            DurationMin = 4,
            Tone = ExerciseTone.Clay,
            Tags = ["全指板", "五声音阶", "跨把位"],
            Focus = "全指板 · 0–15 品 · 五声音阶",
            Description = "A 小调五声的五个音，从 5 弦空弦一路铺到 1 弦 15 品。它不困在第五品的方盒子里：用三音一弦把五个把位串起来，即兴时整条琴颈都是你的音区。",
            Goals =
            [
                "从 5 弦空弦一路弹到 1 弦 15 品，再原路返回",
                "记住五个音 A C D E G 在每根弦上的位置",
                "把五个把位连成一条线，而不是五个孤立的盒子",
            ],
            Tips =
            [
                "五声音阶没有半音，换把时更要靠耳朵记住每个音的距离",
                "先找到 A 的位置：5 弦空弦、4 弦 7 品、3 弦 14 品…",
                "高把位的 1 弦 10–15 品是这段的亮点，慢练时别赶",
            ],
            Steps =
            [
                "先弹 5–9 品的盒型，再向上接到 15 品",
                "60 BPM 跟弹完整音阶",
                "72 BPM 跟示范两遍",
            ],
            Notes = [.. up, .. down],
            Chords =
            [
                Chord(0, "Am", 9, ChordQuality.Minor),
                Chord(4, "C", 0, ChordQuality.Major),
                Chord(8, "G", 7, ChordQuality.Major),
                Chord(12, "Am", 9, ChordQuality.Minor),
            ],
        };
    }

    // ------------------------------------------------------------------
    //  CAGED shape arpeggios
    // ------------------------------------------------------------------

    private static (int String, int Fret, int? Finger, RightHand? Right)[] ShapeNotes(CagedSpec spec)
    {
        var notes = new List<(int, int, int?, RightHand?)>();
        for (var stringNumber = 6; stringNumber >= 1; stringNumber -= 1)
        {
            var index = 6 - stringNumber;
            var fret = spec.Frets[index];
            if (fret < 0) continue;
            var finger = spec.Fingers[index] > 0 ? spec.Fingers[index] : (int?)null;
            notes.Add((stringNumber, fret, finger, spec.Right[index]));
        }
        return notes.ToArray();
    }

    private static Exercise BuildCagedShape(string id)
    {
        var spec = CagedSpecs.First(item => item.Id == id);
        var shape = ShapeNotes(spec);
        var notes = new List<ExerciseNote>();
        for (var bar = 0; bar < 4; bar += 1)
        {
            for (var step = 0; step < 8; step += 1)
            {
                var chosen = shape[spec.Pattern[step]];
                notes.Add(Run(chosen.String, chosen.Fret, bar * 4 + step * 0.5, 0.5, chosen.Finger, chosen.Right));
            }
        }

        return new Exercise
        {
            Id = spec.Id,
            Title = spec.Title,
            Subtitle = spec.Subtitle,
            Category = ExerciseCategory.Fretboard,
            Level = spec.Level,
            RootPc = 0,
            ScaleId = ScaleId.Major,
            Tuning = TuningId.Standard,
            Bpm = spec.Bpm,
            BeatsPerBar = 4,
            Bars = 4,
            DurationMin = 3,
            Tone = spec.Tone,
            Tags = ["CAGED", $"{spec.Shape} 型", "琶音"],
            Focus = $"{spec.Shape} 型 · {spec.Position} · C 大调琶音",
            Description = $"{spec.Shape} 型是 C 大调在 {spec.Position} 的按法。这个练习把和弦拆成 C–E–G 的分解琶音，让你在真正按和弦之前，先把这个形状的每个音都弹清楚。",
            Goals = spec.Goals,
            Tips = spec.Tips,
            Steps = spec.Steps,
            Notes = notes,
            Chords =
            [
                Chord(0, "C", 0, ChordQuality.Major),
                Chord(4, "C", 0, ChordQuality.Major),
                Chord(8, "F", 5, ChordQuality.Major),
                Chord(12, "G", 7, ChordQuality.Major),
            ],
        };
    }

    private static Exercise BuildCagedFullNeck()
    {
        var notes = new List<ExerciseNote>();
        for (var shapeIndex = 0; shapeIndex < CagedSpecs.Length; shapeIndex += 1)
        {
            var spec = CagedSpecs[shapeIndex];
            var shape = ShapeNotes(spec);
            var startBeat = shapeIndex * 8.0;
            for (var step = 0; step < 16; step += 1)
            {
                var chosen = shape[spec.Pattern[step % 8]];
                notes.Add(Run(chosen.String, chosen.Fret, startBeat + step * 0.5, 0.5, chosen.Finger, chosen.Right));
            }
        }

        return new Exercise
        {
            Id = "caged-full-neck",
            Title = "五型贯通",
            Subtitle = "C 大调 · CAGED 全指板琶音",
            Category = ExerciseCategory.Fretboard,
            Level = 2,
            RootPc = 0,
            ScaleId = ScaleId.Major,
            Tuning = TuningId.Standard,
            Bpm = 68,
            BeatsPerBar = 4,
            Bars = 10,
            DurationMin = 4,
            Tone = ExerciseTone.Ink,
            Tags = ["CAGED", "全指板", "跨把位"],
            Focus = "CAGED 五型 · 0–13 品 · C 大调",
            Description = "同一个 C 大三和弦，从开放把位一路走到 13 品。每两小节换一种 CAGED 形状：C → A → G → E → D。手型不变、位置在走——这是把五张形状图真正连起来的那条线。",
            Goals =
            [
                "按 C → A → G → E → D 的顺序认出五种形状",
                "在 0–13 品之间完成五次换把，不中断节拍",
                "记住每个形状的根音位置，换型先找根音",
            ],
            Tips =
            [
                "换型时先找下一型的根音，再摆其他手指",
                "每种形状弹两小节：前一小节找位置，后一小节稳住音色",
                "眼睛可以看指板，但先在心里想下一个根音在哪",
            ],
            Steps =
            [
                "先只弹每个形状的根音，把五个位置串起来",
                "两小节一组，60 BPM 慢速",
                "68 BPM 完整跟弹两遍",
            ],
            Notes = notes,
            Chords = Enumerable.Range(0, 10).Select(bar => Chord(bar * 4, "C", 0, ChordQuality.Major)).ToList(),
        };
    }
}
