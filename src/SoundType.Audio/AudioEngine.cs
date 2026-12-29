using System.Diagnostics;
using NAudio.Wave;
using NAudio.Wave.SampleProviders;
using SoundType.Core.Models;

namespace SoundType.Audio;

public sealed class AudioEngine : IAsyncDisposable
{
    private const int DefaultMaxCachedPacks = 4;
    private const int DefaultMaxActiveVoices = 32;
    private const double MaxBorrowChance = 0.25;
    private const double MaxHumanizeGainDb = 1.25;
    private const double MaxHumanizeSpeedChange = 0.005;
    private readonly Random _random = new();
    private readonly object _packLock = new();
    private readonly object _mixerLock = new();
    private readonly object _outputLock = new();
    private readonly IAudioOutputDeviceFactory _outputFactory;
    private readonly Dictionary<string, int> _roundRobin = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, int> _lastSampleByGroup = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, long> _throttleLastPlayedTicks = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, LoadedSoundPack> _packs = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, long> _packLastUsedTicks = new(StringComparer.OrdinalIgnoreCase);
    private readonly VoiceLimiter _voiceLimiter = new(DefaultMaxActiveVoices);
    private readonly WaveFormat _playbackFormat = WaveFormat.CreateIeeeFloatWaveFormat(44100, 2);
    private readonly MixingSampleProvider _mixer;
    private readonly StereoOutputMeterSampleProvider _outputMeter;
    private IAudioOutputDevice? _output;
    private long _lastOutputFailureTimestamp;
    private EqSettings _eq = new EqSettings().Copy();
    private PanSettings _pan = new();
    private double _eqOutputTrim = 1.0;
    private LoadedSoundPack? _activePack;
    private SoundPackMetadata? _foregroundRulePack;
    private long _ruleGeneration;
    private Task _ruleLoad = Task.CompletedTask;
    private volatile bool _disposed;

    public AudioEngine()
        : this(new WasapiAudioOutputDeviceFactory())
    {
    }

    public AudioEngine(IAudioOutputDeviceFactory outputFactory)
    {
        _outputFactory = outputFactory;
        _mixer = new MixingSampleProvider(_playbackFormat) { ReadFully = true };
        _outputMeter = new StereoOutputMeterSampleProvider(new SoftLimiterSampleProvider(_mixer));
        // A missing or busy device at startup (e.g. a Bluetooth headset that has not connected
        // yet at sign-in) must not disable audio for the whole session: start silent and retry.
        _ = TryReplaceOutput();
    }

    /// <summary>Minimum delay between attempts to reopen a failed output device.</summary>
    public TimeSpan OutputRetryInterval { get; init; } = TimeSpan.FromSeconds(2);

    /// <summary>True while an output device is open and playing.</summary>
    public bool IsOutputAvailable
    {
        get
        {
            lock (_outputLock)
            {
                return !_disposed && _output?.PlaybackState == PlaybackState.Playing;
            }
        }
    }

    /// <summary>The most recent output-device failure, cleared once a device opens.</summary>
    public string? LastOutputError { get; private set; }

    public double MasterVolume { get; set; } = 0.75;
    public double PitchVariation { get; set; }
    public SampleVariationMode SampleVariationMode { get; set; } = SampleVariationMode.Natural;
    public double SampleVariationAmount { get; set; } = 0.6;
    public StereoOutputLevel OutputLevel => _outputMeter.Level;
    public StereoOutputLevel TakeOutputPeak() => _outputMeter.TakeOutputPeak();

    public EqSettings Eq
    {
        get => _eq.Copy();
        set
        {
            _eq = value.Copy();
            _eqOutputTrim = ResolveEqOutputTrim(_eq);
        }
    }

    public PanSettings Pan
    {
        get => _pan.Copy();
        set => _pan = value.Copy();
    }

    public int MaxCachedPacks { get; init; } = DefaultMaxCachedPacks;
    public int MaxActiveVoices
    {
        get => _voiceLimiter.MaxVoices;
        set => _voiceLimiter.MaxVoices = value;
    }

    public int ActiveVoiceCount => _voiceLimiter.ActiveVoices;
    public int LoadedPackCount
    {
        get
        {
            lock (_packLock)
            {
                return _packs.Count;
            }
        }
    }

    public void LoadPack(LoadedSoundPack pack, bool makeActive = true)
    {
        lock (_packLock)
        {
            _packs[pack.Metadata.Id] = pack;
            MarkPackUsed(pack.Metadata.Id);
            if (makeActive)
            {
                _activePack = pack;
                lock (_roundRobin)
                {
                    _roundRobin.Clear();
                }
                lock (_lastSampleByGroup)
                {
                    _lastSampleByGroup.Clear();
                }
            }

            PruneCachedPacks();
        }
    }

