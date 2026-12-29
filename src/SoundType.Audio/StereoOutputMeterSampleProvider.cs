using System.Runtime.CompilerServices;
using NAudio.Wave;

namespace SoundType.Audio;

public readonly record struct StereoOutputLevel(float Left, float Right);

public sealed class StereoOutputMeterSampleProvider : ISampleProvider
{
    private readonly ISampleProvider _source;
    // Both floats fit in one atomic word. A UI poll cannot split a stereo frame
    // across two display intervals, even when it races the output callback.
    private long _levelBits;
    private long _peakBits;

    public StereoOutputMeterSampleProvider(ISampleProvider source)
    {
        _source = source;
        WaveFormat = source.WaveFormat;
    }

    public WaveFormat WaveFormat { get; }
    public StereoOutputLevel Level => Unsafe.BitCast<long, StereoOutputLevel>(Volatile.Read(ref _levelBits));

    /// <summary>Take both channel maxima since the previous poll, then start a fresh interval.</summary>
    public StereoOutputLevel TakeOutputPeak() =>
        Unsafe.BitCast<long, StereoOutputLevel>(Interlocked.Exchange(ref _peakBits, 0));

    private void Publish(StereoOutputLevel level)
    {
        Volatile.Write(ref _levelBits, Unsafe.BitCast<StereoOutputLevel, long>(level));
        if (level.Left == 0 && level.Right == 0) return;

        long observed = Volatile.Read(ref _peakBits);
        while (true)
        {
            var previous = Unsafe.BitCast<long, StereoOutputLevel>(observed);
            StereoOutputLevel peak = new(Math.Max(previous.Left, level.Left), Math.Max(previous.Right, level.Right));
            long merged = Unsafe.BitCast<StereoOutputLevel, long>(peak);
            if (merged == observed) return;
            long actual = Interlocked.CompareExchange(ref _peakBits, merged, observed);
            if (actual == observed) return;
            // A poll consumed the previous peak. Merge only into the new interval.
            observed = actual;
        }
    }

    public int Read(float[] buffer, int offset, int count)
    {
        int read = _source.Read(buffer, offset, count);
        if (read == 0)
        {
            Publish(default);
            return 0;
        }

        float left = 0.0f;
        float right = 0.0f;
        int channels = Math.Max(1, WaveFormat.Channels);
        for (int n = 0; n < read; n++)
        {
            float magnitude = Math.Abs(buffer[offset + n]);
            if (channels == 1 || n % channels == 0)
            {
                left = Math.Max(left, magnitude);
            }
            else if (n % channels == 1)
            {
                right = Math.Max(right, magnitude);
            }
        }

        Publish(channels == 1
            ? new StereoOutputLevel(left, left)
            : new StereoOutputLevel(left, right));
        return read;
    }
}
