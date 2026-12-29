using System.Buffers.Binary;
using SoundType.Audio;
using SoundType.Core.Models;
using NAudio.Wave;

namespace SoundType.Tests;

public sealed class SoundPackTests
{
    [Fact]
    public void Validate_Fails_WhenNormalGroupIsMissing()
    {
        string root = CreatePackRoot("""
            {
              "id": "broken",
              "name": "Broken",
              "groups": {}
            }
            """);
        SoundPackLoader loader = new();

        var result = loader.Validate(loader.TryLoadMetadata(root));

        Assert.False(result.IsValid);
        Assert.Contains(result.Errors, error => error.Contains("normal"));
    }

    [Fact]
    public void Validate_Fails_WhenAudioFileIsMissing()
    {
        string root = CreatePackRoot("""
            {
              "id": "missing-audio",
              "name": "Missing Audio",
              "groups": {
                "normal": [ "normal/key01.wav" ]
              }
            }
            """);
        SoundPackLoader loader = new();

        var result = loader.Validate(loader.TryLoadMetadata(root));

        Assert.False(result.IsValid);
        Assert.Contains(result.Errors, error => error.Contains("was not found"));
    }

    [Fact]
    public void Validate_AllowsWavAndMp3SampleFiles()
    {
        string root = CreatePackRoot("""
            {
              "id": "mixed-formats",
              "name": "Mixed Formats",
              "groups": {
                "normal": [ "normal/key01.wav", "normal/key02.mp3" ]
              }
            }
            """);
        Directory.CreateDirectory(Path.Combine(root, "normal"));
        File.WriteAllBytes(Path.Combine(root, "normal", "key01.wav"), [1, 2, 3]);
        File.WriteAllBytes(Path.Combine(root, "normal", "key02.mp3"), [4, 5, 6]);
        SoundPackLoader loader = new();

        var result = loader.Validate(loader.TryLoadMetadata(root));

        Assert.True(result.IsValid);
    }

    [Fact]
    public void Validate_Fails_WithClearMessage_WhenAudioExtensionIsUnsupported()
    {
        string root = CreatePackRoot("""
            {
              "id": "unsupported-format",
              "name": "Unsupported Format",
              "groups": {
                "normal": [ "normal/key01.ogg" ]
              }
            }
            """);
        Directory.CreateDirectory(Path.Combine(root, "normal"));
        File.WriteAllBytes(Path.Combine(root, "normal", "key01.ogg"), [1, 2, 3]);
        SoundPackLoader loader = new();

        var result = loader.Validate(loader.TryLoadMetadata(root));

        Assert.False(result.IsValid);
        Assert.Contains(result.Errors, error =>
            error.Contains("normal/key01.ogg") &&
            error.Contains(".wav") &&
            error.Contains(".mp3"));
    }

    [Fact]
    public void Load_PreservesSampleFormatMetadata()
    {
        string root = CreatePackRoot("""
            {
              "id": "mixed-formats",
              "name": "Mixed Formats",
              "groups": {
                "normal": [ "normal/key01.wav", "normal/key02.mp3" ]
              }
            }
            """);
        Directory.CreateDirectory(Path.Combine(root, "normal"));
        File.WriteAllBytes(Path.Combine(root, "normal", "key01.wav"), [1, 2, 3]);
        File.WriteAllBytes(Path.Combine(root, "normal", "key02.mp3"), [4, 5, 6]);
        SoundPackLoader loader = new();
        var metadata = loader.TryLoadMetadata(root)!;

        LoadedSoundPack pack = loader.Load(metadata);

        Assert.Collection(
            pack.Samples["normal"],
            sample =>
            {
                Assert.Equal("normal/key01.wav", sample.RelativePath);
                Assert.Equal(SoundSampleFormat.Wav, sample.Format);
                Assert.Equal([1, 2, 3], sample.Data);
            },
            sample =>
            {
                Assert.Equal("normal/key02.mp3", sample.RelativePath);
                Assert.Equal(SoundSampleFormat.Mp3, sample.Format);
                Assert.Equal([4, 5, 6], sample.Data);
            });
    }

