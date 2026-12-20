using Fretloom.Core;
using Fretloom.Core.Audio;
using Fretloom.Core.State;

namespace Fretloom.Services;

public sealed record ParsedRoute(string Path, IReadOnlyDictionary<string, string> Query);

/// <summary>Shared app services: persistent state, synth, navigation and lightweight toasts.</summary>
public sealed class AppServices
{
    public AppStore Store { get; }
    public GuitarSynth Synth { get; } = new();
    public string CurrentRoute { get; set; } = "/";

    public event Action<string>? NavigationRequested;
    public event Action<string, string>? ToastRequested;

    public AppServices(AppStore? store = null)
    {
        Store = store ?? new AppStore();
    }

    public AppState State => Store.State;

    public void Navigate(string route) => NavigationRequested?.Invoke(route);

    public void Toast(string message, string tone = "success") => ToastRequested?.Invoke(message, tone);

    public static ParsedRoute ParseRoute(string route)
    {
        var queryIndex = route.IndexOf('?');
        var path = queryIndex >= 0 ? route[..queryIndex] : route;
        var query = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        if (queryIndex >= 0)
        {
            foreach (var pair in route[(queryIndex + 1)..].Split('&', StringSplitOptions.RemoveEmptyEntries))
            {
                var parts = pair.Split('=', 2);
                query[Uri.UnescapeDataString(parts[0])] = parts.Length > 1 ? Uri.UnescapeDataString(parts[1]) : "";
            }
        }
        if (path.Length > 1) path = path.TrimEnd('/');
        return new ParsedRoute(path, query);
    }

    /// <summary>Play a one-shot clip (fretboard note, ear test, chord preview).</summary>
    public void PlayClip(AudioClip clip, bool loop = false)
    {
        _ = AudioBackendRegistry.Current.PlayAsync(clip, loop, State.Settings.Volume);
    }

    public void StopAudio() => AudioBackendRegistry.Current.Stop();
}