    public bool SetActivePack(string soundPackId)
    {
        lock (_packLock)
        {
            if (!_packs.TryGetValue(soundPackId, out LoadedSoundPack? pack))
            {
                return false;
            }

            _activePack = pack;
            MarkPackUsed(pack.Metadata.Id);
            lock (_roundRobin)
            {
                _roundRobin.Clear();
            }
            lock (_lastSampleByGroup)
            {
                _lastSampleByGroup.Clear();
            }
            PruneCachedPacks();
            return true;
        }
    }

    /// <summary>
    /// Reserve a cache slot for the app that currently has focus. The caller supplies the
    /// loader so decoding happens off the keyboard hook, without changing the default pack.
    /// </summary>
    public Task PrepareRulePackAsync(SoundPackMetadata? pack, Func<SoundPackMetadata, LoadedSoundPack> load)
    {
        lock (_packLock)
        {
            if (_disposed) return Task.CompletedTask;
            if (ReferenceEquals(pack, _foregroundRulePack)) return _ruleLoad;

            _foregroundRulePack = pack;
            long generation = ++_ruleGeneration;
            PruneCachedPacks();
            if (pack is null || _packs.ContainsKey(pack.Id))
                return _ruleLoad = Task.CompletedTask;

            return _ruleLoad = Task.Run(() =>
            {
                LoadedSoundPack loaded = load(pack);
                lock (_packLock)
                {
                    // A late result from a previous window or an old copy of a replaced
                    // pack must not evict a preview or overwrite newer audio of the same ID.
                    if (_disposed || generation != _ruleGeneration || _packs.ContainsKey(pack.Id)) return;
                    LoadPack(loaded, makeActive: false);
                }
            });
        }
    }

    /// <summary>Forget decoded audio after replacing a pack in place. Playing voices can finish.</summary>
    public void InvalidatePack(string packId)
    {
        lock (_packLock)
        {
            if (string.Equals(_foregroundRulePack?.Id, packId, StringComparison.OrdinalIgnoreCase))
            {
                _foregroundRulePack = null;
                ++_ruleGeneration;
                _ruleLoad = Task.CompletedTask;
            }
            if (string.Equals(_activePack?.Metadata.Id, packId, StringComparison.OrdinalIgnoreCase))
                _activePack = null;
            RemoveCachedPack(packId);
        }
    }

    public bool TryPlay(PlaybackRequest request)
    {
        if (_disposed || request.PreviewCancellation.IsCancellationRequested)
        {
            return false;
        }

        try
        {
            return PlayNow(request);
        }
        catch
        {
            // Audio failures should never destabilize the keyboard hook or UI.
            return false;
        }
    }

    public bool Preview(string soundGroup = "normal", string? soundPackId = null)
    {
        return TryPlay(new PlaybackRequest
        {
            SoundPackId = soundPackId,
            SoundGroup = soundGroup,
            Key = new KeyIdentity("Preview", "Preview", KeyCategory.Special)
        });
    }

