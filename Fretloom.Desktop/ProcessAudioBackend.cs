using System.Diagnostics;
using Fretloom.Core.Audio;

namespace Fretloom.Desktop;

/// <summary>
/// Cross-platform audio backend for Linux and macOS. It writes the WAV clip to a temp
/// file and asks an installed player (afplay, ffplay, mpv, paplay, aplay) to play it.
/// When no player is available it falls back to silent wall-clock timing, so the app
/// still works in CI or on minimal systems.
/// </summary>
public sealed class ProcessAudioBackend : IAudioBackend
{
    private readonly object _gate = new();
    private Process? _process;
    private CancellationTokenSource? _current;

    private static (string File, Func<string, double, List<string>> Args)? FindPlayer()
    {
        var candidates = new List<(string Name, Func<string, double, List<string>> Args)>
        {
            ("afplay", (file, volume) => new List<string> { file, "-v", Math.Clamp(volume, 0, 1).ToString("0.##", System.Globalization.CultureInfo.InvariantCulture) }),
            ("ffplay", (file, volume) => new List<string> { "-nodisp", "-autoexit", "-loglevel", "quiet", "-volume", ((int)(Math.Clamp(volume, 0, 1) * 100)).ToString(), file }),
            ("mpv", (file, volume) => new List<string> { "--no-video", "--really-quiet", $"--volume={(int)(Math.Clamp(volume, 0, 1) * 100)}", file }),
            ("paplay", (file, volume) => new List<string> { $"--volume={(int)(Math.Clamp(volume, 0, 1) * 65536)}", file }),
            ("aplay", (file, _) => new List<string> { "-q", file }),
        };
        var pathDirs = (Environment.GetEnvironmentVariable("PATH") ?? string.Empty).Split(Path.PathSeparator, StringSplitOptions.RemoveEmptyEntries);
        foreach (var candidate in candidates)
        {
            foreach (var dir in pathDirs)
            {
                try
                {
                    var path = Path.Combine(dir, candidate.Name);
                    if (File.Exists(path)) return (path, candidate.Args);
                }
                catch
                {
                    // Ignore malformed PATH entries.
                }
            }
        }
        return null;
    }

    public async Task PlayAsync(AudioClip clip, bool loop, double volume, CancellationToken cancellationToken = default)
    {
        Stop();
        var linked = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        lock (_gate) _current = linked;
        var temp = Path.Combine(Path.GetTempPath(), $"fretloom-{Guid.NewGuid():N}.wav");
        try
        {
            await File.WriteAllBytesAsync(temp, clip.Wav, linked.Token).ConfigureAwait(false);
            var player = FindPlayer();
            if (player is null)
            {
                await SilentAsync(clip, loop, linked.Token).ConfigureAwait(false);
                return;
            }
            do
            {
                linked.Token.ThrowIfCancellationRequested();
                var info = new ProcessStartInfo(player.Value.File)
                {
                    UseShellExecute = false,
                    CreateNoWindow = true,
                    RedirectStandardOutput = true,
                    RedirectStandardError = true,
                };
                foreach (var arg in player.Value.Args(temp, volume)) info.ArgumentList.Add(arg);
                using var process = new Process { StartInfo = info };
                if (!process.Start())
                {
                    await SilentAsync(clip, loop, linked.Token).ConfigureAwait(false);
                    return;
                }
                lock (_gate) _process = process;
                try
                {
                    await process.WaitForExitAsync(linked.Token).ConfigureAwait(false);
                }
                catch (OperationCanceledException)
                {
                    try { process.Kill(entireProcessTree: true); } catch { }
                    break;
                }
            } while (loop);
        }
        catch (OperationCanceledException)
        {
            // Stopping playback is a normal cancellation.
        }
        catch
        {
            // Never let an audio problem take down the app.
        }
        finally
        {
            try { if (File.Exists(temp)) File.Delete(temp); } catch { }
        }
    }

    public void Stop()
    {
        lock (_gate)
        {
            try { _current?.Cancel(); } catch { }
            try
            {
                if (_process is { HasExited: false }) _process.Kill(entireProcessTree: true);
            }
            catch { }
            _process = null;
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
            // Expected.
        }
    }
}
