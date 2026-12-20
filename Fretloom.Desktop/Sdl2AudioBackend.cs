using System.Runtime.InteropServices;
using Fretloom.Core.Audio;

namespace Fretloom.Desktop;

/// <summary>
/// Linux audio backend on SDL2 (bundled as libSDL2-2.0.so.0), so the app needs
/// no external ffplay / mpv / paplay / aplay installation. SDL2 picks PulseAudio,
/// PipeWire or ALSA at runtime. If SDL2 or an audio device is unavailable, this
/// falls back to the previous process-player chain and finally to silent timing.
/// </summary>
public sealed class Sdl2AudioBackend : IAudioBackend
{
    private const string Lib = "libSDL2-2.0.so.0";
    private const uint SdlInitAudio = 0x00000010;
    private const ushort AudioS16Lsb = 0x8010;

    [StructLayout(LayoutKind.Sequential)]
    private struct SdlAudioSpec
    {
        public int Freq;
        public ushort Format;
        public byte Channels;
        public byte Silence;
        public ushort Samples;
        public ushort Padding;
        public uint Size;
        public IntPtr Callback;
        public IntPtr UserData;
    }

    [DllImport(Lib, CallingConvention = CallingConvention.Cdecl)]
    private static extern int SDL_Init(uint flags);

    [DllImport(Lib, CallingConvention = CallingConvention.Cdecl)]
    private static extern IntPtr SDL_GetError();

    [DllImport(Lib, CallingConvention = CallingConvention.Cdecl)]
    private static extern uint SDL_OpenAudioDevice(IntPtr device, int isCapture, ref SdlAudioSpec desired, out SdlAudioSpec obtained, int allowedChanges);

    [DllImport(Lib, CallingConvention = CallingConvention.Cdecl)]
    private static extern void SDL_PauseAudioDevice(uint device, int pauseOn);

    [DllImport(Lib, CallingConvention = CallingConvention.Cdecl)]
    private static extern int SDL_QueueAudio(uint device, IntPtr data, uint length);

    [DllImport(Lib, CallingConvention = CallingConvention.Cdecl)]
    private static extern uint SDL_GetQueuedAudioSize(uint device);

    [DllImport(Lib, CallingConvention = CallingConvention.Cdecl)]
    private static extern void SDL_ClearQueuedAudio(uint device);

    [DllImport(Lib, CallingConvention = CallingConvention.Cdecl)]
    private static extern void SDL_CloseAudioDevice(uint device);

    private readonly object _gate = new();
    private readonly SemaphoreSlim _deviceGate = new(1, 1);
    private readonly ProcessAudioBackend _fallback = new();
    private CancellationTokenSource? _current;

    private static readonly object InitGate = new();
    private static int _initState; // 0 = not tried, 1 = ready, -1 = unavailable

    public async Task PlayAsync(AudioClip clip, bool loop, double volume, CancellationToken cancellationToken = default)
    {
        Stop();
        var cts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        lock (_gate) _current = cts;
        try
        {
            var hasSdl = EnsureSdl();
            var played = hasSdl && await Task.Run(
                () => PlayBlocking(BuildPcm(clip, volume), loop, cts.Token),
                cts.Token).ConfigureAwait(false);
            if (!played && !cts.IsCancellationRequested)
            {
                // No SDL audio device: keep the app usable through the old player chain.
                await _fallback.PlayAsync(clip, loop, volume, cts.Token).ConfigureAwait(false);
            }
        }
        catch (OperationCanceledException)
        {
            // Stopping playback is a normal cancellation.
        }
        catch
        {
            // Never let audio problems take down the app; fall back to the process player.
            if (!cts.IsCancellationRequested)
            {
                try
                {
                    await _fallback.PlayAsync(clip, loop, volume, cts.Token).ConfigureAwait(false);
                }
                catch
                {
                    // No audio available: stay silent, the UI keeps working.
                }
            }
        }
        finally
        {
            lock (_gate)
            {
                if (ReferenceEquals(_current, cts)) _current = null;
            }
            cts.Dispose();
        }
    }

