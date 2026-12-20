using Fretloom.Core;

namespace Fretloom.Core.Tests;

public class MusicTheoryTests
{
    [Fact]
    public void All_scales_have_valid_degree_tables_and_unique_intervals()
    {
        Assert.Equal(11, MusicTheory.Scales.Length);
        foreach (var scale in MusicTheory.Scales)
        {
            Assert.Equal(scale.Intervals.Length, scale.Degrees.Length);
            Assert.Equal(scale.Intervals.Length, scale.Intervals.Distinct().Count());
            Assert.All(scale.Intervals, interval => Assert.InRange(interval, 0, 11));
            Assert.Equal(0, scale.Intervals[0]);
            Assert.Equal(scale.Id, MusicTheory.ScaleById[scale.Id].Id);
        }
    }

    [Fact]
    public void C_major_scale_pcs_and_degrees()
    {
        Assert.Equal([0, 2, 4, 5, 7, 9, 11], MusicTheory.GetScalePcs(0, ScaleId.Major));
        Assert.True(MusicTheory.IsInScale(4, 0, ScaleId.Major));
        Assert.False(MusicTheory.IsInScale(6, 0, ScaleId.Major));
        Assert.Equal("1", MusicTheory.GetScaleDegreeLabel(0, 0, ScaleId.Major));
        Assert.Equal("5", MusicTheory.GetScaleDegreeLabel(7, 0, ScaleId.Major));
        Assert.Equal("♭3", MusicTheory.GetScaleDegreeLabel(3, 0, ScaleId.Minor));
        Assert.Null(MusicTheory.GetScaleDegreeLabel(6, 0, ScaleId.Major));
    }

    [Fact]
    public void Scale_pcs_wrap_around_the_octave()
    {
        // A major: A B C# D E F# G#
        Assert.Equal([9, 11, 1, 2, 4, 6, 8], MusicTheory.GetScalePcs(9, ScaleId.Major));
        // A minor pentatonic: A C D E G
        Assert.Equal([9, 0, 2, 4, 7], MusicTheory.GetScalePcs(9, ScaleId.MinorPentatonic));
        // Chromatic has all 12 pitch classes.
        Assert.Equal(12, MusicTheory.GetScalePcs(0, ScaleId.Chromatic).Distinct().Count());
    }

    [Fact]
    public void Standard_tuning_open_strings_are_correct()
    {
        Assert.Equal(64, MusicTheory.FretMidi(1, 0));
        Assert.Equal(59, MusicTheory.FretMidi(2, 0));
        Assert.Equal(55, MusicTheory.FretMidi(3, 0));
        Assert.Equal(50, MusicTheory.FretMidi(4, 0));
        Assert.Equal(45, MusicTheory.FretMidi(5, 0));
        Assert.Equal(40, MusicTheory.FretMidi(6, 0));
        Assert.Equal(["E", "B", "G", "D", "A", "E"], MusicTheory.TuningNotesHighToLow(TuningId.Standard));
        Assert.Equal(["E", "A", "D", "G", "B", "E"], MusicTheory.TuningNotesLowToHigh(TuningId.Standard));
    }

    [Fact]
    public void Fret_offsets_are_semitones_and_alternate_tunings_apply()
    {
        Assert.Equal(65, MusicTheory.FretMidi(1, 1));
        Assert.Equal(76, MusicTheory.FretMidi(1, 12));
        Assert.Equal(0, MusicTheory.PcAt(1, 8));
        Assert.Equal(2, MusicTheory.PcAt(6, 0, TuningId.DropD));
        Assert.Equal(62, MusicTheory.FretMidi(1, 0, TuningId.Dadgad));
        Assert.Equal(38, MusicTheory.FretMidi(6, 0, TuningId.Dadgad));
        Assert.Equal(62, MusicTheory.FretMidi(1, 0, TuningId.OpenG));
        Assert.Equal(38, MusicTheory.FretMidi(6, 0, TuningId.OpenG));
        Assert.Equal(["D", "A", "G", "D", "A", "D"], MusicTheory.TuningNotesHighToLow(TuningId.Dadgad));
        Assert.Equal(["D", "A", "D", "G", "A", "D"], MusicTheory.TuningNotesLowToHigh(TuningId.Dadgad));
    }

