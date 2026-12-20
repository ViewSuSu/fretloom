using System.Collections.Concurrent;
using Fretloom.Core.Data;

namespace Fretloom.Core.Audio;

/// <summary>
/// Offline additive guitar synthesis. Notes are rendered once per pitch and mixed into
/// WAV clips, so playback timing is delegated to each platform's native audio engine.
/// </summary>
public sealed class GuitarSynth
{
    private const int Sr = AudioClip.SampleRate;
    private readonly ConcurrentDictionary<(int Midi, bool Harmonic), float[]> _noteCache = new();

    private static readonly Dictionary<ChordQuality, int[]> QualityIntervals = new()
    {
        [ChordQuality.Major] = [0, 4, 7],
        [ChordQuality.Minor] = [0, 3, 7],
        [ChordQuality.Dominant7] = [0, 4, 7, 10],
        [ChordQuality.Major7] = [0, 4, 7, 11],
        [ChordQuality.Minor7] = [0, 3, 7, 10],
        [ChordQuality.Sus4] = [0, 5, 7],
        [ChordQuality.Sus2] = [0, 2, 7],
        [ChordQuality.Power5] = [0, 7, 12],
    };

    private float[] GetPluckBuffer(int midi, bool harmonic)
    {
        return _noteCache.GetOrAdd((midi, harmonic), key => RenderPluck(key.Midi, key.Harmonic));
    }

    private static float[] RenderPluck(int midi, bool harmonic)
    {
        var freq = MusicTheory.MidiToFreq(midi);
        var duration = harmonic ? 3.0 : 2.8;
        var length = (int)(Sr * duration);
        var data = new float[length];
        var partials = harmonic ? 4 : 8;
        var inharmonicity = harmonic ? 0.00005 : 0.00035;
        const double pluckPosition = 0.23;
        for (var h = 1; h <= partials; h += 1)
        {
            var ratio = h * Math.Sqrt(1 + inharmonicity * h * h);
            var partialFreq = freq * ratio;
            if (partialFreq > Sr * 0.45) continue;
            var pluckShape = 0.38 + 0.62 * Math.Abs(Math.Sin(h * Math.PI * pluckPosition));
            var amplitude = harmonic
                ? new[] { 0.78, 0.24, 0.1, 0.045 }[h - 1]
                : 0.78 * pluckShape / Math.Pow(h, 1.24);
            var decay = harmonic ? 0.72 + h * 0.24 : 1.25 + h * 0.34;
            var attack = harmonic ? 0.007 : 0.0035;
            var phase = (midi * 37 + h * 53) % 360 * Math.PI / 180;
            var twoPiF = 2 * Math.PI * partialFreq;
            for (var i = 0; i < length; i += 1)
            {
                var t = i / (double)Sr;
                var envelope = (1 - Math.Exp(-t / attack)) * Math.Exp(-t * decay);
                data[i] += (float)(amplitude * envelope * Math.Sin(twoPiF * t + phase));
            }
        }

        if (!harmonic)
        {
            var transientSamples = Math.Min(length, (int)(Sr * 0.028));
            var noise = 0.0;
            for (var i = 0; i < transientSamples; i += 1)
            {
                var t = i / (double)Sr;
                noise = noise * 0.72 + (Random.Shared.NextDouble() * 2 - 1) * 0.28;
                data[i] += (float)(noise * 0.1 * Math.Exp(-t * 130));
            }
        }

        var peak = 0f;
        foreach (var value in data) peak = Math.Max(peak, Math.Abs(value));
        var gain = peak > 0 ? 0.72f / peak : 1f;
        var fadeSamples = (int)(Sr * 0.22);
        for (var i = 0; i < length; i += 1)
        {
            var value = data[i] * gain;
            if (i > length - fadeSamples)
            {
                var fade = (length - i) / (float)fadeSamples;
                value *= fade * fade;
            }
            data[i] = value;
        }
        return data;
    }

    private static void AddNote(
        float[] target,
        int startSample,
        int midi,
        double durationSec,
        double velocity,
        Technique technique,
        float[] noteBuffer)
    {
        if (startSample >= target.Length) return;
        var holdSamples = (int)(Math.Max(durationSec, 0.32) * Sr);
        var releaseSamples = (int)(0.22 * Sr);
        var available = Math.Min(noteBuffer.Length, target.Length - startSample);
        var end = Math.Min(available, holdSamples + releaseSamples);
        var start = Math.Max(0, startSample);
        if (startSample < 0) available = Math.Min(noteBuffer.Length, target.Length);
        for (var i = 0; i < end && start + i < target.Length; i += 1)
        {
            var env = 1f;
            if (i > holdSamples) env = Math.Max(0f, 1f - (i - holdSamples) / (float)releaseSamples);
            target[start + i] += noteBuffer[i] * (float)velocity * env;
        }
    }