    public void Stop()
    {
        CancellationTokenSource? cts;
        lock (_gate)
        {
            cts = _current;
            _current = null;
        }
        if (cts is null) return;
        try
        {
            cts.Cancel();
        }
        catch (ObjectDisposedException)
        {
            // The previous playback already finished and disposed its token.
        }
    }

    private static bool EnsureSdl()
    {
        lock (InitGate)
        {
            if (_initState != 0) return _initState == 1;
            try
            {
                _initState = SDL_Init(SdlInitAudio) == 0 ? 1 : -1;
                if (_initState == -1)
                    Console.Error.WriteLine($"[audio] SDL_Init failed: {Marshal.PtrToStringUTF8(SDL_GetError())}");
            }
            catch (Exception exception)
            {
                _initState = -1;
                Console.Error.WriteLine($"[audio] SDL2 unavailable ({exception.GetType().Name}); using the fallback player chain.");
            }
            return _initState == 1;
        }
    }

    /// <summary>Scale the mono 16-bit samples by the master volume into a little-endian PCM buffer.</summary>
    private static byte[] BuildPcm(AudioClip clip, double volume)
    {
        var gain = (float)Math.Clamp(volume, 0, 1);
        var samples = clip.Samples;
        var pcm = new byte[samples.Length * 2];
        if (Math.Abs(gain - 1f) < 0.001f)
        {
            Buffer.BlockCopy(samples, 0, pcm, 0, pcm.Length);
            return pcm;
        }
        for (var index = 0; index < samples.Length; index += 1)
        {
            var value = (short)Math.Clamp((int)Math.Round(samples[index] * gain), short.MinValue, short.MaxValue);
            pcm[index * 2] = (byte)(value & 0xFF);
            pcm[index * 2 + 1] = (byte)((value >> 8) & 0xFF);
        }
        return pcm;
    }

    /// <summary>Blocks until the clip ends or <paramref name="token"/> is cancelled. Returns false when no audio device opens.</summary>
    private bool PlayBlocking(byte[] pcm, bool loop, CancellationToken token)
    {
        _deviceGate.Wait();
        try
        {
            if (token.IsCancellationRequested) return true;
            var desired = new SdlAudioSpec
            {
                Freq = AudioClip.SampleRate,
                Format = AudioS16Lsb,
                Channels = 1,
                Samples = 1024,
            };
            var device = SDL_OpenAudioDevice(IntPtr.Zero, 0, ref desired, out _, 0);
            if (device == 0)
            {
                Console.Error.WriteLine($"[audio] SDL_OpenAudioDevice failed: {Marshal.PtrToStringUTF8(SDL_GetError())}");
                return false;
            }
            try
            {
                Queue(device, pcm);
                SDL_PauseAudioDevice(device, 0);
                if (!loop)
                {
                    while (!token.IsCancellationRequested)
                    {
                        if (SDL_GetQueuedAudioSize(device) == 0)
                        {
                            // SDL can report an empty queue a moment before the tail leaves the device.
                            Wait(140, token);
                            break;
                        }
                        Wait(15, token);
                    }
                }
                else
                {
                    while (!token.IsCancellationRequested)
                    {
                        var queued = SDL_GetQueuedAudioSize(device);
                        if (queued < (uint)pcm.Length * 2) Queue(device, pcm);
                        Wait(15, token);
                    }
                }
            }
            finally
            {
                SDL_ClearQueuedAudio(device);
                SDL_PauseAudioDevice(device, 1);
                SDL_CloseAudioDevice(device);
            }
            return true;
        }
        finally
        {
            _deviceGate.Release();
        }
    }

    private static void Queue(uint device, byte[] pcm)
    {
        var handle = GCHandle.Alloc(pcm, GCHandleType.Pinned);
        try
        {
            SDL_QueueAudio(device, handle.AddrOfPinnedObject(), (uint)pcm.Length);
        }
        finally
        {
            handle.Free();
        }
    }

    private static void Wait(int milliseconds, CancellationToken token)
    {
        if (token.WaitHandle.WaitOne(milliseconds)) throw new OperationCanceledException(token);
    }
}