    private bool PlayNow(PlaybackRequest request)
    {
        if (!EnsureOutputRunning())
        {
            return false;
        }

        if (IsThrottled(request))
        {
            return false;
        }

        LoadedSoundPack? pack = ResolvePack(request.SoundPackId);
        if (pack is null)
        {
            return false;
        }

        if (!pack.Samples.TryGetValue(request.SoundGroup, out IReadOnlyList<LoadedSoundSample>? samples) || samples.Count == 0)
        {
            if (!pack.Samples.TryGetValue("normal", out samples) || samples.Count == 0)
            {
                return false;
            }
        }

        LoadedSoundSample sample = request.UsePackSampleSelection
            ? SelectLegacySample(pack.Metadata, request.SoundGroup, samples)
            : SelectSample(pack.Metadata, request.SoundGroup, samples, request.Key, request.PreviewMix);
        if (sample.DecodedSamples.Length == 0)
        {
            return false;
        }

        bool bypassSoundShaping = request.BypassSoundShaping;
        SoundMix? mix = request.PreviewMix;
        EqSettings eq = mix?.Eq ?? _eq;
        PanSettings panSettings = mix?.Pan ?? _pan;
        double eqOutputTrim = bypassSoundShaping ? 1.0 : mix is null ? _eqOutputTrim : ResolveEqOutputTrim(eq);
        double masterVolume = MasterVolume;
        double pitchVariation = bypassSoundShaping ? 0.0 : mix?.PitchVariation ?? PitchVariation;
        (double humanGain, double humanSpeed) = bypassSoundShaping ? (1.0, 1.0) : ResolveHumanizing(mix);

        double pitchFactor = bypassSoundShaping
            ? 1.0
            : ResolvePitchFactor(pitchVariation, pack.Metadata.Defaults.PitchVariation) * humanSpeed;
        ISampleProvider sampleProvider = Math.Abs(pitchFactor - 1.0) > 0.001
            ? new PitchVariationSampleProvider(sample, pitchFactor)
            : new LoadedSoundSampleProvider(sample);

        if (!bypassSoundShaping && HasAudibleEq(eq))
        {
            sampleProvider = new MultiBandEqSampleProvider(sampleProvider, eq);
        }

        double pan = bypassSoundShaping ? 0.0 : ResolvePan(panSettings, request.Key);
        if (Math.Abs(pan) > 0.001)
        {
            sampleProvider = new StereoPanSampleProvider(sampleProvider, pan);
        }

        sampleProvider = new VolumeSampleProvider(sampleProvider)
        {
            Volume = (float)Math.Clamp(
                masterVolume * pack.Metadata.Defaults.Volume * request.VolumeMultiplier * eqOutputTrim * humanGain,
                0.0,
                1.0)
        };
        sampleProvider = new LimiterSampleProvider(sampleProvider);
        if (request.PreviewCancellation.CanBeCanceled)
            sampleProvider = new PreviewSampleProvider(sampleProvider, request.PreviewCancellation);

        if (!_voiceLimiter.TryAcquire(out IDisposable voiceLease))
        {
            return false;
        }

        sampleProvider = new ActiveVoiceSampleProvider(sampleProvider, voiceLease);
        try
        {
            lock (_mixerLock)
            {
                _mixer.AddMixerInput(sampleProvider);
            }
        }
        catch
        {
            voiceLease.Dispose();
            throw;
        }

        return true;
    }

    private bool IsThrottled(PlaybackRequest request)
    {
        if (request.MinimumPlaybackInterval <= TimeSpan.Zero || string.IsNullOrWhiteSpace(request.ThrottleKey))
        {
            return false;
        }

        long now = Stopwatch.GetTimestamp();
        long minimumTicks = (long)(request.MinimumPlaybackInterval.TotalSeconds * Stopwatch.Frequency);
        lock (_throttleLastPlayedTicks)
        {
            if (_throttleLastPlayedTicks.TryGetValue(request.ThrottleKey, out long lastPlayedTicks) &&
                now - lastPlayedTicks < minimumTicks)
            {
                return true;
            }

            _throttleLastPlayedTicks[request.ThrottleKey] = now;
            return false;
        }
    }

    private LoadedSoundPack? ResolvePack(string? soundPackId)
    {
        lock (_packLock)
        {
            if (!string.IsNullOrWhiteSpace(soundPackId) &&
                _packs.TryGetValue(soundPackId, out LoadedSoundPack? requestedPack))
            {
                MarkPackUsed(requestedPack.Metadata.Id);
                return requestedPack;
            }

            // An explicit pack must never impersonate another pack while loading or after eviction.
            if (!string.IsNullOrWhiteSpace(soundPackId)) return null;
            if (_activePack is not null)
            {
                MarkPackUsed(_activePack.Metadata.Id);
            }

            return _activePack;
        }
    }

    internal LoadedSoundSample SelectSample(
        SoundPackMetadata metadata,
        string group,
        IReadOnlyList<LoadedSoundSample> samples,
        KeyIdentity? key,
        SoundMix? mix = null)
    {
        SampleVariationMode mode = mix?.VariationMode ?? SampleVariationMode;
        double amount = Math.Clamp(mix?.VariationAmount ?? SampleVariationAmount, 0, 1);
        if (samples.Count == 1)
        {
            return samples[0];
        }

        if (mode == SampleVariationMode.Legacy)
        {
            return SelectLegacySample(metadata, group, samples);
        }

        string groupKey = $"{metadata.Id}:{group}";
        bool isRealKey = key is not null && !key.Code.Equals("Preview", StringComparison.OrdinalIgnoreCase);
        if (!isRealKey && mode == SampleVariationMode.Consistent)
        {
            return samples[0];
        }

        if (isRealKey && mode is SampleVariationMode.Consistent or SampleVariationMode.Natural)
        {
            // Like a real keyboard, each key has its own voice: the same key always maps to the
            // same sample and different keys spread across the pack, so typing never falls into
            // a rotating loop. Natural occasionally borrows another sample so repeats stay alive.
            int home = (int)(StableHash($"{groupKey}:{key!.Code}") % (uint)samples.Count);
            if (mode == SampleVariationMode.Natural)
            {
                lock (_random)
                {
                    if (_random.NextDouble() < amount * MaxBorrowChance)
                    {
                        home = (home + 1 + _random.Next(samples.Count - 1)) % samples.Count;
                    }
                }
            }

            return samples[home];
        }

        // Random mode (and previews, which have no real key): any sample, never the same twice in a row.
        int poolSize = isRealKey ? ResolveRandomPoolSize(samples.Count, amount) : samples.Count;
        lock (_random)
        {
            int selected = _random.Next(poolSize);
            if (poolSize > 1)
            {
                lock (_lastSampleByGroup)
                {
                    if (_lastSampleByGroup.TryGetValue(groupKey, out int last) && selected == last)
                    {
                        selected = (selected + 1 + _random.Next(poolSize - 1)) % poolSize;
                    }

                    _lastSampleByGroup[groupKey] = selected;
                }
            }

            return samples[selected];
        }
    }