    [Fact]
    public void DiscoverPacks_ReturnsValidMetadataFiles()
    {
        string root = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"));
        string pack = Path.Combine(root, "PackOne");
        Directory.CreateDirectory(Path.Combine(pack, "normal"));
        File.WriteAllText(Path.Combine(pack, "normal", "key.wav"), "not a real wav but present for metadata validation");
        File.WriteAllText(Path.Combine(pack, "pack.json"), """
            {
              "id": "pack-one",
              "name": "Pack One",
              "groups": {
                "normal": [ "normal/key.wav" ]
              }
            }
            """);
        SoundPackLoader loader = new();

        var packs = loader.DiscoverPacks(root);

        Assert.Single(packs);
        Assert.Equal("pack-one", packs[0].Id);
    }

    [Fact]
    public void TryLoadMetadata_ReadsPackTags()
    {
        string root = CreatePackRoot("""
            {
              "id": "tagged-pack",
              "name": "Tagged Pack",
              "tags": [ "switch", "clicky" ],
              "groups": {
                "normal": [ "normal/key.wav" ]
              }
            }
            """);
        SoundPackLoader loader = new();

        var metadata = loader.TryLoadMetadata(root);

        Assert.NotNull(metadata);
        Assert.Equal(["switch", "clicky"], metadata.Tags);
    }

    [Fact]
    public void BuiltInSoundPacks_AllValidateAndDecodeAudio()
    {
        string packsRoot = Path.Combine(FindRepositoryRoot(), "assets", "packs");
        SoundPackLoader loader = new();

        IReadOnlyList<SoundPackMetadata> packs = loader.DiscoverPacks(packsRoot);

        Assert.NotEmpty(packs);
        Assert.Distinct(packs.Select(pack => pack.Id), StringComparer.OrdinalIgnoreCase);
        Assert.Distinct(packs.Select(pack => pack.Name), StringComparer.OrdinalIgnoreCase);
        foreach (SoundPackMetadata pack in packs)
        {
            var validation = loader.Validate(pack);
            Assert.True(validation.IsValid, $"{pack.Id}: {string.Join("; ", validation.Errors)}");

            LoadedSoundPack loaded = loader.Load(pack);
            Assert.True(
                loaded.Samples.Values.SelectMany(samples => samples).All(sample => sample.DecodedSamples.Length > 0),
                $"{pack.Id} has at least one sample that failed to decode.");
        }
    }

    [Fact]
    public void Load_SharesEnterBellBuffersAcrossGroupsAndNormalizesOnlyOnce()
    {
        string root = Path.Combine(FindRepositoryRoot(), "assets", "packs", "SoundType-EnterDing");
        SoundPackLoader loader = new();
        LoadedSoundPack pack = loader.Load(loader.TryLoadMetadata(root)!);
        LoadedSoundSample bell = Assert.Single(pack.Samples["ding-01"]);
        Assert.Same(bell, pack.Samples["normal"].Single(s => s.RelativePath == bell.RelativePath));
        Assert.Same(bell, pack.Samples["enter"].Single(s => s.RelativePath == bell.RelativePath));

        // An independent load without aliases should yield exactly the same levels.
        SoundPackMetadata metadata = loader.TryLoadMetadata(root)!;
        metadata.Groups = new() { ["normal"] = metadata.Groups["normal"] };
        LoadedSoundSample reference = loader.Load(metadata).Samples["normal"].Single(s => s.RelativePath == bell.RelativePath);
        Assert.NotSame(reference.DecodedSamples, bell.DecodedSamples);
        Assert.Equal(reference.DecodedSamples, bell.DecodedSamples);
    }

    [Fact]
    public void EnterDingBellSamples_DecayWithoutAudibleRmsRebounds()
    {
        string dingRoot = Path.Combine(FindRepositoryRoot(), "assets", "packs", "SoundType-EnterDing", "enter");

        foreach (string path in Directory.EnumerateFiles(dingRoot, "ding-*.wav").Order())
        {
            IReadOnlyList<double> rms = ReadWindowedRms(path);
            double peak = rms.Max();
            int peakIndex = rms.ToList().IndexOf(peak);
            double audibleFloor = Math.Max(peak * 0.03, 0.00001);

            for (int i = peakIndex + 2; i < rms.Count; i++)
            {
                if (rms[i] <= audibleFloor || rms[i - 1] <= audibleFloor)
                {
                    continue;
                }

                Assert.True(
                    rms[i] <= rms[i - 1] * 1.18,
                    $"{Path.GetFileName(path)} fades then swells again near window {i}: {rms[i - 1]:0.00000} -> {rms[i]:0.00000}.");
            }
        }
    }

