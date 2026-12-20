namespace Fretloom.Core;

public enum ScaleId
{
    Major,
    Minor,
    MajorPentatonic,
    MinorPentatonic,
    Blues,
    Dorian,
    Mixolydian,
    HarmonicMinor,
    Lydian,
    Phrygian,
    Chromatic,
}

public enum TuningId
{
    Standard,
    DropD,
    Dadgad,
    OpenG,
}

public enum Technique
{
    Normal,
    Hammer,
    Pull,
    Slide,
    Harmonic,
}

public enum RightHand
{
    P,
    I,
    M,
    A,
}

public sealed record ScaleDef(
    ScaleId Id,
    string Name,
    string English,
    int[] Intervals,
    string[] Degrees,
    string Mood,
    string Description);

public sealed record RootDef(int Pc, string Name, bool Flat);

public sealed record TuningDef(
    TuningId Id,
    string Name,
    string English,
    int[] OpenMidi,
    string Description);

public sealed record FretNote(
    int String,
    int Fret,
    int Midi,
    int Pc,
    int Octave,
    string Name,
    string Label);

public sealed record IntervalDef(int Semitones, string Cn, string Abbr, string Short);

public enum ExerciseCategory
{
    Scale,
    Fretboard,
    Fingerstyle,
    Technique,
}

public enum ExerciseTone
{
    Amber,
    Sage,
    Clay,
    Ink,
    Forest,
    Gold,
}

public enum ChordQuality
{
    Major,
    Minor,
    Dominant7,
    Major7,
    Minor7,
    Sus4,
    Sus2,
    Power5,
}

public sealed class ExerciseNote
{
    /// <summary>String 1 = high E ... string 6 = low E.</summary>
    public int String { get; set; }

    public int Fret { get; set; }

    /// <summary>Absolute start position in quarter-note beats.</summary>
    public double Beat { get; set; }

    /// <summary>Length in quarter-note beats.</summary>
    public double Duration { get; set; } = 1;

    /// <summary>Left-hand finger 1..4; null for open or unspecified.</summary>
    public int? Finger { get; set; }

    public RightHand? Right { get; set; }

    public Technique Technique { get; set; } = Technique.Normal;
}

public sealed class BackingChord
{
    public double Beat { get; set; }

    public string Name { get; set; } = string.Empty;

    public int RootPc { get; set; }

    public ChordQuality Quality { get; set; } = ChordQuality.Major;
}

public sealed class Exercise
{
    public string Id { get; set; } = string.Empty;

    public string Title { get; set; } = string.Empty;

    public string Subtitle { get; set; } = string.Empty;

    /// <summary>Style label for phrase-library licks (Blues, Rock, Country, Jazz, Folk, Funk).</summary>
    public string? Style { get; set; }

    public ExerciseCategory Category { get; set; }

    /// <summary>1 = 入门, 2 = 进阶, 3 = 挑战.</summary>
    public int Level { get; set; } = 1;

    public int RootPc { get; set; }

    public ScaleId ScaleId { get; set; }

    public TuningId Tuning { get; set; } = TuningId.Standard;

    public int Bpm { get; set; } = 72;

    public int BeatsPerBar { get; set; } = 4;

    public int Bars { get; set; } = 4;

    public int DurationMin { get; set; } = 4;

    public ExerciseTone Tone { get; set; } = ExerciseTone.Amber;

    public string[] Tags { get; set; } = [];

    public string Focus { get; set; } = string.Empty;

    public string Description { get; set; } = string.Empty;

    public string[] Goals { get; set; } = [];

    public string[] Tips { get; set; } = [];

    public string[] Steps { get; set; } = [];

    public List<ExerciseNote> Notes { get; set; } = [];

    public List<BackingChord>? Chords { get; set; }

    public bool Featured { get; set; }
}

public enum ChordCategory
{
    Open,
    Barre,
    Seventh,
    Color,
}

public sealed record ChordBarre(int Fret, int From, int To);

public sealed class ChordDef
{
    public string Id { get; set; } = string.Empty;

    public string Name { get; set; } = string.Empty;

    public string FullName { get; set; } = string.Empty;

    public int RootPc { get; set; }

    /// <summary>Low E -> high e. -1 = muted, 0 = open.</summary>
    public int[] Frets { get; set; } = [];

    public int[] Fingers { get; set; } = [];

    public ChordBarre? Barre { get; set; }

    public ChordCategory Category { get; set; }

    public int Level { get; set; } = 1;

    public string Description { get; set; } = string.Empty;

    public string Tip { get; set; } = string.Empty;

    public string[] Tags { get; set; } = [];
}

public sealed record CagedShape(
    string Id,
    string Shape,
    string Position,
    int[] Frets,
    int[] Fingers,
    ChordBarre? Barre);

public enum PlanItemKind
{
    Explore,
    Quiz,
    Exercise,
    Ear,
    Practice,
}

public sealed record PlanItem(
    string Id,
    string Title,
    string Description,
    string Meta,
    string Route,
    PlanItemKind Kind,
    string? Milestone = null);

public sealed record PlanStage(
    string Id,
    string Index,
    string Title,
    string Subtitle,
    string Description,
    string Tone,
    IReadOnlyList<PlanItem> Items);
