namespace Fretloom.Core.Audio;

/// <summary>16-bit mono PCM audio plus a ready-to-play WAV container.</summary>
public sealed class AudioClip
{
    public const int SampleRate = 44100;
    public short[] Samples { get; }
    public byte[] Wav { get; }
    public double DurationSeconds => Samples.Length / (double)SampleRate;

    public AudioClip(short[] samples)
    {
        Samples = samples;
        Wav = WavEncoder.Encode(samples, SampleRate);
    }
}

public static class WavEncoder
{
    public static byte[] Encode(short[] samples, int sampleRate = AudioClip.SampleRate)
    {
        var dataBytes = samples.Length * 2;
        var bytes = new byte[44 + dataBytes];
        using var stream = new MemoryStream(bytes);
        using var writer = new BinaryWriter(stream);
        writer.Write("RIFF"u8);
        writer.Write(36 + dataBytes);
        writer.Write("WAVE"u8);
        writer.Write("fmt "u8);
        writer.Write(16);
        writer.Write((short)1); // PCM
        writer.Write((short)1); // mono
        writer.Write(sampleRate);
        writer.Write(sampleRate * 2);
        writer.Write((short)2);
        writer.Write((short)16);
        writer.Write("data"u8);
        writer.Write(dataBytes);
        foreach (var sample in samples) writer.Write(sample);
        writer.Flush();
        return bytes;
    }
}