    [Theory]
    [InlineData("ding-14.wav")]
    [InlineData("ding-16.wav")]
    public void CycleBells_KeepRoomNoiseOutOfTheRing(string file)
    {
        string path = Path.Combine(FindRepositoryRoot(), "assets", "packs", "SoundType-EnterDing", "enter", file);
        (double[] mono, int rate) = ReadMono(path);
        // After the spring strike the shell rings above 1 kHz. The old field
        // recording had appreciable low-frequency speech under that ring.
        double[] tail = mono[(rate / 4)..];
        var low = NAudio.Dsp.BiQuadFilter.LowPassFilter(rate, 450, 0.707f);
        var second = NAudio.Dsp.BiQuadFilter.LowPassFilter(rate, 450, 0.707f);
        double[] room = tail.Select(x => (double)second.Transform(low.Transform((float)x))).ToArray();
        Assert.True(Rms(room) < Rms(tail) * 0.1, $"{file} has too much low-frequency sound after the strike.");
    }

    [Fact]
    public void EnterBellSelection_NoLoudOutlierWhenSwitchingAtFixedVolume()
    {
        string root = Path.Combine(FindRepositoryRoot(), "assets", "packs", "SoundType-EnterDing");
        SoundPackLoader loader = new();
        LoadedSoundPack pack = loader.Load(loader.TryLoadMetadata(root)!);
        // Compare the loudest 100 ms in each *loaded* bell, including pack normalization.
        var peaks = pack.Samples["enter"].Select(sample =>
        {
            int width = 4410 * 2;
            double level = sample.DecodedSamples.Chunk(width)
                .Where(chunk => chunk.Length == width)
                .Max(chunk => Math.Sqrt(chunk.Average(x => (double)x * x)));
            return (sample.RelativePath, Level: level);
        }).OrderBy(p => p.Level).ToArray();
        double median = peaks[peaks.Length / 2].Level;
        Assert.True(peaks[^1].Level < median * 2.25, $"{peaks[^1].RelativePath} exceeds the median by over 7 dB.");
    }

    [Fact]
    public void EnterDingDeepBellIsLowerThanClassicBell()
    {
        string dingRoot = Path.Combine(FindRepositoryRoot(), "assets", "packs", "SoundType-EnterDing", "enter");

        double classicZeroCrossingFrequency = EstimateZeroCrossingFrequency(Path.Combine(dingRoot, "ding-01.wav"));
        double deepZeroCrossingFrequency = EstimateZeroCrossingFrequency(Path.Combine(dingRoot, "ding-12.wav"));

        Assert.True(
            deepZeroCrossingFrequency < classicZeroCrossingFrequency * 0.75,
            $"Deep bell should be clearly lower than classic bell. Classic={classicZeroCrossingFrequency:0.0}Hz, Deep={deepZeroCrossingFrequency:0.0}Hz.");
    }

    [Fact]
    public void Load_CentersStereoSamplesBeforePlayback()
    {
        string root = CreatePackRoot("""
            {
              "id": "stereo-pack",
              "name": "Stereo Pack",
              "groups": {
                "normal": [ "normal/key.wav" ]
              }
            }
            """);
        string normalDir = Path.Combine(root, "normal");
        Directory.CreateDirectory(normalDir);
        string samplePath = Path.Combine(normalDir, "key.wav");
        using (WaveFileWriter writer = new(samplePath, WaveFormat.CreateIeeeFloatWaveFormat(44100, 2)))
        {
            writer.WriteSamples([0.8f, 0.2f, -0.4f, 0.2f, 0.6f, -0.2f], 0, 6);
        }

        SoundPackLoader loader = new();
        LoadedSoundPack pack = loader.Load(loader.TryLoadMetadata(root)!);

        float[] decoded = pack.Samples["normal"][0].DecodedSamples;
        Assert.NotEmpty(decoded);
        for (int i = 0; i + 1 < decoded.Length; i += 2)
        {
            Assert.Equal(decoded[i], decoded[i + 1], precision: 6);
        }
    }

