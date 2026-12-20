using System.Globalization;
using Fretloom.Core;
using Fretloom.Core.Data;

namespace Fretloom.Core.Tests;

public class LickLibraryTests
{
    private static Exercise Lick(string id) => LickLibrary.ById[id];

    [Fact]
    public void Ships_twelve_licks_in_six_styles()
    {
        var all = LickLibrary.All;
        Assert.Equal(12, all.Count);
        Assert.Equal(all.Count, all.Select(lick => lick.Id).Distinct(StringComparer.Ordinal).Count());
        Assert.Equal(6, LickLibrary.Styles.Length);
        Assert.Equal(["布鲁斯", "摇滚", "乡村", "爵士", "民谣指弹", "放克"], LickLibrary.Styles);
        foreach (var style in LickLibrary.Styles)
        {
            Assert.Equal(2, all.Count(lick => lick.Style == style));
        }
        Assert.All(all, lick => Assert.Contains(lick.Style, LickLibrary.Styles));
        Assert.Equal(all.Count, LickLibrary.ById.Count);
        Assert.Null(LickLibrary.Get(null));
        Assert.Null(LickLibrary.Get("no-such-lick"));
        Assert.Same(Lick("lick-blues-box-run"), LickLibrary.Get("lick-blues-box-run"));
    }

    [Fact]
    public void Licks_are_discoverable_through_the_exercise_lookup_and_practice_pool()
    {
        foreach (var lick in LickLibrary.All)
        {
            Assert.Same(lick, ExerciseLibrary.Get(lick.Id));
            Assert.Contains(lick, ExerciseLibrary.PracticePool);
        }
        // Core library stays at 18 and does not absorb the phrase workshop.
        Assert.Equal(18, ExerciseLibrary.All.Count);
        Assert.Equal(30, ExerciseLibrary.PracticePool.Count);
        Assert.DoesNotContain(LickLibrary.All, lick => ExerciseLibrary.All.Contains(lick));
    }

    [Fact]
    public void Every_lick_has_complete_playable_metadata()
    {
        foreach (var lick in LickLibrary.All)
        {
            Assert.False(string.IsNullOrWhiteSpace(lick.Title), $"{lick.Id} title");
            Assert.False(string.IsNullOrWhiteSpace(lick.Subtitle), $"{lick.Id} subtitle");
            Assert.False(string.IsNullOrWhiteSpace(lick.Style), $"{lick.Id} style");
            Assert.False(string.IsNullOrWhiteSpace(lick.Focus), $"{lick.Id} focus");
            Assert.True(lick.Description.Length > 20, $"{lick.Id} description");
            Assert.True(lick.Goals.Length >= 2, $"{lick.Id} goals");
            Assert.True(lick.Tips.Length >= 2, $"{lick.Id} tips");
            Assert.True(lick.Steps.Length >= 2, $"{lick.Id} steps");
            Assert.True(lick.Tags.Length >= 2, $"{lick.Id} tags");
            Assert.Contains(lick.Style!, lick.Tags);
            Assert.InRange(lick.Bpm, 60, 140);
            Assert.Equal(4, lick.Bars);
            Assert.Equal(4, lick.BeatsPerBar);
            Assert.True(lick.Notes.Count >= 12, $"{lick.Id} notes");
            Assert.True(lick.DurationMin >= 3, $"{lick.Id} duration");
            Assert.InRange(lick.Level, 1, 3);
            Assert.InRange(lick.RootPc, 0, 11);
            Assert.NotNull(lick.Chords);
            Assert.Equal(4, lick.Chords!.Count);
            Assert.False(lick.Featured);
        }
    }

    [Fact]
    public void Every_lick_stays_inside_its_scale_and_fills_all_four_bars()
    {
        foreach (var lick in LickLibrary.All)
        {
            var totalBeats = lick.Bars * lick.BeatsPerBar;
            var notesByBar = new Dictionary<int, int>();
            var seen = new HashSet<string>(StringComparer.Ordinal);
            foreach (var note in lick.Notes)
            {
                Assert.InRange(note.String, 1, 6);
                Assert.InRange(note.Fret, 0, 15);
                Assert.True(note.Duration > 0, $"{lick.Id} duration");
                Assert.True(note.Beat >= 0, $"{lick.Id} beat");
                Assert.True(note.Beat + note.Duration <= totalBeats + 1e-6, $"{lick.Id} overrun at {note.Beat}");
                var pitch = MusicTheory.NoteAt(note.String, note.Fret, lick.Tuning);
                Assert.True(
                    MusicTheory.IsInScale(pitch.Pc, lick.RootPc, lick.ScaleId),
                    $"{lick.Id}: {note.String}/{note.Fret} = {pitch.Label} is outside {lick.ScaleId}");
                var key = $"{note.Beat.ToString("F3", CultureInfo.InvariantCulture)}:{note.String}";
                Assert.True(seen.Add(key), $"{lick.Id} duplicate {key}");
                var bar = (int)Math.Floor(note.Beat / lick.BeatsPerBar);
                notesByBar[bar] = notesByBar.GetValueOrDefault(bar) + 1;
            }
            for (var bar = 0; bar < lick.Bars; bar += 1)
            {
                Assert.True(notesByBar.GetValueOrDefault(bar) > 0, $"{lick.Id} bar {bar + 1} is empty");
            }
            Assert.Equal(lick.Bars, notesByBar.Count);
            for (var index = 0; index < lick.Chords!.Count; index += 1)
            {
                Assert.Equal(index * lick.BeatsPerBar, lick.Chords[index].Beat, 6);
                Assert.False(string.IsNullOrWhiteSpace(lick.Chords[index].Name));
            }
            for (var index = 1; index < lick.Notes.Count; index += 1)
            {
                Assert.True(lick.Notes[index].Beat >= lick.Notes[index - 1].Beat, $"{lick.Id} note order");
            }
        }
    }

