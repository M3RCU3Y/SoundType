using NAudio.Wave;
using SoundType.Audio;

namespace SoundType.Tests;

public sealed class PreviewSampleProviderTests
{
    [Fact]
    public void CancellationFadesToZeroThenReleasesVoice()
    {
        using CancellationTokenSource cancellation = new();
        PreviewSampleProvider preview = new(new ConstantSource(), cancellation.Token);
        float[] buffer = new float[4000];
        Assert.Equal(100, preview.Read(buffer, 5, 100));
        Assert.Equal(1f, buffer[5]);
        cancellation.Cancel();
        int read = preview.Read(buffer, 5, 3990);
        Assert.Equal(1764, read);
        Assert.InRange(buffer[5], 0.99f, 1f);
        Assert.Equal(0f, buffer[5 + read - 1]);
        for (int i = 6; i < 5 + read; i++) Assert.True(buffer[i] <= buffer[i - 1]);
        Assert.Equal(0, preview.Read(buffer, 0, buffer.Length));
    }

    private sealed class ConstantSource : ISampleProvider
    {
        public WaveFormat WaveFormat => WaveFormat.CreateIeeeFloatWaveFormat(44100, 2);
        public int Read(float[] buffer, int offset, int count) { Array.Fill(buffer, 1f, offset, count); return count; }
    }
}