    /// <summary>FNV-1a; unlike string.GetHashCode it is stable across runs, so keys keep their voice.</summary>
    private static uint StableHash(string value)
    {
        uint hash = 2166136261;
        foreach (char c in value.ToUpperInvariant())
        {
            hash = (hash ^ c) * 16777619;
        }

        return hash;
    }

    /// <summary>
    /// Per-keystroke dynamics for Natural and Random modes: a small loudness change and a tuning
    /// shift far below audible pitch-shifting, so repeated keys never sound machine-identical.
    /// </summary>
    private (double Gain, double Speed) ResolveHumanizing(SoundMix? mix)
    {
        if ((mix?.VariationMode ?? SampleVariationMode) is not (SampleVariationMode.Natural or SampleVariationMode.Random))
        {
            return (1.0, 1.0);
        }

        double amount = Math.Clamp(mix?.VariationAmount ?? SampleVariationAmount, 0.0, 1.0);
        if (amount <= 0)
        {
            return (1.0, 1.0);
        }

        lock (_random)
        {
            double gainDb = (_random.NextDouble() * 2.0 - 1.0) * MaxHumanizeGainDb * amount;
            double speed = 1.0 + (_random.NextDouble() * 2.0 - 1.0) * MaxHumanizeSpeedChange * amount;
            return (Math.Pow(10, gainDb / 20.0), speed);
        }
    }

    private LoadedSoundSample SelectLegacySample(SoundPackMetadata metadata, string group, IReadOnlyList<LoadedSoundSample> samples)
    {
        if (metadata.Defaults.Randomize)
        {
            lock (_random)
            {
                return samples[_random.Next(samples.Count)];
            }
        }

        string roundRobinKey = $"{metadata.Id}:{group}";
        lock (_roundRobin)
        {
            int next = _roundRobin.TryGetValue(roundRobinKey, out int value) ? value % samples.Count : 0;
            _roundRobin[roundRobinKey] = (next + 1) % samples.Count;
            return samples[next];
        }
    }

    private static int ResolveRandomPoolSize(int sampleCount, double amount)
    {
        return Math.Clamp(Math.Max(2, (int)Math.Ceiling(sampleCount * Math.Max(0.25, amount))), 1, sampleCount);
    }

    private double ResolvePitchFactor(double pitchVariation, double packVariation)
    {
        double variation = Math.Clamp(Math.Max(pitchVariation, packVariation), 0.0, 0.12);
        if (variation <= 0.0001)
        {
            return 1.0;
        }

        lock (_random)
        {
            return 1.0 + ((_random.NextDouble() * 2.0) - 1.0) * variation;
        }
    }

    private static bool HasAudibleEq(EqSettings eq) =>
        eq.Enabled && eq.BandGainsDb.Any(gain => Math.Abs(gain) > 0.001);

    private static double ResolveEqOutputTrim(EqSettings eq)
    {
        if (!eq.Enabled) return 1.0;
        double maxGain = eq.BandGainsDb.DefaultIfEmpty(0).Max();
        double headroom = maxGain <= 0 ? 1.0 : Math.Clamp(1.0 - maxGain / 48.0, 0.65, 1.0);
        return headroom * Math.Pow(10.0, eq.PreampDb / 20.0);
    }

    private double ResolvePan(PanSettings panSettings, KeyIdentity key)
    {
        if (!panSettings.Enabled) return 0;
        if (panSettings.Strength <= 0) return panSettings.Balance;

        double pan = panSettings.Mode == PanMode.Random
            ? NextRandomPan()
            : KeyboardPanResolver.Resolve(key);
        return Math.Clamp(panSettings.Balance + pan * panSettings.Strength, -1.0, 1.0);
    }