    [Fact]
    public void Invalid_string_or_fret_is_rejected()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => MusicTheory.FretMidi(0, 0));
        Assert.Throws<ArgumentOutOfRangeException>(() => MusicTheory.FretMidi(7, 0));
        Assert.Throws<ArgumentOutOfRangeException>(() => MusicTheory.FretMidi(1, -1));
    }

    [Fact]
    public void FindFretPositions_lists_every_C_on_a_standard_fretboard()
    {
        var positions = MusicTheory.FindFretPositions(0);
        Assert.Equal(6, positions.Count);
        Assert.All(positions, position => Assert.Equal(0, MusicTheory.PcAt(position.String, position.Fret)));
        Assert.Contains((1, 8), positions);
        Assert.Contains((2, 1), positions);
        Assert.Contains((3, 5), positions);
        Assert.Contains((4, 10), positions);
        Assert.Contains((5, 3), positions);
        Assert.Contains((6, 8), positions);
        // Every string has exactly one C between frets 0 and 12.
        Assert.Equal(6, positions.Select(position => position.String).Distinct().Count());
    }

    [Fact]
    public void FindFretPositions_respects_max_fret_and_tuning()
    {
        Assert.All(MusicTheory.FindFretPositions(0, maxFret: 4), position => Assert.InRange(position.Fret, 0, 4));
        Assert.Empty(MusicTheory.FindFretPositions(0, maxFret: 0));
        Assert.Contains((6, 0), MusicTheory.FindFretPositions(2, TuningId.DropD));
    }

    [Fact]
    public void NoteAt_returns_name_octave_and_midi()
    {
        var note = MusicTheory.NoteAt(1, 0);
        Assert.Equal(1, note.String);
        Assert.Equal(0, note.Fret);
        Assert.Equal(64, note.Midi);
        Assert.Equal(4, note.Pc);
        Assert.Equal(4, note.Octave);
        Assert.Equal("E", note.Name);
        Assert.Equal("E4", note.Label);

        var c4 = MusicTheory.NoteAt(2, 1);
        Assert.Equal(60, c4.Midi);
        Assert.Equal("C4", c4.Label);
    }

    [Fact]
    public void Pitch_spelling_prefers_flats_for_flat_keys()
    {
        Assert.True(MusicTheory.KeyUsesFlats(5));          // F major
        Assert.True(MusicTheory.KeyUsesFlats(10));         // Bb
        Assert.False(MusicTheory.KeyUsesFlats(0));         // C
        Assert.False(MusicTheory.KeyUsesFlats(7));         // G
        Assert.True(MusicTheory.KeyUsesFlats(2, ScaleId.Minor)); // D minor
        Assert.Equal("B♭", MusicTheory.DisplayPitchClass(10, 5));
        Assert.Equal("A♯", MusicTheory.DisplayPitchClass(10, 9));
        Assert.Equal("D♭", MusicTheory.RootName(1));
        Assert.Equal("C", MusicTheory.RootName(12));
    }

    [Fact]
    public void Frequency_and_octave_math_match_equal_temperament()
    {
        Assert.Equal(440, MusicTheory.MidiToFreq(69), 6);
        Assert.Equal(220, MusicTheory.MidiToFreq(57), 6);
        Assert.Equal(880, MusicTheory.MidiToFreq(81), 6);
        Assert.Equal(4, MusicTheory.MidiToOctave(60));
        Assert.Equal(3, MusicTheory.MidiToOctave(59));
        Assert.Equal(-1, MusicTheory.MidiToOctave(0));
    }

    [Fact]
    public void BeatToBarBeat_is_one_based_and_handles_partial_beats()
    {
        Assert.Equal((1, 0.0), MusicTheory.BeatToBarBeat(0, 4));
        Assert.Equal((1, 3.5), MusicTheory.BeatToBarBeat(3.5, 4));
        Assert.Equal((2, 0.0), MusicTheory.BeatToBarBeat(4, 4));
        Assert.Equal((3, 2.25), MusicTheory.BeatToBarBeat(10.25, 4));
        Assert.Equal((1, 0.0), MusicTheory.BeatToBarBeat(-5, 4));
        Assert.Equal((3, 0.0), MusicTheory.BeatToBarBeat(12, 6));
    }

    [Fact]
    public void Time_and_minute_formatting_is_stable()
    {
        Assert.Equal("0:00", MusicTheory.FormatTime(0));
        Assert.Equal("0:59", MusicTheory.FormatTime(59.9));
        Assert.Equal("1:00", MusicTheory.FormatTime(60));
        Assert.Equal("61:01", MusicTheory.FormatTime(3661));
        Assert.Equal("0:00", MusicTheory.FormatTime(-10));
        Assert.Equal("0", MusicTheory.SecondsToMinutesLabel(0));
        Assert.Equal("<1", MusicTheory.SecondsToMinutesLabel(30));
        Assert.Equal("<1", MusicTheory.SecondsToMinutesLabel(59));
        Assert.Equal("1", MusicTheory.SecondsToMinutesLabel(60));
        Assert.Equal("10", MusicTheory.SecondsToMinutesLabel(600));
    }

    [Fact]
    public void Ear_interval_pool_matches_interval_names()
    {
        Assert.Equal(11, MusicTheory.EarIntervalPool.Length);
        Assert.All(MusicTheory.EarIntervalPool, semitones => Assert.True(MusicTheory.IntervalNames.ContainsKey(semitones)));
        Assert.Equal("纯五度", MusicTheory.IntervalNames[7].Cn);
        Assert.Equal("P5", MusicTheory.IntervalNames[7].Abbr);
        Assert.Equal("♭3", MusicTheory.IntervalNames[3].Short);
        Assert.Equal(13, MusicTheory.IntervalNames.Count);
    }

    [Fact]
    public void Every_scale_has_a_non_empty_description_and_label()
    {
        foreach (var scale in MusicTheory.Scales)
        {
            Assert.False(string.IsNullOrWhiteSpace(scale.Name));
            Assert.False(string.IsNullOrWhiteSpace(scale.English));
            Assert.False(string.IsNullOrWhiteSpace(scale.Description));
            Assert.False(string.IsNullOrWhiteSpace(scale.Mood));
            Assert.False(string.IsNullOrWhiteSpace(MusicTheory.ScaleLabel(0, scale.Id)));
        }
    }
}
