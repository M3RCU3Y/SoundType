using NAudio.Wave;
using SoundType.Core.Models;
using SoundType.Core.Rules;

namespace SoundType.Audio;

/// <summary>The same synthetic keystrokes drive live auditions and offline WAV exports.</summary>
public static class TypingDemo
{
    public static IReadOnlyList<(string Code, int Interval)> Phrase { get; } = Array.AsReadOnly<(string, int)>(
    [
        ("S", 135), ("O", 93), ("U", 122), ("N", 99), ("D", 173), ("Space", 195),
        ("T", 138), ("Y", 101), ("P", 94), ("R", 255), ("Backspace", 205),
        ("E", 260), ("Enter", 420)
    ]);

    public static string BellGroup(string? choice) =>
        string.IsNullOrWhiteSpace(choice) || choice.Equals("random", StringComparison.OrdinalIgnoreCase)
            ? "enter" : choice;

    public static KeyIdentity Key(string code) =>
        new(code, code, code.Length == 1 ? KeyCategory.Character : KeyCategory.Special);

    public static int HoldMilliseconds(int interval) => Math.Min(68, interval / 2);

    /// <summary>Render a detached mix at unity master gain. No physical input or output devices are opened.</summary>
    public static async Task<byte[]> RenderWavAsync(LoadedSoundPack pack, SoundMix mix, LoadedSoundPack? bells = null)
    {
        if (mix.BellEnabled && (bells is null || !bells.Samples.TryGetValue(BellGroup(mix.Bell), out var hits) || hits.Count == 0))
            throw new InvalidOperationException("The selected Enter bell is unavailable.");

        RenderOutput output = new();
        await using AudioEngine engine = new(output) { MasterVolume = 1 };
        engine.LoadPack(pack);
        if (bells is not null && mix.BellEnabled) engine.LoadPack(bells, makeActive: false);

        int rate = output.Mixer.WaveFormat.SampleRate;
        int channels = output.Mixer.WaveFormat.Channels;
        using MemoryStream bytes = new();
        using (var writer = new WaveFileWriter(bytes, new WaveFormat(rate, 16, channels)))
        {
            int elapsedMs = 0, writtenFrames = 0;
            float[] buffer = new float[1024 * channels];
            bool audible = false;
            foreach ((string code, int interval) in Phrase)
            {
                KeyIdentity key = Key(code);
                string group = RuleEngine.ResolveGroup(key, pack.Metadata);
                double level = mix.Levels.GetVolumeForGroup(group);
                Play(group);
                bool withBell = code == "Enter" && mix.BellEnabled;
                if (withBell) Play(BellGroup(mix.Bell), bell: true);
                int down = HoldMilliseconds(interval);
                WriteAudio(down);
                if (RuleEngine.ResolveReleaseGroup(pack.Metadata, group) is { } release) Play(release);
                WriteAudio((withBell ? 1600 : interval) - down, final: code == "Enter");

                void Play(string soundGroup, bool bell = false)
                {
                    if (!engine.TryPlay(new PlaybackRequest
                    {
                        Key = key, SoundPackId = bell ? bells!.Metadata.Id : pack.Metadata.Id,
                        SoundGroup = soundGroup, VolumeMultiplier = bell ? mix.BellVolume : level,
                        PreviewMix = bell ? null : mix, BypassSoundShaping = bell, UsePackSampleSelection = bell
                    }))
                        throw new InvalidOperationException($"Could not render {soundGroup} for the typing demo.");
                }
            }
            if (!audible) throw new InvalidOperationException("The demo is silent. Check the channel levels.");

            void WriteAudio(int milliseconds, bool final = false)
            {
                // Round the absolute position so fractional frames never accumulate between keys.
                elapsedMs += milliseconds;
                int end = (int)Math.Round(elapsedMs * rate / 1000d);
                int fade = rate / 50;
                while (writtenFrames < end)
                {
                    int count = Math.Min(buffer.Length, (end - writtenFrames) * channels);
                    if (output.Mixer.Read(buffer, 0, count) != count)
                        throw new InvalidOperationException("The demo ended unexpectedly.");
                    for (int i = 0; i < count; i++)
                    {
                        if (final) buffer[i] *= Math.Min(1f, (end - writtenFrames - i / channels - 1) / (float)fade);
                        audible |= Math.Abs(buffer[i]) > 0.0001f;
                    }
                    writer.WriteSamples(buffer, 0, count);
                    writtenFrames += count / channels;
                }
            }
        }
        return bytes.ToArray();
    }

    private sealed class RenderOutput : IAudioOutputDeviceFactory, IAudioOutputDevice
    {
        public ISampleProvider Mixer { get; private set; } = null!;
        public PlaybackState PlaybackState { get; private set; }
        public IAudioOutputDevice Create() => this;
        public void Init(ISampleProvider provider) => Mixer = provider;
        public void Play() => PlaybackState = PlaybackState.Playing;
        public void Stop() => PlaybackState = PlaybackState.Stopped;
        public void Dispose() => Stop();
    }
}
