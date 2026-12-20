using Avalonia.Threading;
using Fretloom.Core;
using Fretloom.Core.Audio;
using Fretloom.Core.Data;

namespace Fretloom.Services;

public enum PracticeStatus
{
    Idle,
    CountIn,
    Playing,
    Paused,
    Finished,
}

public sealed class PracticeConfig
{
    public int Tempo { get; set; } = 72;
    public double Speed { get; set; } = 1;
    public string Mode { get; set; } = "guide";
    public bool CountIn { get; set; } = true;
    public bool Metronome { get; set; } = true;
    public bool Backing { get; set; } = true;
    public bool Loop { get; set; }
    public int LoopStartBar { get; set; } = 1;
    public int LoopEndBar { get; set; } = 2;

    public PracticeConfig Clone() => (PracticeConfig)MemberwiseClone();
}

public sealed record PracticeSnapshot(PracticeStatus Status, double Beat, double ElapsedSec);

public sealed record PracticeFinishInfo(double ElapsedSec, int Bpm, string Mode);

/// <summary>
/// Stopwatch-driven transport that plays pre-rendered WAV segments through the platform
/// audio backend. Looping and count-in clips are handled by the native backend.
/// </summary>
public sealed class PracticePlayback : IDisposable
{
    private readonly Exercise _exercise;
    private readonly GuitarSynth _synth;
    private readonly Func<double> _volumeProvider;
    private readonly DispatcherTimer _timer;
    private readonly System.Diagnostics.Stopwatch _clock = new();
    private CancellationTokenSource? _cts;
    private PracticeConfig _config;
    private PracticeStatus _status = PracticeStatus.Idle;
    private PracticeSnapshot _snapshot;
    private double _rangeStartBeat;
    private double _rangeEndBeat;
    private double _secPerBeat;
    private double _musicStartOffset;
    private double _cycleDuration;
    private double _firstSegmentDuration;
    private double _firstSegmentStartBeat;
    private double _elapsedBefore;
    private double _pausedBeat;
    private bool _shouldCountIn;
    private int _runToken;

    public event Action<PracticeSnapshot>? Updated;
    public event Action<PracticeFinishInfo>? Finished;

    public PracticeConfig Config => _config;
    public PracticeSnapshot Snapshot => _snapshot;
    public int EffectiveBpm => (int)Math.Round(_config.Tempo * _config.Speed);
    public bool IsActive => _status is PracticeStatus.Playing or PracticeStatus.CountIn;

