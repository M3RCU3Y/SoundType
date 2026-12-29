using NAudio.Wave;
using SoundType.Audio;
using SoundType.Core.Models;

namespace SoundType.Tests;

public sealed class AudioProcessingTests
{
    [Fact]
    public async Task PreviewMixShapesOnlyItsOwnAudioAndRespectsBypass()
    {
        FakeAudioOutputDeviceFactory factory = new();
        await using AudioEngine engine = new(factory)
        {
            MasterVolume = 0.5, SampleVariationMode = SampleVariationMode.Consistent
        };
        engine.LoadPack(CreateLoadedPack("test", Enumerable.Repeat(0.2f, 256).ToArray()));
        float[] Render(SoundMix? preview)
        {
            Assert.True(engine.TryPlay(new PlaybackRequest
            {
                Key = new KeyIdentity("F", "F", KeyCategory.Character),
                SoundGroup = "normal", PreviewMix = preview
            }));
            return ReadOutput(factory.CreatedDevices.Single().Provider, 1024);
        }

        SoundMix mix = new() { VariationMode = SampleVariationMode.Consistent };
        mix.Eq.PreampDb = -6;
        float[] flat = Render(null);
        Assert.True(flat.Max() > 0);
        Assert.Equal(flat, Render(mix));
        mix.Eq.Enabled = true;
        Assert.InRange(Render(mix).Max() / flat.Max(), 0.49f, 0.51f);
        mix.Pan.Enabled = true;
        mix.Pan.Balance = 1;
        float[] right = Render(mix);
        Assert.True(right.Where((_, i) => i % 2 == 1).Max() > 0);
        Assert.True(right.Where((_, i) => i % 2 == 0).Max() < 0.001);
        Assert.Equal(flat, Render(null));

        engine.Eq = mix.Eq;
        engine.Pan = mix.Pan;
        Assert.Equal(right, Render(null));
    }

    [Fact]
    public async Task AudioEngine_ExplicitMissingPackDoesNotPlayPreviousPack()
    {
        FakeAudioOutputDeviceFactory factory = new();
        await using AudioEngine engine = new(factory);
        engine.LoadPack(CreateLoadedPack("previous"));

        Assert.False(engine.Preview("normal", "still-loading"));
        Assert.False(engine.TryPlay(new PlaybackRequest
        {
            SoundPackId = "still-loading", SoundGroup = "normal",
            Key = new KeyIdentity("A", "A", KeyCategory.Character)
        }));
        Assert.All(ReadOutput(factory.CreatedDevices.Single().Provider, 64), value => Assert.Equal(0f, value));
        Assert.True(engine.Preview());
        Assert.Contains(ReadOutput(factory.CreatedDevices.Single().Provider, 64), value => value != 0f);
    }

    [Fact]
    public async Task ForegroundRuleSurvivesLibraryDemosAndActivePackChanges()
    {
        FakeAudioOutputDeviceFactory factory = new();
        await using AudioEngine engine = new(factory);
        engine.LoadPack(CreateLoadedPack("default"));
        engine.LoadPack(CreateLoadedPack("bell", tags: ["system"]), makeActive: false);
        var routed = CreateLoadedPack("notepad", [0.45f, -0.45f]);
        await engine.PrepareRulePackAsync(routed.Metadata, _ => routed);
        engine.LoadPack(CreateLoadedPack("new-default"));
        foreach (string id in new[] { "preview-A", "preview-B", "preview-C" })
        {
            engine.LoadPack(CreateLoadedPack(id), makeActive: false);
            Assert.True(engine.TryGetLoadedPack(id, out _));
        }

        Assert.Equal(4, engine.LoadedPackCount);
        Assert.True(engine.TryGetLoadedPack("bell", out _));
        Assert.True(engine.TryGetLoadedPack("new-default", out _));
        Assert.True(engine.TryPlay(new PlaybackRequest
        {
            SoundPackId = "notepad", SoundGroup = "normal",
            Key = new KeyIdentity("A", "A", KeyCategory.Character)
        }));
        Assert.Contains(ReadOutput(factory.CreatedDevices.Single().Provider, 64), sample => sample > 0.15f);

        await engine.PrepareRulePackAsync(null, _ => throw new InvalidOperationException());
        engine.LoadPack(CreateLoadedPack("preview-D"), makeActive: false);
        engine.LoadPack(CreateLoadedPack("preview-E"), makeActive: false);
        Assert.False(engine.TryGetLoadedPack("notepad", out _));
        Assert.True(engine.TryGetLoadedPack("new-default", out _));
    }

    [Fact]
    public async Task ForegroundRuleChangesRejectStaleLoadsAndSharePendingWork()
    {
        await using AudioEngine engine = new(new FakeAudioOutputDeviceFactory());
        engine.LoadPack(CreateLoadedPack("default"));
        var first = CreateLoadedPack("first");
        var second = CreateLoadedPack("second");
        TaskCompletionSource<bool> started = new(TaskCreationOptions.RunContinuationsAsynchronously);
        using ManualResetEventSlim release = new();
        Task delayed = engine.PrepareRulePackAsync(first.Metadata, _ =>
        {
            started.TrySetResult(true);
            if (!release.Wait(TimeSpan.FromSeconds(10))) throw new TimeoutException();
            return first;
        });
        try
        {
            await started.Task.WaitAsync(TimeSpan.FromSeconds(5));
            Assert.Same(delayed, engine.PrepareRulePackAsync(first.Metadata, _ => throw new InvalidOperationException()));
            await engine.PrepareRulePackAsync(second.Metadata, _ => second);
            Assert.True(engine.TryGetLoadedPack(second.Metadata.Id, out var current));
            Assert.Same(second, current);
        }
        finally
        {
            release.Set();
            await delayed;
        }
        Assert.False(engine.TryGetLoadedPack(first.Metadata.Id, out _));
        Assert.True(engine.TryGetLoadedPack(second.Metadata.Id, out _));
    }

    [Fact]
    public async Task ReplacingAnActiveRulePackDiscardsOldSamplesAndKeepsNewRoutePinned()
    {
        await using AudioEngine engine = new(new FakeAudioOutputDeviceFactory()) { MaxCachedPacks = 3 };
        var oldPack = CreateLoadedPack("routed");
        var replacement = CreateLoadedPack("routed", [0.3f, 0.3f]);
        engine.LoadPack(oldPack);
        await engine.PrepareRulePackAsync(oldPack.Metadata, _ => throw new InvalidOperationException());
        engine.InvalidatePack("ROUTED");
        Assert.False(engine.SetActivePack("routed"));
        Assert.False(engine.Preview());
        await engine.PrepareRulePackAsync(replacement.Metadata, _ => replacement);
        engine.LoadPack(CreateLoadedPack("other"));
        engine.LoadPack(CreateLoadedPack("preview-A"), makeActive: false);
        engine.LoadPack(CreateLoadedPack("preview-B"), makeActive: false);
        Assert.True(engine.TryGetLoadedPack("routed", out var loaded));
        Assert.Same(replacement, loaded);
    }