    private void AddNote(
        float[] target,
        int startSample,
        int midi,
        double durationSec,
        double velocity,
        Technique technique)
    {
        if (startSample >= target.Length) return;
        var noteBuffer = GetPluckBuffer(midi, technique == Technique.Harmonic);
        var holdSamples = (int)(Math.Max(durationSec, 0.32) * Sr);
        var releaseSamples = (int)(0.22 * Sr);
        var available = Math.Min(noteBuffer.Length, target.Length - startSample);
        var end = Math.Min(available, holdSamples + releaseSamples);
        for (var i = 0; i < end; i += 1)
        {
            var env = 1f;
            if (i > holdSamples) env = Math.Max(0f, 1f - (i - holdSamples) / (float)releaseSamples);
            target[startSample + i] += noteBuffer[i] * (float)velocity * env;
        }
    }

    private static void AddClick(float[] target, int startSample, bool accent, double level = 0.85)
    {
        if (startSample >= target.Length) return;
        var freq = accent ? 1280.0 : 860.0;
        var length = Math.Min(target.Length - startSample, (int)(Sr * 0.09));
        var decay = accent ? 62.0 : 78.0;
        var peak = (accent ? 0.46 : 0.3) * level;
        for (var i = 0; i < length; i += 1)
        {
            var t = i / (double)Sr;
            var env = Math.Exp(-t * decay);
            var sweep = freq * (1 - 0.22 * Math.Min(1, t / 0.04));
            var sample = Math.Sin(2 * Math.PI * sweep * t) + 0.25 * Math.Sin(4 * Math.PI * sweep * t);
            target[startSample + i] += (float)(sample * peak * env);
        }
    }

    private static void AddPad(
        float[] target,
        int startSample,
        int rootPc,
        ChordQuality quality,
        double durationSec,
        double gain = 0.042)
    {
        if (startSample >= target.Length) return;
        var intervals = QualityIntervals.TryGetValue(quality, out var found) ? found : QualityIntervals[ChordQuality.Major];
        var root = 36 + rootPc;
        var notes = new List<int> { root, root + 12, root + 12 + intervals[1], root + 12 + intervals[2] };
        if (intervals.Length > 3) notes.Add(root + 12 + intervals[3]);
        var start = Math.Max(0, startSample);
        var totalSeconds = Math.Max(durationSec, 0.4);
        var endSample = Math.Min(target.Length, startSample + (int)((totalSeconds + 0.5) * Sr));
        var attack = 0.14;
        var release = 0.45;
        foreach (var midi in notes)
        {
            var freq = MusicTheory.MidiToFreq(midi);
            for (var i = startSample; i < endSample; i += 1)
            {
                var t = (i - startSample) / (double)Sr;
                double env;
                if (t < attack) env = t / attack;
                else if (t < totalSeconds) env = 1;
                else env = Math.Max(0, 1 - (t - totalSeconds) / release);
                if (env <= 0) continue;
                var s = Math.Sin(2 * Math.PI * freq * t) * 0.72 + Math.Sin(2 * Math.PI * freq * 1.003 * t) * 0.2;
                target[i] += (float)(s * env * gain);
            }
        }
    }

    private static AudioClip Finish(float[] mix)
    {
        var samples = new short[mix.Length];
        for (var i = 0; i < mix.Length; i += 1)
        {
            var value = Math.Clamp(mix[i], -0.98f, 0.98f);
            samples[i] = (short)(value * short.MaxValue);
        }
        return new AudioClip(samples);
    }

    private static float[] NewBuffer(double seconds) => new float[Math.Max(1, (int)Math.Ceiling(seconds * Sr))];

    public AudioClip RenderSingleNote(int midi, Technique technique = Technique.Normal, double durationSec = 1.1, double velocity = 0.82)
    {
        var buffer = NewBuffer(durationSec + 1.2);
        AddNote(buffer, 0, midi, durationSec, velocity, technique);
        return Finish(buffer);
    }

    public AudioClip RenderSequence(IReadOnlyList<int> midis, double gapSec = 0.58, double noteDuration = 1.1, double velocity = 0.82)
    {
        var total = (midis.Count == 0 ? 0 : (midis.Count - 1) * gapSec) + Math.Min(noteDuration, 1.4) + 0.6;
        var buffer = NewBuffer(Math.Max(0.4, total));
        for (var index = 0; index < midis.Count; index += 1)
        {
            var start = (int)((0.05 + index * gapSec) * Sr);
            AddNote(buffer, start, midis[index], noteDuration, velocity, Technique.Normal);
        }
        return Finish(buffer);
    }