    [Fact]
    public void Load_NormalizesPackMedianPeakBeforePlayback()
    {
        string root = CreatePackRoot("""
            {
              "id": "quiet-pack",
              "name": "Quiet Pack",
              "groups": {
                "normal": [ "normal/key.wav" ]
              }
            }
            """);
        string normalDir = Path.Combine(root, "normal");
        Directory.CreateDirectory(normalDir);
        using (WaveFileWriter writer = new(Path.Combine(normalDir, "key.wav"), WaveFormat.CreateIeeeFloatWaveFormat(44100, 2)))
        {
            writer.WriteSamples([0.1f, 0.1f, 0.08f, 0.08f], 0, 4);
        }

        SoundPackLoader loader = new();
        LoadedSoundPack pack = loader.Load(loader.TryLoadMetadata(root)!);

        float peak = pack.Samples["normal"][0].DecodedSamples.Select(Math.Abs).Max();
        Assert.True(peak > 0.25f);
        Assert.True(peak <= 1.0f);
    }

    [Fact]
    public void Load_NeverClipsSamplesLouderThanThePackMedian()
    {
        string root = CreatePackRoot("""
            {
              "id": "uneven-pack",
              "name": "Uneven Pack",
              "groups": {
                "normal": [ "normal/a.wav", "normal/b.wav", "normal/loud.wav" ]
              }
            }
            """);
        string normalDir = Path.Combine(root, "normal");
        Directory.CreateDirectory(normalDir);
        float[] Burst(float peak) => Enumerable.Range(0, 2000)
            .SelectMany(i => Enumerable.Repeat(peak * MathF.Sin(i * 0.3f) * MathF.Exp(-i / 400f), 2)).ToArray();
        foreach ((string name, float peak) in new[] { ("a.wav", 0.1f), ("b.wav", 0.1f), ("loud.wav", 0.5f) })
        {
            using WaveFileWriter writer = new(Path.Combine(normalDir, name), WaveFormat.CreateIeeeFloatWaveFormat(44100, 2));
            float[] samples = Burst(peak);
            writer.WriteSamples(samples, 0, samples.Length);
        }

        SoundPackLoader loader = new();
        LoadedSoundPack pack = loader.Load(loader.TryLoadMetadata(root)!);

        float[] loud = pack.Samples["normal"].Single(s => s.RelativePath.EndsWith("loud.wav")).DecodedSamples;
        float loudPeak = loud.Select(Math.Abs).Max();
        Assert.InRange(loudPeak, 0.5f, 0.96f);
        Assert.True(loud.Count(s => Math.Abs(s) >= loudPeak - 0.0001f) <= 2, "Loud sample was flattened by clipping.");
    }