    [Fact]
    public async Task AudioEngine_EvictedPreviewDoesNotImpersonateActivePack()
    {
        FakeAudioOutputDeviceFactory factory = new();
        await using AudioEngine engine = new(factory) { MaxCachedPacks = 1 };
        engine.LoadPack(CreateLoadedPack("old"));
        engine.LoadPack(CreateLoadedPack("new"));

        Assert.False(engine.TryGetLoadedPack("old", out _));
        Assert.False(engine.Preview("normal", "old"));
        Assert.All(ReadOutput(factory.CreatedDevices.Single().Provider, 64), value => Assert.Equal(0f, value));
        Assert.True(engine.Preview("normal", "new"));
    }

    [Fact]
    public async Task AudioEngine_RecentPacksPreviewTheirOwnDecodedAudioAndHaveDifferentOutputs()
    {
        string[] folders = ["BigSoundBank-RaspberryPi", "OpenGameArt-OrbitTypewriter",
            "BigSoundBank-HermesPrecisa305", "Freesound-AppleALPSOrange",
            "Freesound-ApplePro", "Freesound-LeopoldFC660M"];
        SoundPackLoader loader = new();
        LoadedSoundPack[] packs = folders.Select(folder => loader.Load(loader.TryLoadMetadata(
            Path.Combine(FindRepositoryRoot(), "assets", "packs", folder))!)).ToArray();
        FakeAudioOutputDeviceFactory factory = new();
        await using AudioEngine engine = new(factory)
        {
            MaxCachedPacks = 8, MasterVolume = 0.5,
            SampleVariationMode = SampleVariationMode.Consistent, SampleVariationAmount = 0
        };
        foreach (LoadedSoundPack pack in packs) engine.LoadPack(pack);
        int count = packs.Max(pack => pack.Samples["normal"][0].DecodedSamples.Length) + 100;
        HashSet<string> outputHashes = [];

        foreach (LoadedSoundPack pack in packs)
        {
            Assert.True(engine.Preview("normal", pack.Metadata.Id));
            float[] output = ReadOutput(factory.CreatedDevices.Single().Provider, count);
            float gain = (float)(engine.MasterVolume * pack.Metadata.Defaults.Volume);
            float[] expected = pack.Samples["normal"][0].DecodedSamples;
            for (int i = 0; i < expected.Length; i++)
                Assert.Equal(expected[i] * gain, output[i], precision: 6);
            Assert.All(output.Skip(expected.Length), value => Assert.Equal(0f, value));
            byte[] bytes = new byte[output.Length * sizeof(float)];
            Buffer.BlockCopy(output, 0, bytes, 0, bytes.Length);
            Assert.True(outputHashes.Add(Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(bytes))),
                $"{pack.Metadata.Name} produced another pack's preview audio.");
        }

