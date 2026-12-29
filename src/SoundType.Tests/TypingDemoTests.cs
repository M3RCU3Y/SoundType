using NAudio.Wave;
using SoundType.Audio;
using SoundType.Core.Models;
using SoundType.Core.Rules;

namespace SoundType.Tests;

public sealed class TypingDemoTests
{
    [Fact]
    public async Task RenderWav_WritesTheAuditionPhraseWithReleasesAndFiniteStereoOutput()
    {
        var pack = Pack("keyboard", ("normal", .3f), ("normal-release", -.15f));
        var mix = new SoundMix { VariationMode = SampleVariationMode.Consistent };
        byte[] audio = await TypingDemo.RenderWavAsync(pack, mix);
        using WaveFileReader reader = new(new MemoryStream(audio));
        Assert.Equal(44100, reader.WaveFormat.SampleRate);
        Assert.Equal(16, reader.WaveFormat.BitsPerSample);
        Assert.Equal(2, reader.WaveFormat.Channels);
        Assert.InRange(Math.Abs(reader.TotalTime.TotalMilliseconds - TypingDemo.Phrase.Sum(p => p.Interval)), 0, 0.1);
        float[] samples = ReadFrames(reader);
        Assert.True(samples[10] > .05f);
        Assert.Equal(samples[10], samples[11]);
        int release = (int)Math.Round(44100 * TypingDemo.HoldMilliseconds(TypingDemo.Phrase[0].Interval) / 1000d);
        Assert.True(samples[2 * release + 10] < -.02f);
        Assert.Equal(0, samples[^1]);
        Assert.Equal(0, samples[^2]);
        Assert.False(mix.BellEnabled);
    }

    [Fact]
    public async Task MutedChannels_AreSilentAndOnlyTheOptionalBellSoundsOnEnter()
    {
        var pack = Pack("keyboard", ("normal", .35f));
        var mix = new SoundMix();
        mix.Levels.Normal = 0;
        await Assert.ThrowsAsync<InvalidOperationException>(() => TypingDemo.RenderWavAsync(pack, mix));
        mix.BellEnabled = true;
        mix.Bell = "ding-14";
        await Assert.ThrowsAsync<InvalidOperationException>(() => TypingDemo.RenderWavAsync(pack, mix));
        var bells = Pack("bells", ("ding-14", .25f));
        byte[] audio = await TypingDemo.RenderWavAsync(pack, mix, bells);
        using WaveFileReader reader = new(new MemoryStream(audio));
        var samples = ReadFrames(reader);
        int enterAt = TypingDemo.Phrase.TakeWhile(p => p.Code != "Enter").Sum(p => p.Interval);
        int offset = (int)Math.Round(enterAt * 44.1) * 2;
        Assert.DoesNotContain(samples.Take(offset), s => s != 0);
        Assert.True(samples[offset + 10] > .01);
        Assert.Equal("enter", TypingDemo.BellGroup("Random"));
    }

    [Fact]
    public void SpecificReleases_TakePriorityOverFallbacks()
    {
        var pack = Pack("keyboard", ("normal", .2f), ("normal-release", .15f), ("space-release", .1f));
        Assert.Equal("space-release", RuleEngine.ResolveReleaseGroup(pack.Metadata, "space"));
        Assert.Equal("normal-release", RuleEngine.ResolveReleaseGroup(pack.Metadata, "enter"));
        Assert.Null(RuleEngine.ResolveReleaseGroup(null, "tab"));
    }

    private static float[] ReadFrames(WaveFileReader reader)
    {
        var samples = new float[reader.Length / 2];
        Assert.Equal(samples.Length, reader.ToSampleProvider().Read(samples, 0, samples.Length));
        return samples;
    }

    private static LoadedSoundPack Pack(string id, params (string Group, float Amplitude)[] voices)
    {
        SoundPackMetadata metadata = new() { Id = id, Name = id };
        Dictionary<string, IReadOnlyList<LoadedSoundSample>> samples = [];
        foreach ((string group, float amplitude) in voices)
        {
            string path = group + ".wav";
            metadata.Groups[group] = [path];
            samples[group] = [new LoadedSoundSample(path, SoundSampleFormat.Wav, [],
                Enumerable.Repeat(amplitude, 882).ToArray(), WaveFormat.CreateIeeeFloatWaveFormat(44100, 2))];
        }
        return new LoadedSoundPack(metadata, samples);
    }
}
