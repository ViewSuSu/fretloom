namespace Fretloom.Core.Audio;

/// <summary>Platform playback adapter. Implementations live in the Desktop, Android, iOS and Browser heads.</summary>
public interface IAudioBackend
{
    /// <summary>Play a clip. Resolves when playback ends, is stopped, or the token is cancelled.</summary>
    Task PlayAsync(AudioClip clip, bool loop, double volume, CancellationToken cancellationToken = default);

    void Stop();
}

public static class AudioBackendRegistry
{
    public static IAudioBackend Current { get; private set; } = new NullAudioBackend();

    public static void Register(IAudioBackend backend) => Current = backend;
}

/// <summary>Silent fallback used in tests, browser without audio and platforms without a backend.</summary>
public sealed class NullAudioBackend : IAudioBackend
{
    private CancellationTokenSource? _current;

    public async Task PlayAsync(AudioClip clip, bool loop, double volume, CancellationToken cancellationToken = default)
    {
        Stop();
        _current = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        var token = _current.Token;
        try
        {
            if (loop)
                await Task.Delay(Timeout.Infinite, token).ConfigureAwait(false);
            else
                await Task.Delay(TimeSpan.FromSeconds(clip.DurationSeconds), token).ConfigureAwait(false);
        }
        catch (OperationCanceledException)
        {
            // Stopping playback is a normal cancellation.
        }
    }

    public void Stop()
    {
        _current?.Cancel();
        _current?.Dispose();
        _current = null;
    }
}
