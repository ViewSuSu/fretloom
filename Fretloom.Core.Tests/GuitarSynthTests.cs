using Fretloom.Core;
using Fretloom.Core.Audio;
using Fretloom.Core.Data;

namespace Fretloom.Core.Tests;

public class GuitarSynthTests
{
    private readonly GuitarSynth _synth = new();

    private static void AssertValidWav(AudioClip clip)
    {
        Assert.NotNull(clip);
        Assert.NotNull(clip.Wav);
        Assert.True(clip.Samples.Length > 0, "clip should contain samples");
        Assert.Equal(44 + clip.Samples.Length * 2, clip.Wav.Length);
        Assert.Equal("RIFF"u8.ToArray(), clip.Wav[..4]);
        Assert.Equal("WAVE"u8.ToArray(), clip.Wav[8..12]);
        Assert.Equal("data"u8.ToArray(), clip.Wav[36..40]);
        Assert.Equal(AudioClip.SampleRate, BitConverter.ToInt32(clip.Wav, 24));
        Assert.Equal(1, BitConverter.ToInt16(clip.Wav, 22));
        Assert.Equal(16, BitConverter.ToInt16(clip.Wav, 34));
        Assert.Equal(clip.Samples.Length * 2, BitConverter.ToInt32(clip.Wav, 40));
        Assert.Contains(clip.Samples, sample => Math.Abs((int)sample) > 100);
        Assert.True(clip.DurationSeconds > 0);
    }

    [Fact]
    public void Single_note_renders_a_playable_wav()
    {
        var clip = _synth.RenderSingleNote(60, durationSec: 0.8);
        AssertValidWav(clip);
        // duration + 1.2s release tail
        Assert.InRange(clip.DurationSeconds, 1.9, 2.2);
        Assert.All(clip.Samples, sample => Assert.InRange((int)sample, short.MinValue, short.MaxValue));
    }

    [Fact]
    public void Techniques_all_produce_audio()
    {
        foreach (var technique in Enum.GetValues<Technique>())
        {
            var clip = _synth.RenderSingleNote(64, technique, 0.6);
            AssertValidWav(clip);
            Assert.InRange(clip.DurationSeconds, 1.5, 2.0);
        }
    }

    [Fact]
    public void RenderSequence_spaces_notes_by_gap()
    {
        var two = _synth.RenderSequence([60, 64], gapSec: 0.5, noteDuration: 1.0);
        var four = _synth.RenderSequence([60, 64, 67, 72], gapSec: 0.5, noteDuration: 1.0);
        AssertValidWav(two);
        AssertValidWav(four);
        Assert.InRange(two.DurationSeconds, 2.0, 2.2);
        Assert.InRange(four.DurationSeconds, 3.0, 3.2);
        Assert.True(four.DurationSeconds > two.DurationSeconds);
        // The first note starts immediately, so the first 0.1s has sound.
        Assert.Contains(two.Samples.Take(AudioClip.SampleRate / 10), sample => Math.Abs((int)sample) > 100);
    }

    [Fact]
    public void Chord_strum_and_arpeggio_differ_and_are_audible()
    {
        var strum = _synth.RenderChord([48, 52, 55, 60, 64]);
        var arpeggio = _synth.RenderChord([48, 52, 55, 60, 64], arpeggio: true);
        AssertValidWav(strum);
        AssertValidWav(arpeggio);
        Assert.True(arpeggio.DurationSeconds > strum.DurationSeconds);
        Assert.False(strum.Samples.SequenceEqual(arpeggio.Samples));
    }

    [Fact]
    public void Scale_renders_ascending_and_descending_notes()
    {
        var cMajor = _synth.RenderScale([0, 2, 4, 5, 7, 9, 11], 0);
        AssertValidWav(cMajor);
        // 7 up + 6 down = 13 notes at 0.32s spacing plus tail.
        Assert.InRange(cMajor.DurationSeconds, 5.1, 5.3);
    }

