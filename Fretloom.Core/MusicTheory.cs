using System.Globalization;

namespace Fretloom.Core;

/// <summary>
/// Shared music theory primitives. String 1 is the thinnest (high E) string,
/// fret 0 is open, and beats are quarter-note beats.
/// </summary>
public static class MusicTheory
{
    public static readonly ScaleDef[] Scales =
    [
        new(ScaleId.Major, "大调音阶", "Major / Ionian", [0, 2, 4, 5, 7, 9, 11],
            ["1", "2", "3", "4", "5", "6", "7"], "明亮 · 稳定",
            "最基础的七声音阶。先听见 1–3–5 的骨架，再把 2、4、6、7 当作连接它们的路。"),
        new(ScaleId.Minor, "自然小调", "Natural Minor / Aeolian", [0, 2, 3, 5, 7, 8, 10],
            ["1", "2", "♭3", "4", "5", "♭6", "♭7"], "内省 · 沉静",
            "大调的第三、六、七级降低半音。指板上每个把位都能找到它的“家”。"),
        new(ScaleId.MajorPentatonic, "大调五声音阶", "Major Pentatonic", [0, 2, 4, 7, 9],
            ["1", "2", "3", "5", "6"], "开阔 · 透亮",
            "去掉 4 级与 7 级，几乎没有冲突音；适合在开放把位先建立旋律感。"),
        new(ScaleId.MinorPentatonic, "小调五声音阶", "Minor Pentatonic", [0, 3, 5, 7, 10],
            ["1", "♭3", "4", "5", "♭7"], "松弛 · 直接",
            "指弹、布鲁斯与摇滚即兴的通用语言。先记住根音与 ♭3 的位置。"),
        new(ScaleId.Blues, "布鲁斯音阶", "Blues", [0, 3, 5, 6, 7, 10],
            ["1", "♭3", "4", "♭5", "5", "♭7"], "粗粝 · 有态度",
            "在小调五声里加入 ♭5 经过音。让 ♭5 滑进 5 级，布鲁斯的味道就出来了。"),
        new(ScaleId.Dorian, "多利亚调式", "Dorian", [0, 2, 3, 5, 7, 9, 10],
            ["1", "2", "♭3", "4", "5", "6", "♭7"], "清冷 · 流动",
            "小调里带一个明亮的大 6 级，是民谣与指弹里很高级的色彩。"),
        new(ScaleId.Mixolydian, "混合利底亚", "Mixolydian", [0, 2, 4, 5, 7, 9, 10],
            ["1", "2", "3", "4", "5", "6", "♭7"], "温暖 · 公路感",
            "大调降低 7 级，是属七和弦的天然搭档，也是民谣吉他最松弛的表情之一。"),
        new(ScaleId.HarmonicMinor, "和声小调", "Harmonic Minor", [0, 2, 3, 5, 7, 8, 11],
            ["1", "2", "♭3", "4", "5", "♭6", "7"], "异域 · 紧张",
            "♭6 到 7 的增二度带来强烈戏剧感，也是新古典速弹常用的声音。"),
        new(ScaleId.Lydian, "利底亚调式", "Lydian", [0, 2, 4, 6, 7, 9, 11],
            ["1", "2", "3", "♯4", "5", "6", "7"], "梦幻 · 悬浮",
            "大调升高 4 级，像悬在半空的晨雾；在指板上留意根音上方三全音的位置。"),
        new(ScaleId.Phrygian, "弗里几亚", "Phrygian", [0, 1, 3, 5, 7, 8, 10],
            ["1", "♭2", "♭3", "4", "5", "♭6", "♭7"], "深邃 · 异域",
            "♭2 紧贴根音，带来西班牙与中东色彩。注意半音邻居带来的张力。"),
        new(ScaleId.Chromatic, "半音阶", "Chromatic", [0, 1, 2, 3, 4, 5, 6, 7, 8, 9, 10, 11],
            ["1", "♭2", "2", "♭3", "3", "4", "♭5", "5", "♭6", "6", "♭7", "7"], "完整 · 导航",
            "十二个半音全在这里。它不负责“好听”，而负责帮你看清指板上的每一个坐标。"),
    ];

    public static readonly IReadOnlyDictionary<ScaleId, ScaleDef> ScaleById =
        Scales.ToDictionary(scale => scale.Id);