    private double NextRandomPan()
    {
        lock (_random)
        {
            return _random.NextDouble() * 2.0 - 1.0;
        }
    }

    public bool TryGetLoadedPack(string soundPackId, out LoadedSoundPack? pack)
    {
        lock (_packLock)
        {
            bool found = _packs.TryGetValue(soundPackId, out pack);
            if (found)
            {
                MarkPackUsed(soundPackId);
            }

            return found;
        }
    }

    private void MarkPackUsed(string soundPackId) =>
        _packLastUsedTicks[soundPackId] = Stopwatch.GetTimestamp();

    private void PruneCachedPacks()
    {
        int maxCachedPacks = Math.Max(1, MaxCachedPacks);
        while (_packs.Count > maxCachedPacks)
        {
            string? activePackId = _activePack?.Metadata.Id;
            string? oldestPackId = _packLastUsedTicks
                .Where(entry =>
                    !entry.Key.Equals(activePackId, StringComparison.OrdinalIgnoreCase) &&
                    !entry.Key.Equals(_foregroundRulePack?.Id, StringComparison.OrdinalIgnoreCase) &&
                    !IsSystemPack(entry.Key))
                .OrderBy(entry => entry.Value)
                .Select(entry => entry.Key)
                .FirstOrDefault();

            if (oldestPackId is null)
            {
                return;
            }

            RemoveCachedPack(oldestPackId);
        }
    }

    private bool IsSystemPack(string soundPackId) =>
        _packs.TryGetValue(soundPackId, out LoadedSoundPack? pack) &&
        pack.Metadata.Tags.Any(tag => tag.Equals("system", StringComparison.OrdinalIgnoreCase));

    private void RemoveCachedPack(string soundPackId)
    {
        _packs.Remove(soundPackId);
        _packLastUsedTicks.Remove(soundPackId);
        string prefix = $"{soundPackId}:";
        lock (_roundRobin)
        {
            foreach (string key in _roundRobin.Keys.Where(key => key.StartsWith(prefix, StringComparison.OrdinalIgnoreCase)).ToList())
            {
                _roundRobin.Remove(key);
            }
        }
        lock (_lastSampleByGroup)
        {
            foreach (string key in _lastSampleByGroup.Keys.Where(key => key.StartsWith(prefix, StringComparison.OrdinalIgnoreCase)).ToList())
            {
                _lastSampleByGroup.Remove(key);
            }
        }
    }

    public ValueTask DisposeAsync()
    {
        lock (_outputLock)
        {
            if (_disposed)
            {
                return ValueTask.CompletedTask;
            }
            _disposed = true;
            IAudioOutputDevice? output = _output;
            _output = null;
            if (output is not null)
            {
                try
                {
                    output.Stop();
                }
                finally
                {
                    output.Dispose();
                }
            }
        }
        return ValueTask.CompletedTask;
    }

    private IAudioOutputDevice CreateAndStartOutput()
    {
        IAudioOutputDevice output = _outputFactory.Create();
        try
        {
            output.Init(_outputMeter);
            output.Play();
            return output;
        }
        catch
        {
            output.Dispose();
            throw;
        }
    }

    private bool EnsureOutputRunning()
    {
        lock (_outputLock)
        {
            if (_disposed)
            {
                return false;
            }

            if (_output?.PlaybackState == PlaybackState.Playing)
            {
                return true;
            }

            // Reopening a device runs on the keyboard-hook thread; never retry a failing device
            // on every keystroke or Windows may drop the hook for exceeding its timeout.
            if (_lastOutputFailureTimestamp != 0 &&
                Stopwatch.GetElapsedTime(_lastOutputFailureTimestamp) < OutputRetryInterval)
            {
                return false;
            }

            return TryReplaceOutput();
        }
    }

    private bool TryReplaceOutput()
    {
        lock (_outputLock)
        {
            try
            {
                IAudioOutputDevice replacementOutput = CreateAndStartOutput();
                IAudioOutputDevice? stoppedOutput = _output;
                _output = replacementOutput;
                stoppedOutput?.Dispose();
                LastOutputError = null;
                _lastOutputFailureTimestamp = 0;
                return replacementOutput.PlaybackState == PlaybackState.Playing;
            }
            catch (Exception ex)
            {
                LastOutputError = ex.Message;
                _lastOutputFailureTimestamp = Stopwatch.GetTimestamp();
                return false;
            }
        }
    }
}
