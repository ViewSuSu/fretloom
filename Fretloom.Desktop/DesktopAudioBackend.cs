using Fretloom.Core.Audio;
using NAudio.Wave;

namespace Fretloom.Desktop;

/// <summary>
/// Windows desktop playback using NAudio. If no output device is available (CI, remote
/// desktops, Linux/macOS without a compatible device) playback silently falls back to
/// wall-clock timing so the rest of the app keeps working.
/// </summary>
public sealed class DesktopAudioBackend : IAudioBackend
{
    private readonly object _gate = new();
    private WaveOutEvent? _output;
    private CancellationTokenSource? _current;

    public Task PlayAsync(AudioClip clip, bool loop, double volume, CancellationToken cancellationToken = default)
    {
        Stop();
        var linked = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        lock (_gate) _current = linked;
        try
        {
            var stream = new MemoryStream(clip.Wav, writable: false);
            var reader = new WaveFileReader(stream);
            IWaveProvider provider = loop ? new LoopWaveProvider(reader) : reader;
            var output = new WaveOutEvent { DesiredLatency = 80, Volume = (float)Math.Clamp(volume, 0, 1) };
            output.Init(provider);
            lock (_gate) _output = output;
            var completion = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            output.PlaybackStopped += (_, _) => completion.TrySetResult();
            linked.Token.Register(() =>
            {
                try { output.Stop(); } catch { /* already stopped */ }
                completion.TrySetResult();
            });
            output.Play();
            return completion.Task.ContinueWith(_ =>
            {
                try { output.Dispose(); } catch { }
                try { reader.Dispose(); } catch { }
                try { stream.Dispose(); } catch { }
                if (ReferenceEquals(_output, output)) _output = null;
            }, TaskScheduler.Default);
        }
        catch
        {
            return SilentAsync(clip, loop, linked.Token);
        }
    }

    public void Stop()
    {
        lock (_gate)
        {
            try { _current?.Cancel(); } catch { }
            try { _output?.Stop(); } catch { }
            _current = null;
        }
    }

    private static async Task SilentAsync(AudioClip clip, bool loop, CancellationToken token)
    {
        try
        {
            if (loop) await Task.Delay(Timeout.Infinite, token).ConfigureAwait(false);
            else await Task.Delay(TimeSpan.FromSeconds(clip.DurationSeconds), token).ConfigureAwait(false);
        }
        catch (OperationCanceledException)
        {
            // Normal stop.
        }
    }

    private sealed class LoopWaveProvider : IWaveProvider
    {
        private readonly WaveFileReader _reader;
        public WaveFormat WaveFormat => _reader.WaveFormat;
        public LoopWaveProvider(WaveFileReader reader) => _reader = reader;

        public int Read(byte[] buffer, int offset, int count)
        {
            var total = 0;
            while (total < count)
            {
                var read = _reader.Read(buffer, offset + total, count - total);
                if (read == 0)
                {
                    _reader.Position = 0;
                    read = _reader.Read(buffer, offset + total, count - total);
                    if (read == 0) break;
                }
                total += read;
            }
            return total;
        }
    }
}