    public AudioClip RenderChord(IReadOnlyList<int> midis, bool arpeggio = false)
    {
        var sequence = new List<(int Midi, double Time)>();
        if (!arpeggio)
        {
            for (var i = 0; i < midis.Count; i += 1) sequence.Add((midis[i], 0.05 + i * 0.035));
        }
        else
        {
            var up = midis.ToList();
            var down = midis.Reverse().Skip(1).Take(Math.Max(0, midis.Count - 2)).ToList();
            var pattern = up.Concat(down).Concat(up).ToList();
            for (var i = 0; i < pattern.Count; i += 1) sequence.Add((pattern[i], 0.05 + i * 0.16));
        }
        var duration = sequence.Count == 0 ? 0.5 : sequence.Max(item => item.Time) + 1.6;
        var buffer = NewBuffer(duration + 0.5);
        foreach (var (midi, time) in sequence)
            AddNote(buffer, (int)(time * Sr), midi, 1.4, 0.68, Technique.Normal);
        return Finish(buffer);
    }

    public AudioClip RenderScale(int[] intervals, int rootPc, int octave = 3)
    {
        var startMidi = 12 * (octave + 1) + rootPc;
        var ascending = intervals.Select(interval => startMidi + interval).ToList();
        var descending = ascending.AsEnumerable().Reverse().Skip(1).ToList();
        var all = ascending.Concat(descending).ToList();
        return RenderSequence(all, 0.32, 0.78, 0.74);
    }

    public AudioClip RenderCountIn(int beats, int tempo, double speed)
    {
        var secPerBeat = 60.0 / (tempo * speed);
        var buffer = NewBuffer(beats * secPerBeat);
        for (var beat = 0; beat < beats; beat += 1)
            AddClick(buffer, (int)(beat * secPerBeat * Sr), beat == 0, 0.9);
        return Finish(buffer);
    }

    /// <summary>One bar of a metronome loop, including all subdivisions.</summary>
    public AudioClip RenderMetronomeBar(int beatsPerBar, int subdivision, int bpm, IReadOnlyCollection<int> accentBeats)
    {
        var beatSec = 60.0 / bpm;
        var barSeconds = beatsPerBar * beatSec;
        var buffer = NewBuffer(barSeconds);
        for (var beat = 0; beat < beatsPerBar; beat += 1)
        {
            for (var sub = 0; sub < subdivision; sub += 1)
            {
                var time = beat * beatSec + sub * beatSec / subdivision;
                var sample = (int)Math.Round(time * Sr);
                if (sample >= buffer.Length) continue;
                var accent = sub == 0 && accentBeats.Contains(beat);
                AddClick(buffer, sample, accent, 0.9);
            }
        }
        return Finish(buffer);
    }

    public AudioClip RenderExerciseSegment(
        Exercise exercise,
        double startBeat,
        double endBeat,
        int tempo,
        double speed,
        bool guide,
        bool metronome,
        bool backing)
    {
        var secPerBeat = 60.0 / (tempo * speed);
        var duration = Math.Max(0.05, (endBeat - startBeat) * secPerBeat);
        var buffer = NewBuffer(duration);
        if (guide)
        {
            foreach (var note in exercise.Notes)
            {
                if (note.Beat < startBeat - 0.0005 || note.Beat >= endBeat - 0.0005) continue;
                var start = (int)Math.Round((note.Beat - startBeat) * secPerBeat * Sr);
                var midi = MusicTheory.FretMidi(note.String, note.Fret, exercise.Tuning);
                AddNote(buffer, start, midi, note.Duration * secPerBeat, 0.8, note.Technique);
            }
        }
        if (metronome)
        {
            for (var beat = (int)Math.Ceiling(startBeat - 0.0005); beat < endBeat - 0.0005; beat += 1)
            {
                var start = (int)Math.Round((beat - startBeat) * secPerBeat * Sr);
                AddClick(buffer, start, beat % exercise.BeatsPerBar == 0, 0.85);
            }
        }
        if (backing && exercise.Chords is { Count: > 0 } chords)
        {
            for (var index = 0; index < chords.Count; index += 1)
            {
                var chord = chords[index];
                var nextBeat = index + 1 < chords.Count ? chords[index + 1].Beat : exercise.Bars * exercise.BeatsPerBar;
                var overlapStart = Math.Max(chord.Beat, startBeat);
                var overlapEnd = Math.Min(nextBeat, endBeat);
                if (overlapEnd - overlapStart < 0.02) continue;
                var start = (int)Math.Round((overlapStart - startBeat) * secPerBeat * Sr);
                AddPad(buffer, start, chord.RootPc, chord.Quality, (overlapEnd - overlapStart) * secPerBeat);
            }
        }
        // Fade the last few milliseconds to avoid a click when the clip is cut.
        var fade = Math.Min(buffer.Length, (int)(Sr * 0.008));
        for (var i = 0; i < fade; i += 1)
            buffer[buffer.Length - 1 - i] *= i / (float)fade;
        return Finish(buffer);
    }
}