    [Fact]
    public void Count_in_length_tracks_tempo_and_speed()
    {
        var slow = _synth.RenderCountIn(4, 60, 1.0);   // 4 seconds
        var fast = _synth.RenderCountIn(4, 120, 1.0);  // 2 seconds
        var doubleSpeed = _synth.RenderCountIn(4, 120, 2.0); // 1 second
        AssertValidWav(slow);
        AssertValidWav(fast);
        AssertValidWav(doubleSpeed);
        Assert.InRange(slow.DurationSeconds, 3.9, 4.2);
        Assert.InRange(fast.DurationSeconds, 1.9, 2.2);
        Assert.InRange(doubleSpeed.DurationSeconds, 0.9, 1.2);
    }

    [Fact]
    public void Metronome_bar_length_and_subdivisions()
    {
        var bar = _synth.RenderMetronomeBar(4, 2, 120, [0]);
        AssertValidWav(bar);
        Assert.InRange(bar.DurationSeconds, 1.9, 2.1);
        var sixEight = _synth.RenderMetronomeBar(6, 1, 120, [0, 3]);
        AssertValidWav(sixEight);
        Assert.InRange(sixEight.DurationSeconds, 2.9, 3.1);
        var sixteenths = _synth.RenderMetronomeBar(4, 4, 120, [0]);
        AssertValidWav(sixteenths);
        Assert.InRange(sixteenths.DurationSeconds, 1.9, 2.1);
        // A silent/no-accent click should still produce audio.
        AssertValidWav(_synth.RenderMetronomeBar(3, 1, 90, Array.Empty<int>()));
    }

    [Fact]
    public void Exercise_segment_renders_and_scales_with_tempo()
    {
        var exercise = ExerciseLibrary.Featured[0];
        Assert.NotNull(exercise);
        var start = exercise.Notes.Min(note => note.Beat);
        var end = Math.Min(ExerciseLibrary.LengthBeats(exercise), start + exercise.BeatsPerBar);
        var normal = _synth.RenderExerciseSegment(exercise, start, end, exercise.Bpm, 1.0, true, true, true);
        var slow = _synth.RenderExerciseSegment(exercise, start, end, exercise.Bpm, 0.5, true, true, true);
        AssertValidWav(normal);
        AssertValidWav(slow);
        Assert.True(slow.DurationSeconds > normal.DurationSeconds * 1.5);
        Assert.InRange(normal.DurationSeconds, 0.9, exercise.BeatsPerBar * 60.0 / exercise.Bpm + 0.5);
        // Different toggles must still yield valid audio.
        AssertValidWav(_synth.RenderExerciseSegment(exercise, start, end, exercise.Bpm, 1.0, false, true, false));
        var silent = _synth.RenderExerciseSegment(exercise, start, end, exercise.Bpm, 1.0, false, false, false);
        Assert.NotNull(silent);
        Assert.All(silent.Samples, sample => Assert.Equal(0, sample));
        Assert.InRange(silent.DurationSeconds, 0.9, exercise.BeatsPerBar * 60.0 / exercise.Bpm + 0.5);
    }

    [Fact]
    public void Wav_encoder_writes_a_valid_header_for_empty_and_short_clips()
    {
        var empty = WavEncoder.Encode([]);
        Assert.Equal(44, empty.Length);
        Assert.Equal("RIFF"u8.ToArray(), empty[..4]);
        Assert.Equal(36, BitConverter.ToInt32(empty, 4));

        var samples = new short[] { 0, 1000, -1000, 32767, -32768 };
        var wav = WavEncoder.Encode(samples);
        Assert.Equal(44 + samples.Length * 2, wav.Length);
        Assert.Equal(44 + samples.Length * 2 - 8, BitConverter.ToInt32(wav, 4));
        Assert.Equal(samples.Length * 2, BitConverter.ToInt32(wav, 40));
        Assert.Equal(samples, Enumerable.Range(0, samples.Length).Select(index => BitConverter.ToInt16(wav, 44 + index * 2)).ToArray());
    }

    [Fact]
    public void Rendering_twice_produces_same_length_valid_audio()
    {
        var first = _synth.RenderSingleNote(67, Technique.Normal, 0.5);
        var second = new GuitarSynth().RenderSingleNote(67, Technique.Normal, 0.5);
        AssertValidWav(first);
        AssertValidWav(second);
        Assert.Equal(first.Samples.Length, second.Samples.Length);
        Assert.Equal(first.DurationSeconds, second.DurationSeconds, 6);
    }
}