    public PracticePlayback(Exercise exercise, GuitarSynth synth, PracticeConfig config, Func<double> volumeProvider)
    {
        _exercise = exercise;
        _synth = synth;
        _config = ClampConfig(config);
        _volumeProvider = volumeProvider;
        _snapshot = new PracticeSnapshot(PracticeStatus.Idle, 0, 0);
        _timer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(30) };
        _timer.Tick += OnTimerTick;
        RefreshTiming();
    }

    private void OnTimerTick(object? sender, EventArgs e) => OnTick();

    private PracticeConfig ClampConfig(PracticeConfig config)
    {
        var next = config.Clone();
        next.Tempo = Math.Clamp(next.Tempo, 40, 160);
        next.Speed = Math.Clamp(next.Speed, 0.4, 1.25);
        next.LoopStartBar = Math.Clamp(next.LoopStartBar, 1, _exercise.Bars);
        next.LoopEndBar = Math.Clamp(next.LoopEndBar, next.LoopStartBar, _exercise.Bars);
        return next;
    }

    private void RefreshTiming()
    {
        _secPerBeat = 60.0 / (_config.Tempo * _config.Speed);
        _rangeStartBeat = _config.Loop ? (_config.LoopStartBar - 1) * _exercise.BeatsPerBar : 0;
        _rangeEndBeat = _config.Loop ? _config.LoopEndBar * _exercise.BeatsPerBar : ExerciseLibrary.LengthBeats(_exercise);
    }

    private void Raise(PracticeSnapshot snapshot)
    {
        _snapshot = snapshot;
        Updated?.Invoke(snapshot);
    }

    private PracticeSnapshot ComputeSnapshot()
    {
        if (_status == PracticeStatus.Idle) return new PracticeSnapshot(_status, 0, 0);
        if (_status == PracticeStatus.Paused) return _snapshot;
        if (_status == PracticeStatus.Finished) return _snapshot;
        var elapsed = _clock.Elapsed.TotalSeconds;
        if (elapsed < _musicStartOffset)
        {
            var remaining = (_musicStartOffset - elapsed) / _secPerBeat;
            return new PracticeSnapshot(PracticeStatus.CountIn, -remaining, _elapsedBefore);
        }
        var active = elapsed - _musicStartOffset;
        if (_config.Loop)
        {
            var pos = active % _cycleDuration;
            return new PracticeSnapshot(PracticeStatus.Playing, _rangeStartBeat + pos / _secPerBeat, _elapsedBefore + active);
        }
        return new PracticeSnapshot(PracticeStatus.Playing, _firstSegmentStartBeat + active / _secPerBeat, _elapsedBefore + active);
    }

    private void OnTick()
    {
        if (!IsActive) return;
        var snap = ComputeSnapshot();
        if (_status == PracticeStatus.CountIn && snap.Status == PracticeStatus.Playing)
            _status = PracticeStatus.Playing;
        if (!_config.Loop && snap.Status == PracticeStatus.Playing && snap.ElapsedSec >= _elapsedBefore + _firstSegmentDuration - 0.005)
        {
            FinishRun(_elapsedBefore + _firstSegmentDuration);
            return;
        }
        Raise(snap);
    }

    private void StopAudio()
    {
        _runToken += 1;
        _cts?.Cancel();
        _cts?.Dispose();
        _cts = null;
        AudioBackendRegistry.Current.Stop();
        _timer.Stop();
        _clock.Stop();
    }

    private async Task PlayAudioAsync(AudioClip? countInClip, AudioClip segmentClip, int token)
    {
        var cts = new CancellationTokenSource();
        _cts = cts;
        var backend = AudioBackendRegistry.Current;
        var volume = _volumeProvider();
        try
        {
            if (countInClip is not null)
                await backend.PlayAsync(countInClip, false, volume, cts.Token).ConfigureAwait(false);
            if (cts.IsCancellationRequested || token != _runToken) return;
            await backend.PlayAsync(segmentClip, _config.Loop, volume, cts.Token).ConfigureAwait(false);
        }
        catch (OperationCanceledException)
        {
            // Expected when pausing, stopping or restarting.
        }
        catch
        {
            // A missing audio device must never break the practice room.
        }
    }

    public Task PlayAsync()
    {
        if (_status is PracticeStatus.Playing or PracticeStatus.CountIn) return Task.CompletedTask;
        RefreshTiming();
        if (_status is PracticeStatus.Idle or PracticeStatus.Finished)
        {
            _elapsedBefore = 0;
            _pausedBeat = _config.Loop ? _rangeStartBeat : 0;
        }
        var startBeat = _status == PracticeStatus.Paused
            ? _pausedBeat
            : _config.Loop ? _rangeStartBeat : 0;
        _pausedBeat = Math.Clamp(startBeat, _rangeStartBeat, Math.Max(_rangeStartBeat, _rangeEndBeat - 0.01));
        _shouldCountIn = _config.CountIn && _elapsedBefore == 0 && Math.Abs(_pausedBeat - (_config.Loop ? _rangeStartBeat : 0)) < 0.001;
        var countInBeats = _shouldCountIn ? _exercise.BeatsPerBar : 0;
        var countInDuration = countInBeats * _secPerBeat;
        var endBeat = _rangeEndBeat;
        _firstSegmentStartBeat = _pausedBeat;
        _firstSegmentDuration = Math.Max(0.05, (endBeat - _pausedBeat) * _secPerBeat);
        _cycleDuration = Math.Max(0.05, (_rangeEndBeat - _rangeStartBeat) * _secPerBeat);
        _musicStartOffset = countInDuration;

        var token = ++_runToken;
        AudioBackendRegistry.Current.Stop();
        var countInClip = _shouldCountIn ? _synth.RenderCountIn(_exercise.BeatsPerBar, _config.Tempo, _config.Speed) : null;
        var guide = _config.Mode == "guide";
        var metronome = _config.Metronome || _config.Mode == "follow";
        var segmentClip = _synth.RenderExerciseSegment(
            _exercise, _pausedBeat, endBeat, _config.Tempo, _config.Speed, guide, metronome, _config.Backing && _exercise.Chords is { Count: > 0 });

        _clock.Restart();
        _status = _shouldCountIn ? PracticeStatus.CountIn : PracticeStatus.Playing;
        _snapshot = _shouldCountIn
            ? new PracticeSnapshot(PracticeStatus.CountIn, -countInBeats, _elapsedBefore)
            : new PracticeSnapshot(PracticeStatus.Playing, _pausedBeat, _elapsedBefore);
        Updated?.Invoke(_snapshot);
        _timer.Start();
        _ = PlayAudioAsync(countInClip, segmentClip, token);
        return Task.CompletedTask;
    }

    public void Pause()
    {
        if (!IsActive) return;
        var wasCountIn = _status == PracticeStatus.CountIn;
        var snap = ComputeSnapshot();
        StopAudio();
        if (wasCountIn)
        {
            _pausedBeat = _firstSegmentStartBeat;
            _status = PracticeStatus.Paused;
            Raise(new PracticeSnapshot(PracticeStatus.Paused, _pausedBeat, _elapsedBefore));
            return;
        }
        _elapsedBefore = snap.ElapsedSec;
        _pausedBeat = _config.Loop ? _rangeStartBeat : snap.Beat;
        _status = PracticeStatus.Paused;
        Raise(new PracticeSnapshot(PracticeStatus.Paused, _pausedBeat, _elapsedBefore));
    }

    public void Toggle()
    {
        if (IsActive) Pause();
        else _ = PlayAsync();
    }

    public void Stop()
    {
        StopAudio();
        _status = PracticeStatus.Idle;
        _elapsedBefore = 0;
        _pausedBeat = 0;
        _firstSegmentStartBeat = 0;
        Raise(new PracticeSnapshot(PracticeStatus.Idle, 0, 0));
    }

    public void Complete()
    {
        if (_status is PracticeStatus.Idle or PracticeStatus.Finished) return;
        var snap = ComputeSnapshot();
        FinishRun(snap.ElapsedSec);
    }

    private void FinishRun(double elapsedSec)
    {
        if (_status == PracticeStatus.Finished) return;
        StopAudio();
        _status = PracticeStatus.Finished;
        _elapsedBefore = Math.Max(0, elapsedSec);
        _snapshot = new PracticeSnapshot(PracticeStatus.Finished, _rangeEndBeat, _elapsedBefore);
        var info = new PracticeFinishInfo(Math.Max(0, elapsedSec), EffectiveBpm, _config.Mode);
        Finished?.Invoke(info);
        Updated?.Invoke(_snapshot);
    }

    public void SetConfig(PracticeConfig nextConfig)
    {
        var previous = _config;
        var next = ClampConfig(nextConfig);
        var wasActive = IsActive;
        var snap = ComputeSnapshot();
        var previousRangeStart = _rangeStartBeat;
        var previousRangeEnd = _rangeEndBeat;
        _config = next;
        RefreshTiming();
        var onlyCountInChanged =
            previous.Tempo == next.Tempo &&
            Math.Abs(previous.Speed - next.Speed) < 0.0001 &&
            previous.Mode == next.Mode &&
            previous.Metronome == next.Metronome &&
            previous.Backing == next.Backing &&
            previous.Loop == next.Loop &&
            previous.LoopStartBar == next.LoopStartBar &&
            previous.LoopEndBar == next.LoopEndBar;
        if (onlyCountInChanged) return;

        var loopChanged =
            previous.Loop != next.Loop ||
            previous.LoopStartBar != next.LoopStartBar ||
            previous.LoopEndBar != next.LoopEndBar;

        if (wasActive)
        {
            var currentElapsed = snap.Status == PracticeStatus.CountIn ? _elapsedBefore : snap.ElapsedSec;
            var currentBeat = snap.Status == PracticeStatus.CountIn ? _firstSegmentStartBeat : snap.Beat;
            StopAudio();
            var resumeBeat = loopChanged
                ? (next.Loop ? _rangeStartBeat : Math.Clamp(currentBeat, 0, ExerciseLibrary.LengthBeats(_exercise) - 0.001))
                : Math.Clamp(currentBeat, _rangeStartBeat, Math.Max(_rangeStartBeat, _rangeEndBeat - 0.001));
            _pausedBeat = resumeBeat;
            _elapsedBefore = Math.Max(0, currentElapsed);
            _status = PracticeStatus.Paused;
            Raise(new PracticeSnapshot(PracticeStatus.Paused, _pausedBeat, _elapsedBefore));
            _ = PlayAsync();
            return;
        }

        if (_status == PracticeStatus.Paused)
        {
            if (loopChanged && next.Loop) _pausedBeat = _rangeStartBeat;
            else _pausedBeat = Math.Clamp(_pausedBeat, _rangeStartBeat, Math.Max(_rangeStartBeat, _rangeEndBeat - 0.001));
            Raise(new PracticeSnapshot(PracticeStatus.Paused, _pausedBeat, _elapsedBefore));
            return;
        }

        if (_status is PracticeStatus.Idle or PracticeStatus.Finished)
        {
            Raise(new PracticeSnapshot(_status, next.Loop ? _rangeStartBeat : 0, _status == PracticeStatus.Finished ? _elapsedBefore : 0));
        }
    }

    public void Dispose()
    {
        StopAudio();
        _timer.Tick -= OnTimerTick;
    }
}