    [Fact]
    public void Validate_WithAudioAnalysis_WarnsForVeryLoudSamples()
    {
        string root = CreatePackRoot("""
            {
              "id": "loud-pack",
              "name": "Loud Pack",
              "groups": {
                "normal": [ "normal/key.wav" ]
              }
            }
            """);
        string normalDir = Path.Combine(root, "normal");
        Directory.CreateDirectory(normalDir);
        using (WaveFileWriter writer = new(Path.Combine(normalDir, "key.wav"), WaveFormat.CreateIeeeFloatWaveFormat(44100, 2)))
        {
            writer.WriteSamples([1.0f, 1.0f, 0.95f, 0.95f], 0, 4);
        }

        SoundPackLoader loader = new();
        SoundPackValidationResult validation = loader.Validate(loader.TryLoadMetadata(root), analyzeAudioQuality: true);

        Assert.True(validation.IsValid);
        Assert.Contains(validation.Warnings, warning => warning.Contains("loud", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public void BuiltInPacks_NeverShipTheSameAudioFileTwice()
    {
        string packsRoot = Path.Combine(FindRepositoryRoot(), "assets", "packs");
        Dictionary<string, string> firstPathByHash = new(StringComparer.Ordinal);
        List<string> duplicates = [];

        foreach (SoundPackMetadata pack in new SoundPackLoader().DiscoverPacks(packsRoot))
        {
            HashSet<string> referenced = new(StringComparer.OrdinalIgnoreCase);
            foreach ((string group, List<string> entries) in pack.Groups)
            {
                HashSet<string> inGroup = new(StringComparer.OrdinalIgnoreCase);
                foreach (string entry in entries)
                {
                    string path = Path.GetFullPath(Path.Combine(pack.FolderPath, entry));
                    Assert.True(inGroup.Add(path), $"{pack.Id} repeats {entry} within {group}.");
                    referenced.Add(path);
                }
            }

            foreach (string file in Directory.EnumerateFiles(pack.FolderPath, "*", SearchOption.AllDirectories)
                .Where(path => Path.GetExtension(path).ToLowerInvariant() is ".wav" or ".mp3"))
            {
                Assert.True(referenced.Contains(file), $"Unreferenced bundled audio: {file}");
                string hash = Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(File.ReadAllBytes(file)));
                string label = Path.GetRelativePath(packsRoot, file);
                if (!firstPathByHash.TryAdd(hash, label))
                {
                    duplicates.Add($"{label} == {firstPathByHash[hash]}");
                }
            }
        }

        Assert.True(duplicates.Count == 0, "Duplicate bundled audio:" + Environment.NewLine + string.Join(Environment.NewLine, duplicates));
    }

    [Fact]
    public void BuiltInVisiblePacks_HaveUniqueHighResolutionCoversAndLighting()
    {
        string packsRoot = Path.Combine(FindRepositoryRoot(), "assets", "packs");
        SoundPackLoader loader = new();

        IReadOnlyList<SoundPackMetadata> packs = loader.DiscoverPacks(packsRoot)
            .Where(pack => !pack.Tags.Any(tag => tag.Equals("hidden", StringComparison.OrdinalIgnoreCase)))
            .ToList();

        Dictionary<string, string> owners = new(StringComparer.Ordinal);
        Assert.NotEmpty(packs);
        foreach (SoundPackMetadata pack in packs)
        {
            Assert.Equal("preview.png", pack.PreviewImage);
            string previewPath = Path.Combine(pack.FolderPath, pack.PreviewImage!);
            Assert.True(File.Exists(previewPath), $"{pack.Id} is missing preview.png.");
            Assert.Matches("^#[a-fA-F0-9]{6}$", pack.PreviewBackground);
            Assert.Matches("^#[a-fA-F0-9]{6}$", pack.PreviewAccent);
            byte[] png = File.ReadAllBytes(previewPath);
            Assert.True(png.Length > 32, $"{pack.Id} preview.png has no complete PNG header.");
            Assert.Equal(new byte[] { 137, 80, 78, 71, 13, 10, 26, 10 }, png[..8]);
            Assert.Equal(512, BinaryPrimitives.ReadInt32BigEndian(png.AsSpan(16)));
            Assert.Equal(512, BinaryPrimitives.ReadInt32BigEndian(png.AsSpan(20)));
            Assert.Equal(6, png[25]); // PNG color type 6 carries a separate alpha channel.
            string hash = Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(png));
            Assert.True(owners.TryAdd(hash, pack.Id), $"{pack.Id} and {owners[hash]} share preview.png.");
        }
    }

    private static (double[] Mono, int Rate) ReadMono(string path)
    {
        using AudioFileReader reader = new(path);
        int channels = reader.WaveFormat.Channels;
        int rate = reader.WaveFormat.SampleRate;
        float[] buffer = new float[rate * channels];
        List<double> mono = [];
        int read;
        while ((read = reader.Read(buffer, 0, buffer.Length)) > 0)
        {
            for (int frame = 0; frame < read; frame += channels)
            {
                double sum = 0;
                for (int channel = 0; channel < channels; channel++)
                    sum += buffer[frame + channel];
                mono.Add(sum / channels);
            }
        }
        return (mono.ToArray(), rate);
    }

    private static double Rms(double[] samples) => Math.Sqrt(samples.Average(sample => sample * sample));

    private static IReadOnlyList<double> ReadWindowedRms(string path, double windowSeconds = 0.025)
    {
        (double[] mono, int rate) = ReadMono(path);
        return mono.Chunk(Math.Max(1, (int)Math.Round(rate * windowSeconds))).Select(Rms).ToArray();
    }

    private static double EstimateZeroCrossingFrequency(string path)
    {
        (double[] mono, int rate) = ReadMono(path);
        int crossings = 0;
        for (int i = 1; i < mono.Length; i++)
        {
            if ((mono[i - 1] < 0 && mono[i] >= 0) || (mono[i - 1] > 0 && mono[i] <= 0))
                crossings++;
        }
        return crossings / Math.Max(0.001, mono.Length / (double)rate) / 2.0;
    }

    private static string CreatePackRoot(string json)
    {
        string root = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(root);
        File.WriteAllText(Path.Combine(root, "pack.json"), json);
        return root;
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
}
