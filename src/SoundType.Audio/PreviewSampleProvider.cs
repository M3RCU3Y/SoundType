using NAudio.Wave;

namespace SoundType.Audio;

/// <summary>Ends an audition with a short fade when its owner cancels it.</summary>
public sealed class PreviewSampleProvider(ISampleProvider source, CancellationToken cancellationToken) : ISampleProvider
{
    private readonly int _fadeSamples = Math.Max(1, source.WaveFormat.SampleRate / 50) * source.WaveFormat.Channels;
    private int _remaining = Math.Max(1, source.WaveFormat.SampleRate / 50) * source.WaveFormat.Channels;
    public WaveFormat WaveFormat => source.WaveFormat;

    public int Read(float[] buffer, int offset, int count)
    {
        if (_remaining == 0) return 0;
        bool cancelled = cancellationToken.IsCancellationRequested;
        int read = source.Read(buffer, offset, cancelled ? Math.Min(count, _remaining) : count);
        if (cancelled)
            for (int i = 0; i < read; i++) buffer[offset + i] *= (float)--_remaining / _fadeSamples;
        return read;
    }
}