    public static readonly RootDef[] Roots =
    [
        new(0, "C", false), new(1, "D♭", true), new(2, "D", false), new(3, "E♭", true),
        new(4, "E", false), new(5, "F", false), new(6, "F♯", false), new(7, "G", false),
        new(8, "A♭", true), new(9, "A", false), new(10, "B♭", true), new(11, "B", false),
    ];

    public static readonly string[] PitchNamesSharp = ["C", "C♯", "D", "D♯", "E", "F", "F♯", "G", "G♯", "A", "A♯", "B"];
    public static readonly string[] PitchNamesFlat = ["C", "D♭", "D", "E♭", "E", "F", "G♭", "G", "A♭", "A", "B♭", "B"];

    private static readonly HashSet<int> FlatRootPcs = [1, 3, 5, 8, 10];

    private static readonly HashSet<ScaleId> FlatSideMinorScales =
    [
        ScaleId.Minor, ScaleId.Dorian, ScaleId.Phrygian, ScaleId.HarmonicMinor,
        ScaleId.MinorPentatonic, ScaleId.Blues,
    ];

    public static readonly IReadOnlyDictionary<int, IntervalDef> IntervalNames =
        new Dictionary<int, IntervalDef>
        {
            [0] = new(0, "纯一度", "P1", "R"),
            [1] = new(1, "小二度", "m2", "♭2"),
            [2] = new(2, "大二度", "M2", "2"),
            [3] = new(3, "小三度", "m3", "♭3"),
            [4] = new(4, "大三度", "M3", "3"),
            [5] = new(5, "纯四度", "P4", "4"),
            [6] = new(6, "三全音", "TT", "♭5"),
            [7] = new(7, "纯五度", "P5", "5"),
            [8] = new(8, "小六度", "m6", "♭6"),
            [9] = new(9, "大六度", "M6", "6"),
            [10] = new(10, "小七度", "m7", "♭7"),
            [11] = new(11, "大七度", "M7", "7"),
            [12] = new(12, "纯八度", "P8", "8"),
        };

    /// <summary>Intervals used in the ear lab round.</summary>
    public static readonly int[] EarIntervalPool = [1, 2, 3, 4, 5, 6, 7, 8, 9, 10, 12];

    public static readonly IReadOnlyDictionary<TuningId, TuningDef> Tunings =
        new Dictionary<TuningId, TuningDef>
        {
            [TuningId.Standard] = new(TuningId.Standard, "标准调弦", "E A D G B E",
                [64, 59, 55, 50, 45, 40], "从 6 弦到 1 弦：E A D G B E。所有内置练习默认使用标准调弦。"),
            [TuningId.DropD] = new(TuningId.DropD, "Drop D", "D A D G B E",
                [64, 59, 55, 50, 45, 38], "只把 6 弦降到 D，低音更厚，适合摇滚与指弹低音线。"),
            [TuningId.Dadgad] = new(TuningId.Dadgad, "DADGAD", "D A D G A D",
                [62, 57, 55, 50, 45, 38], "从 6 弦到 1 弦：D A D G A D。空弦就是一个 Dsus4 的声音，泛音尤其漂亮。"),
            [TuningId.OpenG] = new(TuningId.OpenG, "Open G", "D G D G B D",
                [62, 59, 55, 50, 43, 38], "从 6 弦到 1 弦：D G D G B D。空弦即 G 和弦，适合滑棒与布鲁斯。"),
        };

    public static readonly TuningDef[] TuningList = Tunings.Values.ToArray();

    public static int NormalizePc(int pc) => ((pc % 12) + 12) % 12;

    public static bool KeyUsesFlats(int rootPc, ScaleId? scaleId = null)
    {
        var pc = NormalizePc(rootPc);
        if (FlatRootPcs.Contains(pc)) return true;
        if (scaleId is { } scale && FlatSideMinorScales.Contains(scale) && pc is 0 or 2 or 7) return true;
        if (scaleId == ScaleId.Mixolydian && pc == 0) return true;
        return false;
    }

    public static string PitchClassName(int pc, bool preferFlats = false)
    {
        var p = NormalizePc(pc);
        return preferFlats ? PitchNamesFlat[p] : PitchNamesSharp[p];
    }

    public static string DisplayPitchClass(int pc, int rootPc, ScaleId? scaleId = null) =>
        PitchClassName(pc, KeyUsesFlats(rootPc, scaleId));

    public static string RootName(int rootPc) => Roots[NormalizePc(rootPc)].Name;