        // Explicit previews must leave the active keyboard pack alone.
        Assert.True(engine.Preview());
        Assert.Equal(packs[^1].Samples["normal"][0].DecodedSamples[0] *
            (float)(engine.MasterVolume * packs[^1].Metadata.Defaults.Volume),
            ReadOutput(factory.CreatedDevices.Single().Provider, count)[0], precision: 6);
    }

    [Fact]
    public async Task AudioEngine_SetActivePack_ReturnsWhetherPackWasPreloaded()
    {
        AudioEngine engine = new(new FakeAudioOutputDeviceFactory());
        LoadedSoundPack pack = new(
            new SoundPackMetadata { Id = "soft-laptop", Name = "Soft Laptop" },
            new Dictionary<string, IReadOnlyList<LoadedSoundSample>>(StringComparer.OrdinalIgnoreCase));

        engine.LoadPack(pack, makeActive: false);

        Assert.True(engine.SetActivePack("soft-laptop"));
        Assert.False(engine.SetActivePack("missing-pack"));
        await engine.DisposeAsync();
    }

    [Fact]
    public async Task AudioEngine_PrunesInactivePacksPastCacheLimit()
    {
        AudioEngine engine = new(new FakeAudioOutputDeviceFactory()) { MaxCachedPacks = 2 };

        engine.LoadPack(CreateLoadedPack("one"), makeActive: true);
        engine.LoadPack(CreateLoadedPack("two"), makeActive: false);
        engine.LoadPack(CreateLoadedPack("three"), makeActive: false);

        Assert.Equal(2, engine.LoadedPackCount);
        Assert.True(engine.TryGetLoadedPack("one", out _));
        Assert.False(engine.TryGetLoadedPack("two", out _));
        Assert.True(engine.TryGetLoadedPack("three", out _));
        await engine.DisposeAsync();
    }

    [Fact]
    public async Task AudioEngine_PruneKeepsSystemPacksLoadedForHotPath()
    {
        AudioEngine engine = new(new FakeAudioOutputDeviceFactory()) { MaxCachedPacks = 2 };

        engine.LoadPack(CreateLoadedPack("system-ding", tags: ["system"]), makeActive: false);
        engine.LoadPack(CreateLoadedPack("one"), makeActive: true);
        engine.LoadPack(CreateLoadedPack("two"), makeActive: false);
        engine.LoadPack(CreateLoadedPack("three"), makeActive: false);

        Assert.True(engine.TryGetLoadedPack("system-ding", out _));
        Assert.Equal(2, engine.LoadedPackCount);
        await engine.DisposeAsync();
    }

    [Fact]
    public async Task AudioEngine_TryPlay_RecreatesOutputAfterUnexpectedStop()
    {
        FakeAudioOutputDeviceFactory factory = new();
        AudioEngine engine = new(factory);
        engine.LoadPack(CreateLoadedPack("device-test"));
        FakeAudioOutputDevice firstOutput = factory.CreatedDevices.Single();
        firstOutput.MarkStopped();

        bool played = engine.TryPlay(new PlaybackRequest
        {
            Key = new KeyIdentity("A", "A", KeyCategory.Character),
            SoundGroup = "normal",
            SoundPackId = "device-test"
        });

        Assert.True(played);
        Assert.Equal(2, factory.CreatedDevices.Count);
        Assert.Equal(PlaybackState.Playing, factory.CreatedDevices[^1].PlaybackState);
        await engine.DisposeAsync();
    }

    [Fact]
    public void LimiterSampleProvider_ClampsSamplesToThreshold()
    {
        ArraySampleProvider source = new([-2.0f, -0.25f, 0.25f, 2.0f]);
        LimiterSampleProvider limiter = new(source, threshold: 0.75f);
        float[] buffer = new float[4];

        int read = limiter.Read(buffer, 0, buffer.Length);

        Assert.Equal(4, read);
        Assert.Equal(-0.75f, buffer[0], precision: 5);
        Assert.Equal(-0.25f, buffer[1], precision: 5);
        Assert.Equal(0.25f, buffer[2], precision: 5);
        Assert.Equal(0.75f, buffer[3], precision: 5);
    }

    [Fact]
    public void SoftLimiterSampleProvider_ProtectsOutputBusFromSummedPeaks()
    {
        ArraySampleProvider source = new([-2.0f, -1.0f, -0.25f, 0.25f, 1.0f, 2.0f]);
        SoftLimiterSampleProvider limiter = new(source, ceiling: 0.92f);
        float[] buffer = new float[6];

        int read = limiter.Read(buffer, 0, buffer.Length);

        Assert.Equal(6, read);
        Assert.All(buffer, sample => Assert.InRange(sample, -0.92f, 0.92f));
        Assert.True(Math.Abs(buffer[0]) > Math.Abs(buffer[1]));
        Assert.True(Math.Abs(buffer[1]) > Math.Abs(buffer[2]));
        Assert.Equal(0.25f, buffer[3], precision: 5);
    }

    [Fact]
    public void StereoOutputMeterSampleProvider_ReportsChannelPeaksFromReadSamples()
    {
        ArraySampleProvider source = new([0.1f, -0.5f, -0.7f, 0.2f], channels: 2);
        StereoOutputMeterSampleProvider meter = new(source);
        float[] buffer = new float[4];

        int read = meter.Read(buffer, 0, buffer.Length);

        Assert.Equal(4, read);
        Assert.Equal(0.7f, meter.Level.Left, precision: 5);
        Assert.Equal(0.5f, meter.Level.Right, precision: 5);
        Assert.Equal(buffer, [0.1f, -0.5f, -0.7f, 0.2f]);
    }

    [Fact]
    public void StereoOutputMeterSampleProvider_DropsToSilenceWhenReadContainsNoSamples()
    {
        ArraySampleProvider source = new([0.1f, -0.5f], channels: 2);
        StereoOutputMeterSampleProvider meter = new(source);
        float[] buffer = new float[2];

        Assert.Equal(2, meter.Read(buffer, 0, buffer.Length));
        Assert.Equal(0, meter.Read(buffer, 0, buffer.Length));

        Assert.Equal(0.0f, meter.Level.Left);
        Assert.Equal(0.0f, meter.Level.Right);
    }

    [Fact]
    public void OutputPeakHoldsSeparateStereoAttacksThroughSilenceUntilConsumed()
    {
        ArraySampleProvider source = new([-0.8f, 0.1f, 0.2f, -0.7f, 0, 0, 0.1f, 0.3f], channels: 2);
        StereoOutputMeterSampleProvider meter = new(source);
        float[] buffer = new float[4];

        Assert.Equal(default, meter.TakeOutputPeak());
        for (int i = 0; i < 3; i++) Assert.Equal(2, meter.Read(buffer, 1, 2));
        Assert.Equal(default, meter.Level);
        Assert.Equal(new StereoOutputLevel(0.8f, 0.7f), meter.TakeOutputPeak());
        Assert.Equal(default, meter.TakeOutputPeak());

        Assert.Equal(2, meter.Read(buffer, 1, 2));
        var next = new StereoOutputLevel(0.1f, 0.3f);
        Assert.Equal(next, meter.TakeOutputPeak());
        Assert.Equal(next, meter.Level);
        Assert.Equal(default, meter.TakeOutputPeak());
    }

    [Fact]
    public void OutputPeakMirrorsMonoAndSurvivesEndOfStream()
    {
        StereoOutputMeterSampleProvider meter = new(new ArraySampleProvider([-0.6f, 0.1f], channels: 1));
        float[] buffer = new float[2];
        Assert.Equal(2, meter.Read(buffer, 0, buffer.Length));
        Assert.Equal(0, meter.Read(buffer, 0, buffer.Length));
        Assert.Equal(default, meter.Level);
        Assert.Equal(new StereoOutputLevel(0.6f, 0.6f), meter.TakeOutputPeak());
        Assert.Equal(default, meter.TakeOutputPeak());
    }

    [Fact]
    public async Task AudioEngineExposesTheTransientEvenIfTheLastOutputBufferWasSilent()
    {
        FakeAudioOutputDeviceFactory factory = new();
        await using AudioEngine engine = new(factory) { SampleVariationMode = SampleVariationMode.Consistent };
        engine.LoadPack(CreateLoadedPack("brief", [-0.8f, 0.4f]));
        var output = factory.CreatedDevices.Single().Provider;
        Assert.True(engine.Preview());
        ReadOutput(output, 64);
        var transient = engine.OutputLevel;
        Assert.True(transient.Left > transient.Right && transient.Right > 0);
        ReadOutput(output, 64);
        Assert.Equal(default, engine.OutputLevel);
        Assert.Equal(transient, engine.TakeOutputPeak());
        Assert.Equal(default, engine.TakeOutputPeak());
    }

    [Fact]
    public void MeterReadsAndPollsAllocateNoManagedMemoryAfterWarmup()
    {
        StereoOutputMeterSampleProvider meter = new(new ArraySampleProvider(
            Enumerable.Repeat(0.25f, 2050).ToArray(), channels: 2));
        float[] buffer = new float[2];
        meter.Read(buffer, 0, 2);
        meter.TakeOutputPeak();

        long before = GC.GetAllocatedBytesForCurrentThread();
        for (int i = 0; i < 1024; i++)
        {
            meter.Read(buffer, 0, 2);
            meter.TakeOutputPeak();
        }
        long allocated = GC.GetAllocatedBytesForCurrentThread() - before;
        Assert.Equal(0L, allocated);
    }

    [Fact]
    public void MultiBandEqSampleProvider_ProcessesSamplesWithoutChangingReadCount()
    {
        ArraySampleProvider source = new(CreateSineWave(512));
        EqSettings settings = new()
        {
            Enabled = true,
            BassGainDb = 3,
            MidGainDb = -2,
            TrebleGainDb = 4
        };
        MultiBandEqSampleProvider eq = new(source, settings);
        float[] buffer = new float[512];

        int read = eq.Read(buffer, 0, buffer.Length);

        Assert.Equal(512, read);
        Assert.Contains(buffer, sample => Math.Abs(sample) > 0.0001f);
        Assert.All(buffer, sample => Assert.False(float.IsNaN(sample)));
    }

    [Fact]
    public void PitchVariationSampleProvider_SpeedsUpPlaybackWhenFactorIsAboveOne()
    {
        ArraySampleProvider source = new(CreateRamp(100));
        PitchVariationSampleProvider pitch = new(source, speedFactor: 2.0);
        float[] buffer = new float[100];

        int read = pitch.Read(buffer, 0, buffer.Length);

        Assert.InRange(read, 49, 51);
        Assert.Equal(0.0f, buffer[0], precision: 5);
        Assert.Equal(2.0f, buffer[1], precision: 5);
        Assert.Equal(4.0f, buffer[2], precision: 5);
    }

    [Fact]
    public void PitchVariationSampleProvider_SlowsPlaybackWhenFactorIsBelowOne()
    {
        ArraySampleProvider source = new(CreateRamp(10));
        PitchVariationSampleProvider pitch = new(source, speedFactor: 0.5);
        float[] buffer = new float[20];

        int read = pitch.Read(buffer, 0, buffer.Length);

        Assert.Equal(20, read);
        Assert.Equal(0.0f, buffer[0], precision: 5);
        Assert.Equal(0.5f, buffer[1], precision: 5);
        Assert.Equal(1.0f, buffer[2], precision: 5);
    }

    [Fact]
    public void PitchVariationSampleProvider_ReadsLoadedSampleWithoutSourceCopy()
    {
        WaveFormat format = WaveFormat.CreateIeeeFloatWaveFormat(44100, 2);
        LoadedSoundSample sample = new(
            "normal/key.wav",
            SoundSampleFormat.Wav,
            [],
            [0f, 0f, 2f, 2f, 4f, 4f],
            format);
        PitchVariationSampleProvider pitch = new(sample, speedFactor: 0.5);
        float[] buffer = new float[12];

        int read = pitch.Read(buffer, 0, buffer.Length);

        Assert.Equal(12, read);
        Assert.Equal([0f, 0f, 1f, 1f, 2f, 2f], buffer.Take(6).ToArray());
    }

    [Fact]
    public async Task AudioEngine_TryPlay_DoesNotMutateLiveEqOrPanSettings()
    {
        AudioEngine engine = new(new FakeAudioOutputDeviceFactory());
        EqSettings eq = new()
        {
            Enabled = true,
            BassGainDb = 3,
            MidGainDb = 0,
            TrebleGainDb = -2
        };
        PanSettings pan = new()
        {
            Enabled = true,
            Strength = 2.0
        };
        engine.Eq = eq;
        engine.Pan = pan;
        engine.LoadPack(CreateLoadedPack("snapshot-test"));

        bool played = engine.TryPlay(new PlaybackRequest
        {
            Key = new KeyIdentity("A", "A", KeyCategory.Character),
            SoundGroup = "normal"
        });

        Assert.True(played);
        Assert.Empty(eq.BandGainsDb);
        Assert.Equal(2.0, pan.Strength);
        await engine.DisposeAsync();
    }

    [Fact]
    public async Task AudioEngine_TryPlay_AppliesEqToNormalPlaybackOutput()
    {
        LoadedSoundPack pack = CreateLoadedPack("eq-routing", CreateSineWave(1024));
        FakeAudioOutputDeviceFactory flatFactory = new();
        AudioEngine flatEngine = new(flatFactory) { MasterVolume = 1.0 };
        flatEngine.LoadPack(pack);
        FakeAudioOutputDeviceFactory eqFactory = new();
        AudioEngine eqEngine = new(eqFactory) { MasterVolume = 1.0 };
        EqSettings eq = new();
        eq.SetPreset("Crisp", [-2, -1, 0, 0, 1, 2, 4, 5, 4, 3]);
        eqEngine.Eq = eq;
        eqEngine.LoadPack(pack);

        PlaybackRequest request = new()
        {
            Key = new KeyIdentity("A", "A", KeyCategory.Character),
            SoundGroup = "normal"
        };

        Assert.True(flatEngine.TryPlay(request));
        Assert.True(eqEngine.TryPlay(request));
        float[] flatOutput = ReadOutput(flatFactory.CreatedDevices.Single().Provider, 1024);
        float[] eqOutput = ReadOutput(eqFactory.CreatedDevices.Single().Provider, 1024);

        Assert.True(eqEngine.OutputLevel.Left > 0.0f);
        Assert.True(eqEngine.OutputLevel.Right > 0.0f);
        Assert.Contains(
            eqOutput.Zip(flatOutput, (processed, flat) => Math.Abs(processed - flat)),
            delta => delta > 0.0001f);
        await flatEngine.DisposeAsync();
        await eqEngine.DisposeAsync();
    }

    [Fact]
    public async Task AudioEngine_TryPlay_ThrottlesRepeatedOverlaySounds()
    {
        AudioEngine engine = new(new FakeAudioOutputDeviceFactory());
        engine.LoadPack(CreateLoadedPack("overlay-test"));

        PlaybackRequest request = new()
        {
            Key = new KeyIdentity("Enter", "Enter", KeyCategory.Special),
            SoundGroup = "normal",
            SoundPackId = "overlay-test",
            MinimumPlaybackInterval = TimeSpan.FromMilliseconds(150),
            ThrottleKey = "enter-ding"
        };

        Assert.True(engine.TryPlay(request));
        Assert.False(engine.TryPlay(request));
        Assert.True(engine.TryPlay(new PlaybackRequest
        {
            Key = new KeyIdentity("Space", "Space", KeyCategory.Special),
            SoundGroup = "normal",
            SoundPackId = "overlay-test",
            MinimumPlaybackInterval = TimeSpan.FromMilliseconds(150),
            ThrottleKey = "space-ding"
        }));

        await engine.DisposeAsync();
    }

    [Fact]
    public async Task AudioEngine_ConsistentSampleVariation_ReusesTightSamplePool()
    {
        FakeAudioOutputDeviceFactory factory = new();
        AudioEngine engine = new(factory)
        {
            MasterVolume = 1.0,
            SampleVariationMode = SampleVariationMode.Consistent,
            SampleVariationAmount = 0.0
        };
        engine.LoadPack(CreateLoadedPackWithSamples("variation-tight", [[0.1f, 0.1f], [0.4f, 0.4f], [0.8f, 0.8f]]));

        PlaybackRequest request = new()
        {
            Key = new KeyIdentity("A", "A", KeyCategory.Character),
            SoundGroup = "normal"
        };

        Assert.True(engine.TryPlay(request));
        float[] first = ReadOutput(factory.CreatedDevices.Single().Provider, 2);
        Assert.True(engine.TryPlay(request));
        float[] second = ReadOutput(factory.CreatedDevices.Single().Provider, 2);

        Assert.Equal(first, second);
        await engine.DisposeAsync();
    }

    [Fact]
    public async Task AudioEngine_NaturalSampleVariation_RepeatedKeyIsNeverMachineIdentical()
    {
        FakeAudioOutputDeviceFactory factory = new();
        AudioEngine engine = new(factory)
        {
            MasterVolume = 1.0,
            SampleVariationMode = SampleVariationMode.Natural,
            SampleVariationAmount = 1.0
        };
        engine.LoadPack(CreateLoadedPackWithSamples("variation-natural", [[0.1f, 0.1f], [0.4f, 0.4f], [0.8f, 0.8f]]));

        PlaybackRequest request = new()
        {
            Key = new KeyIdentity("A", "A", KeyCategory.Character),
            SoundGroup = "normal"
        };

        Assert.True(engine.TryPlay(request));
        float[] first = ReadOutput(factory.CreatedDevices.Single().Provider, 2);
        Assert.True(engine.TryPlay(request));
        float[] second = ReadOutput(factory.CreatedDevices.Single().Provider, 2);

        Assert.NotEqual(first, second);
        await engine.DisposeAsync();
    }

    [Fact]
    public async Task AudioEngine_PackSampleSelectionUsesFullGroupDespiteTightKeyboardVariation()
    {
        FakeAudioOutputDeviceFactory factory = new();
        await using AudioEngine engine = new(factory)
        {
            MasterVolume = 1.0,
            SampleVariationMode = SampleVariationMode.Consistent,
            SampleVariationAmount = 0.0
        };
        // A nonrandom fixture makes full-group selection deterministic. The bell
        // pack enables randomization, which uses the same unrestricted group.
        engine.LoadPack(CreateLoadedPackWithSamples("bell-full-group",
            [[0.1f, 0.1f], [0.4f, 0.4f], [0.8f, 0.8f]], randomize: false));
        PlaybackRequest request = new()
        {
            Key = new KeyIdentity("Enter", "Enter", KeyCategory.Special),
            SoundGroup = "normal",
            BypassSoundShaping = true,
            UsePackSampleSelection = true
        };

        List<float> output = [];
        for (int i = 0; i < 4; i++)
        {
            Assert.True(engine.TryPlay(request));
            output.Add(ReadOutput(factory.CreatedDevices.Single().Provider, 2)[0]);
        }

        Assert.Equal(3, output.Take(3).Distinct().Count());
        Assert.Equal(output[0], output[3]);
    }

    [Theory]
    [InlineData(SampleVariationMode.Consistent, 1.0)]
    [InlineData(SampleVariationMode.Natural, 0.0)]
    public async Task AudioEngine_EachKeyKeepsItsOwnSampleAndKeysSpreadAcrossThePack(SampleVariationMode mode, double amount)
    {
        await using AudioEngine engine = new(new FakeAudioOutputDeviceFactory())
        {
            SampleVariationMode = mode,
            SampleVariationAmount = amount
        };
        LoadedSoundPack pack = CreateLoadedPackWithSamples(
            "per-key",
            [[0.1f, 0.1f], [0.2f, 0.2f], [0.3f, 0.3f], [0.4f, 0.4f], [0.5f, 0.5f], [0.6f, 0.6f], [0.7f, 0.7f], [0.8f, 0.8f]],
            randomize: true);
        IReadOnlyList<LoadedSoundSample> samples = pack.Samples["normal"];
        string[] keys = Enumerable.Range('A', 26).Select(c => ((char)c).ToString()).ToArray();

        Dictionary<string, string> first = keys.ToDictionary(k => k, k => InvokeSelectSample(engine, pack.Metadata, "normal", samples, k).RelativePath);
        Dictionary<string, string> again = keys.Reverse().ToDictionary(k => k, k => InvokeSelectSample(engine, pack.Metadata, "normal", samples, k).RelativePath);

        Assert.All(keys, k => Assert.Equal(first[k], again[k]));
        Assert.True(first.Values.Distinct().Count() >= 6, "Keys should spread across most of the pack.");
    }

    [Fact]
    public async Task AudioEngine_NaturalVariation_KeepsStrokeLoudnessWithinOneAndAQuarterDb()
    {
        FakeAudioOutputDeviceFactory factory = new();
        await using AudioEngine engine = new(factory)
        {
            MasterVolume = 0.5,
            SampleVariationMode = SampleVariationMode.Natural,
            SampleVariationAmount = 1.0
        };
        LoadedSoundPack pack = CreateLoadedPackWithSamples("dynamics", [Enumerable.Repeat(0.4f, 400).ToArray()]);
        engine.LoadPack(pack);
        PlaybackRequest request = new() { Key = new KeyIdentity("A", "A", KeyCategory.Character), SoundGroup = "normal" };
        float reference = 0.4f * (float)(engine.MasterVolume * pack.Metadata.Defaults.Volume);

        HashSet<float> levels = [];
        for (int i = 0; i < 40; i++)
        {
            Assert.True(engine.TryPlay(request));
            // Read past the end of the stroke so the next one does not overlap it in the mixer.
            float level = ReadOutput(factory.CreatedDevices.Single().Provider, 1000).Take(20).Max(Math.Abs);
            double db = 20 * Math.Log10(level / reference);
            Assert.InRange(db, -1.26, 1.26);
            levels.Add(MathF.Round(level, 4));
        }

        Assert.True(levels.Count > 10, "Strokes should vary in loudness.");
    }

    [Fact]
    public async Task AudioEngine_NaturalVariation_TypingHasNoRepeatingCycle()
    {
        await using AudioEngine engine = new(new FakeAudioOutputDeviceFactory())
        {
            SampleVariationMode = SampleVariationMode.Natural,
            SampleVariationAmount = 0.0
        };
        LoadedSoundPack pack = CreateLoadedPackWithSamples(
            "no-cycle",
            [[0.1f, 0.1f], [0.2f, 0.2f], [0.3f, 0.3f], [0.4f, 0.4f], [0.5f, 0.5f], [0.6f, 0.6f]]);
        IReadOnlyList<LoadedSoundSample> samples = pack.Samples["normal"];

        // The old picker rotated through a fixed pool, so any text produced the same period.
        // Per-key selection follows the text instead: a repeated letter repeats its own sound.
        string[] typed = "THEQUICKBROWNFOX".Select(c => InvokeSelectSample(engine, pack.Metadata, "normal", samples, c.ToString()).RelativePath).ToArray();
        for (int period = 1; period <= samples.Count; period++)
        {
            Assert.False(Enumerable.Range(period, typed.Length - period).All(i => typed[i] == typed[i - period]),
                $"Selection repeats every {period} keystrokes.");
        }
    }

    [Fact]
    public async Task AudioEngine_LegacySampleVariation_UsesPreviousFullGroupSelection()
    {
        AudioEngine engine = new(new FakeAudioOutputDeviceFactory())
        {
            SampleVariationMode = SampleVariationMode.Legacy,
            SampleVariationAmount = 0.0
        };
        LoadedSoundPack pack = CreateLoadedPackWithSamples(
            "variation-legacy",
            [[0.1f, 0.1f], [0.4f, 0.4f], [0.8f, 0.8f]],
            randomize: false);
        IReadOnlyList<LoadedSoundSample> samples = pack.Samples["normal"];

        LoadedSoundSample first = InvokeSelectSample(engine, pack.Metadata, "normal", samples);
        LoadedSoundSample second = InvokeSelectSample(engine, pack.Metadata, "normal", samples);
        LoadedSoundSample third = InvokeSelectSample(engine, pack.Metadata, "normal", samples);
        LoadedSoundSample fourth = InvokeSelectSample(engine, pack.Metadata, "normal", samples);

        Assert.Equal("normal/key-0.wav", first.RelativePath);
        Assert.Equal("normal/key-1.wav", second.RelativePath);
        Assert.Equal("normal/key-2.wav", third.RelativePath);
        Assert.Equal("normal/key-0.wav", fourth.RelativePath);
        await engine.DisposeAsync();
    }

    [Fact]
    public async Task AudioEngine_BuiltInMultiSampleGroups_UseDifferentSamplesWithVariation()
    {
        string packsRoot = Path.Combine(FindRepositoryRoot(), "assets", "packs");
        SoundPackLoader loader = new();
        AudioEngine engine = new(new FakeAudioOutputDeviceFactory())
        {
            SampleVariationMode = SampleVariationMode.Natural,
            SampleVariationAmount = 1.0
        };

        IReadOnlyList<SoundPackMetadata> metadata = loader.DiscoverPacks(packsRoot);
        List<string> multiSampleGroups = [];

        foreach (SoundPackMetadata packMetadata in metadata)
        {
            LoadedSoundPack pack = loader.Load(packMetadata);
            foreach ((string group, IReadOnlyList<LoadedSoundSample> samples) in pack.Samples)
            {
                if (samples.Count <= 1)
                {
                    continue;
                }

                multiSampleGroups.Add($"{packMetadata.Id}:{group}");
                int distinct = Enumerable.Range('A', 26)
                    .Select(c => InvokeSelectSample(engine, packMetadata, group, samples, ((char)c).ToString()).RelativePath)
                    .Distinct()
                    .Count();

                Assert.True(distinct > 1, $"{packMetadata.Id}:{group} gives every key the same sample.");
            }
        }

        Assert.NotEmpty(multiSampleGroups);
        await engine.DisposeAsync();
    }

    [Theory]
    [InlineData(SampleVariationMode.Legacy)]
    [InlineData(SampleVariationMode.Consistent)]
    [InlineData(SampleVariationMode.Natural)]
    [InlineData(SampleVariationMode.Random)]
    public async Task AudioEngine_BuiltInMultiSampleGroups_SelectValidSamplesForEveryVariationMode(SampleVariationMode mode)
    {
        string packsRoot = Path.Combine(FindRepositoryRoot(), "assets", "packs");
        SoundPackLoader loader = new();
        AudioEngine engine = new(new FakeAudioOutputDeviceFactory())
        {
            SampleVariationMode = mode,
            SampleVariationAmount = 0.6
        };

        IReadOnlyList<SoundPackMetadata> metadata = loader.DiscoverPacks(packsRoot);
        List<string> multiSampleGroups = [];

        foreach (SoundPackMetadata packMetadata in metadata)
        {
            LoadedSoundPack pack = loader.Load(packMetadata);
            foreach ((string group, IReadOnlyList<LoadedSoundSample> samples) in pack.Samples)
            {
                if (samples.Count <= 1)
                {
                    continue;
                }

                multiSampleGroups.Add($"{packMetadata.Id}:{group}");
                LoadedSoundSample selected = InvokeSelectSample(engine, packMetadata, group, samples);

                Assert.Contains(samples, sample => sample.RelativePath == selected.RelativePath);
            }
        }

        Assert.NotEmpty(multiSampleGroups);
        await engine.DisposeAsync();
    }

    [Fact]
    public void MultiBandEqSampleProvider_ProcessesTenBandsWithoutChangingReadCount()
    {
        ArraySampleProvider source = new(CreateSineWave(512));
        EqSettings settings = new()
        {
            Enabled = true
        };
        settings.SetPreset("Test", [3, 2, 1, 0, -1, -2, 2, 3, 1, -1]);
        MultiBandEqSampleProvider eq = new(source, settings);
        float[] buffer = new float[512];

        int read = eq.Read(buffer, 0, buffer.Length);

        Assert.Equal(512, read);
        Assert.Contains(buffer, sample => Math.Abs(sample) > 0.0001f);
        Assert.All(buffer, sample => Assert.False(float.IsNaN(sample)));
    }

    [Fact]
    public void MultiBandEqSampleProvider_ChangesSamplesWhenEqIsEnabled()
    {
        float[] input = CreateSineWave(512);
        ArraySampleProvider source = new(input);
        EqSettings settings = new();
        settings.SetPreset("Crisp", [-2, -1, 0, 0, 1, 2, 4, 5, 4, 3]);
        MultiBandEqSampleProvider eq = new(source, settings);
        float[] output = new float[input.Length];

        int read = eq.Read(output, 0, output.Length);

        Assert.Equal(input.Length, read);
        Assert.Contains(
            output.Zip(input, (processed, original) => Math.Abs(processed - original)),
            delta => delta > 0.0001f);
    }

    [Fact]
    public void StereoPanSampleProvider_PansTowardRightChannel()
    {
        ArraySampleProvider source = new([1f, 1f], channels: 2);
        StereoPanSampleProvider pan = new(source, pan: 1.0);
        float[] buffer = new float[2];

        int read = pan.Read(buffer, 0, buffer.Length);

        Assert.Equal(2, read);
        Assert.True(buffer[0] < 0.01f);
        Assert.True(buffer[1] > 0.99f);
    }

    [Fact]
    public void WaveformPeakBuilder_NormalizesBuckets()
    {
        float[] samples = [0.1f, -0.1f, 0.4f, -0.2f, 0.8f, -0.1f, 0.2f, -0.2f];

        IReadOnlyList<double> peaks = WaveformPeakBuilder.BuildPeaks(samples, channels: 2, bucketCount: 4);

        Assert.Equal(4, peaks.Count);
        Assert.Equal(1.0, peaks.Max(), precision: 5);
        Assert.All(peaks, peak => Assert.InRange(peak, 0.0, 1.0));
    }

    [Fact]
    public void AudioSampleTrimmer_RemovesLeadingSilentFrames()
    {
        float[] samples =
        [
            0f, 0f,
            0.0001f, -0.0001f,
            0.08f, -0.07f,
            0.04f, -0.03f
        ];

        float[] trimmed = AudioSampleTrimmer.TrimLeadingSilence(samples, channels: 2, threshold: 0.001f);

        Assert.Equal([0.08f, -0.07f, 0.04f, -0.03f], trimmed);
    }

    [Fact]
    public void AudioSampleTrimmer_RemovesTrailingQuietFrames()
    {
        float[] samples =
        [
            0f, 0f,
            0.08f, -0.07f,
            0.04f, -0.03f,
            0.0001f, -0.0001f
        ];

        float[] trimmed = AudioSampleTrimmer.TrimSilence(samples, channels: 2, leadingThreshold: 0.001f, trailingThreshold: 0.001f);

        Assert.Equal([0.08f, -0.07f, 0.04f, -0.03f], trimmed);
    }

    [Fact]
    public void AudioSampleTrimmer_DropsQuietRoomNoiseBeforeAttackButKeepsPreRoll()
    {
        float[] samples = [.. Enumerable.Repeat(0.01f, 2000), .. Enumerable.Repeat(0.8f, 100)];

        float[] trimmed = AudioSampleTrimmer.TrimQuietLeadIn(samples, channels: 1, relativeThreshold: 0.03f, preRollFrames: 44);

        Assert.Equal(144, trimmed.Length);
        Assert.Equal(0.8f, trimmed[44]);
    }

    [Fact]
    public void AudioSampleTrimmer_KeepsAudibleTactileBumpBeforeAttack()
    {
        float[] samples = [.. Enumerable.Repeat(0.1f, 500), .. Enumerable.Repeat(0.8f, 100)];

        float[] trimmed = AudioSampleTrimmer.TrimQuietLeadIn(samples, channels: 1);

        Assert.Equal(samples.Length, trimmed.Length);
    }

    [Fact]
    public void AudioSampleTrimmer_EdgeFadesRemoveStepsAtStartAndEnd()
    {
        float[] samples = Enumerable.Repeat(0.5f, 4000).ToArray();

        AudioSampleTrimmer.ApplyEdgeFades(samples, channels: 2);

        Assert.True(samples[0] < 0.02f && samples[1] < 0.02f);
        Assert.Equal(0f, samples[^1]);
        Assert.Equal(0.5f, samples[2000]);
    }

    [Fact]
    public void LoadedSoundSampleProvider_StartsEachPlaybackFromBeginning()
    {
        WaveFormat format = WaveFormat.CreateIeeeFloatWaveFormat(44100, 2);
        LoadedSoundSample sample = new(
            "normal/key.wav",
            SoundSampleFormat.Wav,
            [1, 2, 3],
            [0.2f, -0.2f, 0.4f, -0.4f],
            format);

        LoadedSoundSampleProvider first = new(sample);
        LoadedSoundSampleProvider second = new(sample);
        float[] firstBuffer = new float[2];
        float[] secondBuffer = new float[2];

        int firstRead = first.Read(firstBuffer, 0, firstBuffer.Length);
        int secondRead = second.Read(secondBuffer, 0, secondBuffer.Length);

        Assert.Equal(2, firstRead);
        Assert.Equal(2, secondRead);
        Assert.Equal(firstBuffer, secondBuffer);
    }

    [Fact]
    public async Task HoverPreviewRejectsMissingPackAndCancellationReleasesVoice()
    {
        FakeAudioOutputDeviceFactory factory = new();
        await using AudioEngine engine = new(factory);
        engine.LoadPack(CreateLoadedPack("active", CreateSineWave(20000)));
        using CancellationTokenSource token = new();
        PlaybackRequest Request(string id) => new()
        {
            SoundPackId = id, SoundGroup = "normal", PreviewCancellation = token.Token,
            Key = new KeyIdentity("Preview", "Preview", KeyCategory.Special)
        };
        Assert.False(engine.TryPlay(Request("missing")));
        Assert.True(engine.TryPlay(Request("active")));
        token.Cancel();
        Assert.False(engine.TryPlay(Request("active")));
        ReadOutput(factory.CreatedDevices.Single().Provider, 4000);
        Assert.Equal(0, engine.ActiveVoiceCount);
    }

    private static float[] CreateSineWave(int count)
    {
        float[] samples = new float[count];
        for (int i = 0; i < count; i++)
        {
            samples[i] = (float)Math.Sin(i * 0.05) * 0.4f;
        }

        return samples;
    }

    private static float[] CreateRamp(int count)
    {
        float[] samples = new float[count];
        for (int i = 0; i < count; i++)
        {
            samples[i] = i;
        }

        return samples;
    }

    [Fact]
    public async Task AudioEngine_SwitchingToConsistentImmediatelyPinsEachKey()
    {
        await using AudioEngine engine = new(new FakeAudioOutputDeviceFactory())
        {
            SampleVariationMode = SampleVariationMode.Random,
            SampleVariationAmount = 1
        };
        LoadedSoundPack pack = CreateLoadedPackWithSamples("pool", [[.1f, .1f], [.2f, .2f], [.3f, .3f], [.4f, .4f]]);
        var samples = pack.Samples["normal"];
        InvokeSelectSample(engine, pack.Metadata, "normal", samples);
        InvokeSelectSample(engine, pack.Metadata, "normal", samples);
        engine.SampleVariationMode = SampleVariationMode.Consistent;
        LoadedSoundSample pinned = InvokeSelectSample(engine, pack.Metadata, "normal", samples);
        Assert.All(Enumerable.Range(0, 10), _ => Assert.Same(pinned, InvokeSelectSample(engine, pack.Metadata, "normal", samples)));
    }

    [Fact]
    public async Task AudioEngine_OverlayBypassesEqTrimAndPackPitch()
    {
        FakeAudioOutputDeviceFactory flat = new();
        FakeAudioOutputDeviceFactory shaped = new();
        await using AudioEngine flatEngine = new(flat);
        await using AudioEngine shapedEngine = new(shaped)
        {
            Eq = new EqSettings { Enabled = true, BandGainsDb = Enumerable.Repeat(12.0, 10).ToList() }
        };
        LoadedSoundPack pack = CreateLoadedPack("overlay", CreateSineWave(1024));
        pack.Metadata.Defaults.PitchVariation = .12;
        flatEngine.LoadPack(pack);
        shapedEngine.LoadPack(pack);
        PlaybackRequest request = new() { BypassSoundShaping = true, SoundGroup = "normal", Key = new KeyIdentity("Enter", "Enter", KeyCategory.Special) };
        Assert.True(flatEngine.TryPlay(request));
        Assert.True(shapedEngine.TryPlay(request));
        Assert.Equal(ReadOutput(flat.CreatedDevices.Single().Provider, 1024),
                     ReadOutput(shaped.CreatedDevices.Single().Provider, 1024));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task AudioEngine_FailedOutputStartupDisposesDeviceAndStaysUsable(bool failInit)
    {
        FailingOutput device = new(failInit);
        AudioEngine engine = new(new SingleOutputFactory(device));

        Assert.Equal(1, device.DisposeCount);
        Assert.False(engine.IsOutputAvailable);
        Assert.NotNull(engine.LastOutputError);
        await engine.DisposeAsync();
    }

    [Fact]
    public async Task AudioEngine_RecoversWhenOutputDeviceAppearsAfterStartup()
    {
        FlakyOutputFactory factory = new(failuresBeforeSuccess: 1);
        AudioEngine engine = new(factory) { OutputRetryInterval = TimeSpan.Zero };
        engine.LoadPack(CreateLoadedPack("late-device"));
        Assert.False(engine.IsOutputAvailable);

        Assert.True(engine.TryPlay(new PlaybackRequest { SoundGroup = "normal", Key = new KeyIdentity("A", "A", KeyCategory.Character) }));
        Assert.True(engine.IsOutputAvailable);
        Assert.Null(engine.LastOutputError);
        Assert.Equal(2, factory.CreateCount);
        await engine.DisposeAsync();
    }

    [Fact]
    public async Task AudioEngine_BacksOffDeviceRetriesInsteadOfRetryingEveryKeystroke()
    {
        FlakyOutputFactory factory = new(failuresBeforeSuccess: int.MaxValue);
        AudioEngine engine = new(factory) { OutputRetryInterval = TimeSpan.FromMinutes(5) };
        engine.LoadPack(CreateLoadedPack("no-device"));
        PlaybackRequest request = new() { SoundGroup = "normal", Key = new KeyIdentity("A", "A", KeyCategory.Character) };

        for (int i = 0; i < 25; i++)
        {
            Assert.False(engine.TryPlay(request));
        }

        Assert.Equal(1, factory.CreateCount);
        await engine.DisposeAsync();
    }

    private sealed class FlakyOutputFactory(int failuresBeforeSuccess) : IAudioOutputDeviceFactory
    {
        public int CreateCount { get; private set; }

        public IAudioOutputDevice Create()
        {
            CreateCount++;
            return CreateCount <= failuresBeforeSuccess ? new FailingOutput(failInit: true) : new FakeAudioOutputDevice();
        }
    }

    [Fact]
    public async Task AudioEngine_DisposalIsIdempotent()
    {
        FakeAudioOutputDeviceFactory factory = new();
        AudioEngine engine = new(factory);
        await engine.DisposeAsync();
        await engine.DisposeAsync();
        Assert.Equal(1, factory.CreatedDevices.Single().DisposeCount);
        Assert.False(engine.TryPlay(new PlaybackRequest { SoundGroup = "normal", Key = new KeyIdentity("A", "A", KeyCategory.Character) }));
    }

    private sealed class SingleOutputFactory(IAudioOutputDevice device) : IAudioOutputDeviceFactory
    {
        public IAudioOutputDevice Create() => device;
    }

    private sealed class FailingOutput(bool failInit) : IAudioOutputDevice
    {
        public int DisposeCount { get; private set; }
        public PlaybackState PlaybackState => PlaybackState.Stopped;
        public void Init(ISampleProvider provider) { if (failInit) throw new InvalidOperationException(); }
        public void Play() => throw new InvalidOperationException();
        public void Stop() { }
        public void Dispose() => DisposeCount++;
    }

    private static float[] ReadOutput(ISampleProvider provider, int count)
    {
        float[] buffer = new float[count];
        int read = provider.Read(buffer, 0, buffer.Length);
        Assert.Equal(count, read);
        return buffer;
    }

    private static LoadedSoundPack CreateLoadedPack(string id, IReadOnlyList<string>? tags = null)
    {
        return CreateLoadedPack(id, [0.1f, -0.1f], tags);
    }

    private static LoadedSoundPack CreateLoadedPack(string id, float[] decodedSamples, IReadOnlyList<string>? tags = null)
    {
        WaveFormat format = WaveFormat.CreateIeeeFloatWaveFormat(44100, 2);
        LoadedSoundSample sample = new(
            "normal/key.wav",
            SoundSampleFormat.Wav,
            [],
            decodedSamples,
            format);

        return new LoadedSoundPack(
            new SoundPackMetadata { Id = id, Name = id, Tags = tags?.ToList() ?? [] },
            new Dictionary<string, IReadOnlyList<LoadedSoundSample>>(StringComparer.OrdinalIgnoreCase)
            {
                ["normal"] = [sample]
            });
    }

    private static LoadedSoundPack CreateLoadedPackWithSamples(
        string id,
        IReadOnlyList<float[]> decodedSamples,
        bool randomize = true)
    {
        WaveFormat format = WaveFormat.CreateIeeeFloatWaveFormat(44100, 2);
        IReadOnlyList<LoadedSoundSample> samples = decodedSamples
            .Select((sample, index) => new LoadedSoundSample(
                $"normal/key-{index}.wav",
                SoundSampleFormat.Wav,
                [],
                sample,
                format))
            .ToList();

        return new LoadedSoundPack(
            new SoundPackMetadata { Id = id, Name = id, Defaults = new SoundPackDefaults { Randomize = randomize } },
            new Dictionary<string, IReadOnlyList<LoadedSoundSample>>(StringComparer.OrdinalIgnoreCase)
            {
                ["normal"] = samples
            });
    }

    private static LoadedSoundSample InvokeSelectSample(
        AudioEngine engine,
        SoundPackMetadata metadata,
        string group,
        IReadOnlyList<LoadedSoundSample> samples,
        string keyCode = "A")
    {
        KeyIdentity key = new(keyCode, keyCode, KeyCategory.Character);
        return engine.SelectSample(metadata, group, samples, key);
    }

    private static string FindRepositoryRoot()
    {
        DirectoryInfo? current = new(AppContext.BaseDirectory);
        while (current is not null)
        {
            if (File.Exists(Path.Combine(current.FullName, "SoundType.sln")))
            {
                return current.FullName;
            }

            current = current.Parent;
        }

        throw new DirectoryNotFoundException("Could not locate SoundType repository root.");
    }

    private sealed class FakeAudioOutputDeviceFactory : IAudioOutputDeviceFactory
    {
        public List<FakeAudioOutputDevice> CreatedDevices { get; } = [];

        public IAudioOutputDevice Create()
        {
            FakeAudioOutputDevice device = new();
            CreatedDevices.Add(device);
            return device;
        }
    }

    private sealed class FakeAudioOutputDevice : IAudioOutputDevice
    {
        public int DisposeCount { get; private set; }
        public PlaybackState PlaybackState { get; private set; } = PlaybackState.Stopped;
        public ISampleProvider Provider { get; private set; } = new ArraySampleProvider([], channels: 2);

        public void Init(ISampleProvider provider)
        {
            Provider = provider;
        }

        public void Play() => PlaybackState = PlaybackState.Playing;

        public void Stop() => PlaybackState = PlaybackState.Stopped;

        public void MarkStopped() => PlaybackState = PlaybackState.Stopped;

        public void Dispose() { DisposeCount++; PlaybackState = PlaybackState.Stopped; }
    }

    private sealed class ArraySampleProvider : ISampleProvider
    {
        private readonly float[] _samples;
        private int _position;

        public ArraySampleProvider(float[] samples, int channels = 1)
        {
            _samples = samples;
            WaveFormat = WaveFormat.CreateIeeeFloatWaveFormat(44100, channels);
        }

        public WaveFormat WaveFormat { get; }

        public int Read(float[] buffer, int offset, int count)
        {
            int available = Math.Min(count, _samples.Length - _position);
            Array.Copy(_samples, _position, buffer, offset, available);
            _position += available;
            return available;
        }
    }
}