    [Fact]
    public void Styles_use_the_expected_scales_and_techniques()
    {
        Assert.Equal(ScaleId.Blues, Lick("lick-blues-box-run").ScaleId);
        Assert.Equal(ScaleId.Blues, Lick("lick-blues-turnaround").ScaleId);
        Assert.Equal(ScaleId.MinorPentatonic, Lick("lick-rock-pentatonic-race").ScaleId);
        Assert.Equal(ScaleId.MinorPentatonic, Lick("lick-rock-double-stops").ScaleId);
        Assert.Equal(ScaleId.Major, Lick("lick-country-g-run").ScaleId);
        Assert.Equal(ScaleId.Major, Lick("lick-country-banjo-roll").ScaleId);
        Assert.Equal(ScaleId.Major, Lick("lick-jazz-ii-v").ScaleId);
        Assert.Equal(ScaleId.Major, Lick("lick-jazz-arpeggio").ScaleId);
        Assert.Equal(TuningId.Dadgad, Lick("lick-folk-dadgad").Tuning);
        Assert.Equal(ScaleId.Mixolydian, Lick("lick-funk-e9").ScaleId);
        Assert.Equal(ScaleId.Dorian, Lick("lick-funk-dorian").ScaleId);

        Assert.Contains(Lick("lick-country-g-run").Notes, note => note.Technique == Technique.Hammer);
        Assert.Contains(Lick("lick-country-g-run").Notes, note => note.Technique == Technique.Pull);
        Assert.Contains(Lick("lick-folk-dadgad").Notes, note => note.Technique == Technique.Harmonic);
        Assert.Equal(8, Lick("lick-folk-dadgad").Notes.Count(note => note.Technique == Technique.Harmonic));
        Assert.Contains(Lick("lick-rock-double-stops").Notes, note => note.Beat == 0 && note.String == 3);
        Assert.Contains(Lick("lick-rock-double-stops").Notes, note => note.Beat == 0 && note.String == 2);
    }

    [Fact]
    public void Licks_cover_both_low_and_high_positions()
    {
        var ranges = LickLibrary.All.ToDictionary(lick => lick.Id, lick => (Min: lick.Notes.Min(n => n.Fret), Max: lick.Notes.Max(n => n.Fret)));
        // Whole-neck phrases: open position all the way to the 12th fret.
        Assert.Equal((0, 12), ranges["lick-rock-pentatonic-race"]);
        Assert.Equal((0, 12), ranges["lick-funk-e9"]);
        Assert.Equal((3, 12), ranges["lick-country-banjo-roll"]);
        Assert.Equal((0, 12), ranges["lick-folk-dadgad"]);
        // Higher-position phrases.
        Assert.Equal((5, 10), ranges["lick-funk-dorian"]);
        Assert.Equal((3, 10), ranges["lick-jazz-ii-v"]);
        Assert.Equal((4, 10), ranges["lick-jazz-arpeggio"]);
        // At least four styles have a phrase that travels across eight or more frets.
        Assert.True(ranges.Count(pair => pair.Value.Max - pair.Value.Min >= 8) >= 4);
    }

    [Fact]
    public void Funk_and_rock_licks_use_syncopated_rhythms()
    {
        var funk = Lick("lick-funk-e9");
        Assert.Contains(funk.Notes, note => Math.Abs(note.Beat * 4 - Math.Round(note.Beat * 4)) < 1e-6 && Math.Abs(note.Beat - Math.Round(note.Beat)) > 1e-6);
        Assert.Contains(funk.Notes, note => note.Duration <= 0.25);
        var race = Lick("lick-rock-pentatonic-race");
        Assert.Contains(race.Notes, note => note.String == 1 && note.Fret == 12);
        Assert.Contains(race.Notes, note => note.String == 6 && note.Fret == 0);
    }
}