    public static string ScaleName(ScaleId scaleId) =>
        ScaleById.TryGetValue(scaleId, out var scale) ? scale.Name : scaleId.ToString();

    public static string ScaleLabel(int rootPc, ScaleId scaleId) =>
        $"{RootName(rootPc)} {ScaleName(scaleId)}";

    public static int[] GetScalePcs(int rootPc, ScaleId scaleId)
    {
        if (!ScaleById.TryGetValue(scaleId, out var scale)) return [];
        return scale.Intervals.Select(interval => NormalizePc(rootPc + interval)).ToArray();
    }

    public static bool IsInScale(int pc, int rootPc, ScaleId scaleId) =>
        GetScalePcs(rootPc, scaleId).Contains(NormalizePc(pc));

    public static string? GetScaleDegreeLabel(int pc, int rootPc, ScaleId scaleId)
    {
        if (!ScaleById.TryGetValue(scaleId, out var scale)) return null;
        var normalized = NormalizePc(pc);
        for (var index = 0; index < scale.Intervals.Length; index += 1)
        {
            if (NormalizePc(rootPc + scale.Intervals[index]) == normalized) return scale.Degrees[index];
        }
        return null;
    }

    public static string[] TuningNotesHighToLow(TuningId tuningId, bool preferFlats = false)
    {
        return Tunings[tuningId].OpenMidi
            .Select(midi => PitchClassName(midi % 12, preferFlats))
            .ToArray();
    }

    public static string[] TuningNotesLowToHigh(TuningId tuningId, bool preferFlats = false) =>
        TuningNotesHighToLow(tuningId, preferFlats).Reverse().ToArray();

    public static double MidiToFreq(int midi) => 440 * Math.Pow(2, (midi - 69) / 12.0);

    public static int MidiToOctave(int midi) => (int)Math.Floor(midi / 12.0) - 1;

    public static int FretMidi(int stringNumber, int fret, TuningId tuning = TuningId.Standard)
    {
        if (stringNumber < 1 || stringNumber > 6)
            throw new ArgumentOutOfRangeException(nameof(stringNumber), $"Invalid string {stringNumber}");
        if (fret < 0)
            throw new ArgumentOutOfRangeException(nameof(fret), $"Invalid fret {fret}");
        return Tunings[tuning].OpenMidi[stringNumber - 1] + fret;
    }

    public static FretNote NoteAt(
        int stringNumber,
        int fret,
        TuningId tuning = TuningId.Standard,
        int? spellingRootPc = null,
        ScaleId? spellingScaleId = null)
    {
        var midi = FretMidi(stringNumber, fret, tuning);
        var pc = NormalizePc(midi);
        var octave = MidiToOctave(midi);
        var name = spellingRootPc is { } root
            ? DisplayPitchClass(pc, root, spellingScaleId)
            : PitchClassName(pc);
        return new FretNote(stringNumber, fret, midi, pc, octave, name, $"{name}{octave}");
    }

    public static int PcAt(int stringNumber, int fret, TuningId tuning = TuningId.Standard) =>
        NormalizePc(FretMidi(stringNumber, fret, tuning));

    public static List<(int String, int Fret)> FindFretPositions(
        int pc,
        TuningId tuning = TuningId.Standard,
        int maxFret = 12)
    {
        var positions = new List<(int String, int Fret)>();
        for (var stringNumber = 1; stringNumber <= 6; stringNumber += 1)
        {
            for (var fret = 0; fret <= maxFret; fret += 1)
            {
                if (PcAt(stringNumber, fret, tuning) == NormalizePc(pc))
                    positions.Add((stringNumber, fret));
            }
        }
        return positions;
    }

    public static (int Bar, double BeatInBar) BeatToBarBeat(double beat, int beatsPerBar)
    {
        var safeBeat = Math.Max(0, beat);
        var bar = (int)Math.Floor(safeBeat / beatsPerBar) + 1;
        return (bar, safeBeat - (bar - 1) * beatsPerBar);
    }

    public static string FormatTime(double seconds)
    {
        var safe = Math.Max(0, (int)Math.Floor(seconds));
        return $"{safe / 60}:{safe % 60:00}";
    }

    public static double Clamp(double value, double min, double max) => Math.Min(max, Math.Max(min, value));

    public static string SecondsToMinutesLabel(double seconds)
    {
        var mins = seconds / 60;
        if (mins > 0 && mins < 1) return "<1";
        return Math.Round(mins).ToString(CultureInfo.InvariantCulture);
    }
}
