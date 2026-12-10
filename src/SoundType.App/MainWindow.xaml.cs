using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Net.Http;
using System.Reflection;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using SoundType.App.Controls;
using SoundType.App.ViewModels;
using SoundType.Audio;
using SoundType.Core.Models;
using SoundType.Core.Rules;
using SoundType.Core.Services;
using SoundType.Core.Settings;
using SoundType.Input;
using Forms = System.Windows.Forms;
using MediaBrush = System.Windows.Media.Brush;
using MediaColor = System.Windows.Media.Color;
using ShapeRectangle = System.Windows.Shapes.Rectangle;

namespace SoundType.App;

public partial class MainWindow : Window
{
    private const int ToggleHotkeyId = 0x534B;
    private const string EnterDingPackId = "soundtype-enter-ding";
    private static readonly TimeSpan EnterDingMinimumInterval = TimeSpan.FromMilliseconds(150);
    private static readonly IReadOnlyList<EnterDingSoundListItem> EnterDingSounds =
    [
        new("random", "Random"),
        new("ding-20", "Hermes Margin Bell"),
        new("ding-17", "Velvet Handbell"),
        new("ding-18", "Glass Glockenspiel"),
        new("ding-19", "Quiet Singing Bowl"),
        new("ding-01", "Classic Typewriter Bell"),
        new("ding-02", "Bright Margin Bell"),
        new("ding-03", "Antique Return Bell"),
        new("ding-04", "Warm Carriage Bell"),
        new("ding-05", "Clean Line Bell"),
        new("ding-06", "Tiny Line Bell"),
        new("ding-07", "Reward Tap Bell"),
        new("ding-08", "Golden Margin Bell"),
        new("ding-09", "Pleasing Star Bell"),
        new("ding-10", "Warm Desk Bell"),
        new("ding-11", "Round Desk Bell"),
        new("ding-12", "Deep Typewriter Bell"),
        new("ding-13", "Reception Bell"),
        new("ding-14", "Silver Cycle Bell"),
        new("ding-15", "Felt Desk Bell"),
        new("ding-16", "Soft Cycle Chime")
    ];
    private static readonly IReadOnlyList<SampleVariationModeListItem> SampleVariationModes =
    [
        new(SampleVariationMode.Natural, "Natural"),
        new(SampleVariationMode.Consistent, "Consistent"),
        new(SampleVariationMode.Random, "Random"),
        new(SampleVariationMode.Legacy, "Legacy")
    ];
    private const string HotkeyTargetToggleListening = "ToggleListening";
    private const string HotkeyTargetPreviewNormal = "PreviewNormal";
    private const string HotkeyTargetNextPack = "NextPack";
    private const string HotkeyTargetPreviousPack = "PreviousPack";
    private const int RecentAppActivitySlots = 22;
    private static readonly TimeSpan RecentAppActivityWindow = TimeSpan.FromMinutes(30);
    private readonly SettingsService _settingsService = new();
    private readonly SoundPackLoader _packLoader = new();
    private readonly SoundPackArchiveService _archiveService = new();
    private readonly RuleEngine _ruleEngine = new();
    private readonly RecentAppTracker _recentApps = new();
    private readonly KeyboardHookService _keyboardHook = new();
    private readonly GlobalHotkeyService _globalHotkey = new();
    private readonly ActiveWindowService _activeWindow = new();
    private readonly StartupService _startup = new();
    private readonly GitHubUpdateChecker _updateChecker = new();
    private readonly PortableUpdateService _portableUpdate = new();
    private CancellationTokenSource? _updateCancellation;
    private readonly DispatcherTimer _activeAppTimer = new() { Interval = TimeSpan.FromSeconds(2) };
    private readonly DispatcherTimer _outputMeterTimer = new() { Interval = TimeSpan.FromMilliseconds(50) };
    private readonly string _packsRoot;
    private readonly Forms.NotifyIcon _trayIcon = new();
    private readonly List<Slider> _eqBandSliders = [];
    private readonly List<TextBlock> _eqBandValueTexts = [];
    private readonly List<ShapeRectangle> _leftOutputMeterBars = [];
    private readonly List<ShapeRectangle> _rightOutputMeterBars = [];
    private readonly List<string> _startupWarnings = [];
    private string? _globalHotkeyWarning;
    private readonly Dictionary<string, DateTimeOffset> _lastAcceptedKeyDownByCode = new(StringComparer.OrdinalIgnoreCase);
    private readonly DebouncedAsyncAction _settingsSaveQueue;
    private readonly WaveformPeakCache _waveformPeakCache = new();
    private AudioEngine? _audio;
    private AppSettings _settings = new();
    private RuntimePlaybackProfile _playbackProfile = RuntimePlaybackProfile.FromSettings(new AppSettings());
    private IReadOnlyList<SoundPackMetadata> _packs = [];
    private IReadOnlyDictionary<string, SoundPackMetadata> _packsById = new Dictionary<string, SoundPackMetadata>(StringComparer.OrdinalIgnoreCase);
    private HashSet<string> _releasePackIds = new(StringComparer.OrdinalIgnoreCase);
    private readonly HashSet<string> _waveformLoadsInFlight = new(StringComparer.OrdinalIgnoreCase);
    private readonly DispatcherTimer _packSearchTimer = new() { Interval = TimeSpan.FromMilliseconds(140) };
    private SoundPackMetadata? _enterDingPack;
    private SoundPackMetadata? _activePack;
    private string? _activatingPackId;
    private Task<bool> _packActivationTask = Task.FromResult(false);
    private HwndSource? _hotkeySource;
    private string? _currentProcessName;
    private string? _lastDetectedProcessName;
    private string? _lastRecordedProcessName;
    private string? _selectedPacksFolder;
    private bool _loading = true;
    private bool _exitRequested;
    private bool _shutdownCleanupStarted;
    private bool _shutdownCleanupComplete;
    private bool _packFiltersConfigured;
    private bool _refreshingPackLibrary;
    private bool _showingFavoritePacks;
    private bool _updatingAppRuleEditor;
    private bool _updatingKeyboardInspector;
    private string _selectedKeyboardCode = "Space";
    private KeyboardKeyFilter _keyboardFilter = KeyboardKeyFilter.All;
    private int _packActivationVersion;
    private string? _recordingHotkeyTarget;
    private string _latestReleaseUrl = GitHubUpdateChecker.ReleasesUrl;
    private string? _latestPortableZipUrl;
    private string? _latestPortableChecksumUrl;
    private Version? _latestReleaseVersion;
    private bool _updateCheckRunning;
    private PortableUpdateOutcome? _updateOutcome;
    private bool _updateInstallStarted;

    public MainWindow()
    {
        InitializeComponent();
        _settingsSaveQueue = new DebouncedAsyncAction(
            TimeSpan.FromMilliseconds(400),
            cancellationToken => _settingsService.SaveAsync(_settings, cancellationToken));
        BuildEqBandControls();
        BuildOutputMeterBars();
        _packsRoot = Path.Combine(PortableInstallation.RootDirectory, "assets", "packs");
        Loaded += MainWindow_Loaded;
        Closing += MainWindow_Closing;
        Deactivated += (_, _) => CancelHoverPreview();
        PreviewKeyDown += MainWindow_PreviewKeyDown;
        _keyboardHook.KeyPressed += KeyboardHook_KeyPressed;
        _keyboardHook.HandlerFaulted += (_, ex) =>
            (System.Windows.Application.Current as App)?.ErrorLog.TryWrite("Key handler failed", ex);
        _activeAppTimer.Tick += (_, _) => RefreshCurrentApp();
        _outputMeterTimer.Tick += (_, _) => RefreshOutputMeter();
        _packSearchTimer.Tick += PackSearchTimer_Tick;
    }

    private async void MainWindow_Loaded(object sender, RoutedEventArgs e)
    {
        _settings = await _settingsService.LoadAsync();
        await TrySaveSettingsAsync(() => _settingsService.SaveAsync(_settings));
        _settings.StartWithWindows = _startup.IsEnabled();
        RebuildPlaybackProfile();
        ConfigureAppRuleEditors();
        ConfigurePanControls();
        ConfigureEnterDingControls();
        ConfigureSampleVariationControls();
        ConfigureKeyboardRuleEditors();
        ConfigurePackFilters();
        TryStartAudio();
        await LoadPacksAsync();
        BuildKeyRules();
        ConfigureTray();
        BindSettingsToUi();
        ShowPage(LibraryPage);
        KeyboardHookStartResult keyboardHookStart = _keyboardHook.Start();
        if (!keyboardHookStart.Started)
        {
            AddStartupWarning(keyboardHookStart.ErrorMessage ?? "Keyboard hook unavailable.");
        }
        _activeAppTimer.Start();
        _outputMeterTimer.Start();
        _loading = false;
        ShowPage(LibraryPage);
        RefreshStatus();
        RefreshCurrentApp();
        RegisterGlobalHotkey();
        RefreshStartupWarnings();
        _updateOutcome = PortableUpdateOutcomes.ReadAndClear(PortableInstallation.RootDirectory);
        _ = CheckForUpdatesAsync();
        if (_updateOutcome is not null || System.Windows.Application.Current is App { RestoreRequested: true })
        {
            ShowFromTray();
        }
        else if (ShouldStartHiddenInTray())
        {
            HideToTray(showBalloon: false);
        }
        if (_updateOutcome is { Succeeded: false } outcome)
        {
            Forms.MessageBox.Show(outcome.Message, "SoundType Update", Forms.MessageBoxButtons.OK, Forms.MessageBoxIcon.Warning);
        }
    }

    private void KeyboardHook_KeyPressed(object? sender, KeyPressedEvent e)
    {
        RuntimePlaybackProfile profile = _playbackProfile;
        if (!e.IsRelease && ShouldDebounceKeyPress(e, profile))
        {
            return;
        }

        if (!e.IsRelease && profile.IgnoreKeyRepeats && e.IsRepeat)
        {
            return;
        }

        if (e.IsRelease && _releasePackIds.Count == 0)
        {
            return;
        }

        string? processName = _currentProcessName;
        PlaybackDecision decision = _ruleEngine.Decide(e.Key, processName, profile, _activePack);
        if (!decision.ShouldPlay || decision.SoundGroup is null)
        {
            return;
        }

        SoundPackMetadata? decisionPack = ResolveDecisionPack(decision.SoundPackId);
        if (e.IsRelease && !HasAnyReleaseGroup(decisionPack))
        {
            return;
        }

        // App rules can route to another pack; its own key overrides decide the group.
        string baseGroup = ReferenceEquals(decisionPack, _activePack)
            ? decision.SoundGroup
            : RuleEngine.ResolveGroup(e.Key, decisionPack);
        string? soundGroup = ResolveSoundGroupForEvent(decisionPack, baseGroup, e.IsRelease);
        if (soundGroup is null)
        {
            return;
        }

        _audio?.TryPlay(new PlaybackRequest
        {
            Key = e.Key,
            SoundGroup = soundGroup,
            SoundPackId = decision.SoundPackId,
            VolumeMultiplier = decision.VolumeMultiplier * profile.GetVolumeForGroup(baseGroup),
            ActiveProcessName = processName
        });

        if (!e.IsRelease && _settings.EnterDingEnabled && e.Key.Code.Equals("Enter", StringComparison.OrdinalIgnoreCase))
        {
            TryPlayEnterDing(e.Key, processName, decision.VolumeMultiplier);
        }
    }

    private SoundPackMetadata? ResolveDecisionPack(string? soundPackId)
    {
        if (!string.IsNullOrWhiteSpace(soundPackId) && _packsById.TryGetValue(soundPackId, out SoundPackMetadata? pack))
        {
            return pack;
        }

        return _activePack;
    }

    private static string? ResolveSoundGroupForEvent(SoundPackMetadata? pack, string baseGroup, bool isRelease)
    {
        if (!isRelease)
        {
            return baseGroup;
        }

        if (HasGroup(pack, $"{baseGroup}-release"))
        {
            return $"{baseGroup}-release";
        }

        return HasGroup(pack, "normal-release") ? "normal-release" : null;
    }

    private async Task LoadPacksAsync()
    {
        _waveformPeakCache.Clear();
        DirectorySizeCache.Clear();
        PreviewImageCache.Clear();
        IReadOnlyList<SoundPackMetadata> discoveredPacks = _packLoader.DiscoverPacks(_packsRoot);
        _enterDingPack = discoveredPacks.FirstOrDefault(pack =>
            pack.Id.Equals(EnterDingPackId, StringComparison.OrdinalIgnoreCase));
        TryLoadEnterDingPack();
        _packs = discoveredPacks
            .Where(pack => !HasTag(pack, "hidden") && !RetiredSoundPacks.IsRetired(pack.Id))
            .ToList();
        _packsById = _packs.ToDictionary(pack => pack.Id, StringComparer.OrdinalIgnoreCase);
        _releasePackIds = _packs
            .Where(HasAnyReleaseGroup)
            .Select(pack => pack.Id)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);
        RulePackComboBox.Items.Clear();
        SelectedKeyPackOverrideComboBox.Items.Clear();
        SelectedKeyPackOverrideComboBox.Items.Add("Default Pack");
        foreach (SoundPackMetadata pack in _packs)
        {
            RulePackComboBox.Items.Add(new PackListItem(pack));
            SelectedKeyPackOverrideComboBox.Items.Add(pack.Name);
        }
        SelectedKeyPackOverrideComboBox.SelectedIndex = 0;

        // Reopen on the pack the user last chose; fall back only if it was removed.
        RefreshPackLibrary(_packsById.ContainsKey(_settings.ActiveSoundPackId)
            ? _settings.ActiveSoundPackId
            : AppSettings.DefaultSoundPackId);

        PackListItem? selected = PacksList.SelectedItem as PackListItem;

        if (selected is not null)
        {
            await ActivatePackAsync(selected.Metadata);
            RulePackComboBox.SelectedItem ??= RulePackComboBox.Items
                .OfType<PackListItem>()
                .FirstOrDefault(item => item.Metadata.Id.Equals(selected.Metadata.Id, StringComparison.OrdinalIgnoreCase));
            PreloadRulePacksInBackground(selected.Metadata.Id);
        }
        else
        {
            PackValidationText.Text = "No sound packs were found. Run tools/generate-placeholder-sounds.ps1 from the repo root.";
            PackCountText.Text = "No packs available.";
            RefreshSelectedPackDetails(null);
        }
    }

    private void TryStartAudio()
    {
        try
        {
            _audio = new AudioEngine
            {
                MasterVolume = _settings.MasterVolume,
                PitchVariation = _settings.PitchVariation,
                SampleVariationMode = _settings.SampleVariationMode,
                SampleVariationAmount = _settings.SampleVariationAmount,
                Eq = _settings.Eq,
                Pan = _settings.Pan
            };
            if (!_audio.IsOutputAvailable)
            {
                AddStartupWarning(
                    $"Audio output unavailable ({_audio.LastOutputError ?? "no device"}). SoundType will retry when you type.");
            }
        }
        catch (Exception ex)
        {
            _audio = null;
            AddStartupWarning($"Audio unavailable: {ex.Message}");
        }
    }

    private void AddStartupWarning(string message)
    {
        if (_startupWarnings.Contains(message, StringComparer.OrdinalIgnoreCase))
        {
            return;
        }

        _startupWarnings.Add(message);
        RefreshStartupWarnings();
        RefreshStatus();
    }

    private void PacksList_PreviewMouseWheel(object sender, System.Windows.Input.MouseWheelEventArgs e)
    {
        // Scrolling itself is eased by SmoothScroll on the list's ScrollViewer.
        CancelHoverPreview();
    }

    private void RefreshStartupWarnings()
    {
        if (_startupWarnings.Count == 0 || PackValidationText is null)
        {
            return;
        }

        PackValidationText.Foreground = (MediaBrush)FindResource("WarningBrush");
        PackValidationText.Text = string.Join(Environment.NewLine, _startupWarnings);

        if (_trayIcon.Visible)
        {
            ShowTrayBalloon(_startupWarnings[^1]);
        }
    }

    private Task<bool> ActivatePackAsync(SoundPackMetadata pack)
    {
        if (_audio is not null && _packActivationTask.IsCompleted && ReferenceEquals(_activePack, pack))
            return Task.FromResult(true);

        if (!_packActivationTask.IsCompleted &&
            pack.Id.Equals(_activatingPackId, StringComparison.OrdinalIgnoreCase))
        {
            return _packActivationTask;
        }

        _activatingPackId = pack.Id;
        _packActivationTask = ActivatePackCoreAsync(pack);
        return _packActivationTask;
    }

    private async Task<bool> ActivatePackCoreAsync(SoundPackMetadata pack)
    {
        int activationVersion = Interlocked.Increment(ref _packActivationVersion);
        SoundPackValidationResult validation = _packLoader.Validate(pack);
        if (!validation.IsValid)
        {
            PackValidationText.Text = string.Join(Environment.NewLine, validation.Errors);
            PackValidationText.Foreground = (MediaBrush)FindResource("DangerBrush");
            return false;
        }

        if (_audio is null)
        {
            _activePack = pack;
            _settings.ActiveSoundPackId = pack.Id;
            PackValidationText.Foreground = (MediaBrush)FindResource("WarningBrush");
            PackValidationText.Text = $"{pack.Name} is selected, but audio is unavailable.";
            RefreshStatus();
            RefreshSettingsOverview();
            _ = SaveSettingsAsync();
            return false;
        }

        if (!_audio.SetActivePack(pack.Id))
        {
            PackValidationText.Foreground = (MediaBrush)FindResource("MutedTextBrush");
            PackValidationText.Text = $"Loading {pack.Name}...";
            LoadedSoundPack loadedPack;
            try
            {
                loadedPack = await Task.Run(() => _packLoader.Load(pack));
            }
            catch (Exception ex)
            {
                if (activationVersion == Volatile.Read(ref _packActivationVersion))
                {
                    ShowPackError(ex.Message);
                }

                return false;
            }

            if (activationVersion != Volatile.Read(ref _packActivationVersion))
            {
                return false;
            }

            _audio.LoadPack(loadedPack);
        }

        _activePack = pack;
        _settings.ActiveSoundPackId = pack.Id;
        PackValidationText.Foreground = (MediaBrush)FindResource("MutedTextBrush");
        PackValidationText.Text = $"{pack.Name} by {pack.Author} is active. {pack.Description}";
        RefreshWaveformPreview(pack);
        RefreshStatus();
        RefreshSelectedKeyInspector();
        RefreshSettingsOverview();
        _ = SaveSettingsAsync();
        return true;
    }

    private void TryPreloadPack(SoundPackMetadata pack)
    {
        if (_audio is null)
        {
            return;
        }

        try
        {
            if (_audio.TryGetLoadedPack(pack.Id, out _) || !_packLoader.Validate(pack).IsValid)
            {
                return;
            }

            _audio.LoadPack(_packLoader.Load(pack), makeActive: false);
        }
        catch
        {
            // Invalid packs stay visible with validation feedback when selected.
        }
    }

    private bool TryLoadEnterDingPack()
    {
        if (_audio is null || _enterDingPack is null)
        {
            return false;
        }

        if (_audio.TryGetLoadedPack(EnterDingPackId, out _))
        {
            return true;
        }

        try
        {
            if (!_packLoader.Validate(_enterDingPack).IsValid)
            {
                return false;
            }

            _audio.LoadPack(_packLoader.Load(_enterDingPack), makeActive: false);
            return true;
        }
        catch (Exception ex) when (ex is IOException or InvalidOperationException or InvalidDataException)
        {
            return false;
        }
    }

    private void TryPlayEnterDing(KeyIdentity key, string? processName, double volumeMultiplier)
    {
        if (!TryLoadEnterDingPack())
        {
            return;
        }

        string soundGroup = ResolveEnterDingSoundGroup(_settings.EnterDingSoundGroup);
        _audio?.TryPlay(new PlaybackRequest
        {
            Key = key,
            SoundGroup = soundGroup,
            SoundPackId = EnterDingPackId,
            VolumeMultiplier = Math.Clamp(volumeMultiplier * _settings.EnterDingVolume, 0.0, 1.0),
            ActiveProcessName = processName,
            BypassSoundShaping = true,
            UsePackSampleSelection = true,
            MinimumPlaybackInterval = EnterDingMinimumInterval,
            ThrottleKey = $"{EnterDingPackId}:{soundGroup}"
        });
    }

    private static string ResolveEnterDingSoundGroup(string? soundGroup) =>
        string.IsNullOrWhiteSpace(soundGroup) || soundGroup.Equals("random", StringComparison.OrdinalIgnoreCase)
            ? "enter"
            : soundGroup;

    private void PreloadRulePacksInBackground(string? activePackId)
    {
        HashSet<string> rulePackIds = _settings.AppRules
            .Where(rule => rule.Mode == AppRuleMode.UseSpecificPack && !string.IsNullOrWhiteSpace(rule.SoundPackId))
            .Select(rule => rule.SoundPackId!)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

        IReadOnlyList<SoundPackMetadata> rulePacks = _packs
            .Where(pack =>
                !pack.Id.Equals(activePackId, StringComparison.OrdinalIgnoreCase) &&
                rulePackIds.Contains(pack.Id))
            .ToList();

        _ = Task.Run(() =>
        {
            foreach (SoundPackMetadata pack in rulePacks)
            {
                TryPreloadPack(pack);
            }
        });
    }

    private void ConfigureAppRuleEditors()
    {
        _updatingAppRuleEditor = true;
        try
        {
            RuleModeComboBox.Items.Clear();
            RuleModeComboBox.Items.Add(new AppRuleModeOption(AppRuleMode.Disabled, "Disabled"));
            RuleModeComboBox.Items.Add(new AppRuleModeOption(AppRuleMode.Default, "Default"));
            RuleModeComboBox.Items.Add(new AppRuleModeOption(AppRuleMode.EnabledOnly, "Enabled Only"));
            RuleModeComboBox.Items.Add(new AppRuleModeOption(AppRuleMode.UseSpecificPack, "Use Specific Pack"));
            SelectRuleMode(AppRuleMode.Disabled);
            RuleVolumeSlider.Value = 1.0;
            RuleVolumeText.Text = "100%";
            RuleEnabledCheckBox.IsChecked = false;
        }
        finally
        {
            _updatingAppRuleEditor = false;
        }
    }

    private void ConfigurePanControls()
    {
        PanModeComboBox.Items.Clear();
        PanModeComboBox.Items.Add(new PanModeListItem(PanMode.KeyPosition, "Stereo"));
        PanModeComboBox.Items.Add(new PanModeListItem(PanMode.Random, "Random"));
    }

    private void ConfigureEnterDingControls()
    {
        EnterDingSoundComboBox.Items.Clear();
        foreach (EnterDingSoundListItem item in EnterDingSounds)
        {
            EnterDingSoundComboBox.Items.Add(item);
        }
    }

    private void ConfigureSampleVariationControls()
    {
        SampleVariationModeComboBox.Items.Clear();
        foreach (SampleVariationModeListItem item in SampleVariationModes)
        {
            SampleVariationModeComboBox.Items.Add(item);
        }
    }

    private void ConfigureKeyboardRuleEditors()
    {
        SelectedKeyGroupComboBox.Items.Clear();
        SelectedKeySoundSlotComboBox.Items.Clear();
        foreach (string group in new[] { "Normal", "Enter", "Space", "Backspace", "Tab" })
        {
            SelectedKeyGroupComboBox.Items.Add(group);
            SelectedKeySoundSlotComboBox.Items.Add(group);
        }

        SelectedKeyGroupComboBox.SelectedItem = "Space";
        SelectedKeySoundSlotComboBox.SelectedItem = "Space";
    }

    private void BuildEqBandControls()
    {
        EqBandsPanel.Children.Clear();
        _eqBandSliders.Clear();
        _eqBandValueTexts.Clear();

        for (int i = 0; i < EqSettings.BandCount; i++)
        {
            int bandIndex = i;
            TextBlock valueText = new()
            {
                HorizontalAlignment = System.Windows.HorizontalAlignment.Center,
                Foreground = (MediaBrush)FindResource("AccentHoverBrush"),
                FontWeight = FontWeights.Bold,
                FontSize = 12,
                Visibility = Visibility.Collapsed
            };

            Slider slider = new()
            {
                Style = (Style)FindResource("EqVerticalSliderStyle"),
                Minimum = -12,
                Maximum = 12,
                TickFrequency = 1,
                Margin = new Thickness(0, 10, 0, 10),
                Tag = bandIndex
            };
            slider.ValueChanged += EqSliderChanged;

            TextBlock labelText = new()
            {
                Text = FormatFrequency(EqSettings.Frequencies[i]),
                HorizontalAlignment = System.Windows.HorizontalAlignment.Center,
                Foreground = (MediaBrush)FindResource("MutedTextBrush"),
                FontWeight = FontWeights.SemiBold,
                FontSize = 12
            };

            StackPanel stack = new()
            {
                HorizontalAlignment = System.Windows.HorizontalAlignment.Center,
                VerticalAlignment = System.Windows.VerticalAlignment.Center
            };
            stack.Children.Add(valueText);
            stack.Children.Add(slider);
            stack.Children.Add(labelText);
            EqBandsPanel.Children.Add(stack);
            _eqBandSliders.Add(slider);
            _eqBandValueTexts.Add(valueText);
        }
    }

    private void BuildOutputMeterBars()
    {
        _leftOutputMeterBars.Clear();
        _rightOutputMeterBars.Clear();
        foreach (ShapeRectangle bar in LeftOutputMeterBars.Children.OfType<ShapeRectangle>())
        {
            _leftOutputMeterBars.Add(bar);
        }

        foreach (ShapeRectangle bar in RightOutputMeterBars.Children.OfType<ShapeRectangle>())
        {
            _rightOutputMeterBars.Add(bar);
        }

        RefreshOutputMeter();
    }

    private void ConfigurePackFilters()
    {
        if (_packFiltersConfigured)
        {
            return;
        }

        PackTypeComboBox.Items.Clear();
        PackTypeComboBox.Items.Add(PackFilter.All);
        PackTypeComboBox.Items.Add(PackFilter.Switches);
        PackTypeComboBox.Items.Add(PackFilter.Typewriters);
        PackTypeComboBox.Items.Add(PackFilter.Quiet);
        PackTypeComboBox.Items.Add(PackFilter.Digital);
        PackTypeComboBox.SelectedItem = PackFilter.All;
        PackSortComboBox.Items.Clear();
        foreach (string sort in PackSort.All)
        {
            PackSortComboBox.Items.Add(sort);
        }
        PackSortComboBox.SelectedItem = PackSort.ActiveFirst;
        PackSearchTextBox.Text = "";
        _packFiltersConfigured = true;
        RefreshPackCategoryButtons();
    }

    private void BindSettingsToUi()
    {
        _settings.Pan.Normalize();

        EnabledToggle.IsChecked = _settings.Enabled;
        MasterVolumeSlider.Value = _settings.MasterVolume;
        PitchVariationSlider.Value = Math.Round(_settings.PitchVariation * 100);
        SampleVariationModeComboBox.SelectedItem = SampleVariationModeComboBox.Items
            .OfType<SampleVariationModeListItem>()
            .FirstOrDefault(item => item.Mode == _settings.SampleVariationMode);
        SampleVariationSlider.Value = _settings.SampleVariationAmount;
        KeyDebounceSlider.Value = _settings.KeyDebounceMilliseconds;
        IgnoreRepeatsCheck.IsChecked = _settings.IgnoreKeyRepeats;
        EnterDingEnabledCheck.IsChecked = _settings.EnterDingEnabled;
        EnterDingVolumeSlider.Value = _settings.EnterDingVolume;
        EnterDingSoundComboBox.SelectedItem = EnterDingSoundComboBox.Items
            .OfType<EnterDingSoundListItem>()
            .FirstOrDefault(item => item.SoundGroup.Equals(_settings.EnterDingSoundGroup, StringComparison.OrdinalIgnoreCase))
            ?? EnterDingSoundComboBox.Items.OfType<EnterDingSoundListItem>().FirstOrDefault();
        MinimizeToTrayCheck.IsChecked = _settings.MinimizeToTray;
        StartWithWindowsCheck.IsChecked = _settings.StartWithWindows;
        StartHiddenInTrayCheck.IsChecked = _settings.StartHiddenInTray;
        EqEnabledCheck.IsChecked = _settings.Eq.Enabled;
        NormalVolumeSlider.Value = _settings.GroupVolumes.Normal;
        EnterVolumeSlider.Value = _settings.GroupVolumes.Enter;
        SpaceVolumeSlider.Value = _settings.GroupVolumes.Space;
        BackspaceVolumeSlider.Value = _settings.GroupVolumes.Backspace;
        TabVolumeSlider.Value = _settings.GroupVolumes.Tab;
        _settings.Eq.Normalize();
        for (int i = 0; i < _eqBandSliders.Count; i++)
        {
            _eqBandSliders[i].Value = _settings.Eq.GetBandGainDb(i);
        }

        PanEnabledCheck.IsChecked = _settings.Pan.Enabled;
        PanModeComboBox.SelectedItem = PanModeComboBox.Items
            .OfType<PanModeListItem>()
            .FirstOrDefault(item => item.Mode == _settings.Pan.Mode);
        PanStrengthSlider.Value = _settings.Pan.Strength;
        if (_audio is not null)
        {
            _audio.MasterVolume = _settings.MasterVolume;
            _audio.PitchVariation = _settings.PitchVariation;
            _audio.SampleVariationMode = _settings.SampleVariationMode;
            _audio.SampleVariationAmount = _settings.SampleVariationAmount;
            _audio.Eq = _settings.Eq;
            _audio.Pan = _settings.Pan;
        }
        RefreshAppRules();
        RefreshGroupVolumeText();
        RefreshEqText();
        RefreshSampleVariationText();
        RefreshPanText();
        RefreshTrayStatus();
        RefreshStartupStatus();
        RefreshHotkeySettingsText();
        RefreshEnterDingVolumeText();
        RefreshSettingsOverview();
        RefreshStatus();
        RefreshSelectedKeyInspector();
    }

    private void BuildKeyRules()
    {
        VisualKeyboard.SetExcludedKeys(_settings.ExcludedKeys);
        VisualKeyboard.SelectKey(_selectedKeyboardCode);
        ApplyKeyboardFilter();
        RefreshExcludedKeysText();
        RefreshSelectedKeyInspector();
    }

    private void RefreshAppRules()
    {
        string? selectedProcess = AppRulesList.SelectedItem is AppRuleListItem selectedItem
            ? selectedItem.ProcessName
            : null;
        IReadOnlyList<AppRule> allRules = GetAppRuleDisplayRules();
        IReadOnlyList<AppRule> displayRules = FilterAppRules(allRules);
        AppRulesList.Items.Clear();
        foreach (AppRule rule in displayRules)
        {
            AppRulesList.Items.Add(new AppRuleListItem(rule, _packsById));
        }

        int activeRules = allRules.Count(rule => rule.Mode != AppRuleMode.Disabled);
        RuleCountText.Text = allRules.Count.ToString();
        ActiveRulesText.Text = $"{activeRules} active";
        AppRuleSelectionText.Text = string.IsNullOrWhiteSpace(GetRuleSearchText())
            ? FormatRuleCount(allRules.Count)
            : $"{displayRules.Count} of {FormatRuleCount(allRules.Count)}";
        bool showEmptyState = displayRules.Count == 0;
        AppRulesList.Visibility = showEmptyState ? Visibility.Collapsed : Visibility.Visible;
        AppRulesEmptyState.Visibility = showEmptyState ? Visibility.Visible : Visibility.Collapsed;
        if (showEmptyState)
        {
            bool hasRules = allRules.Count > 0;
            AppRulesEmptyTitleText.Text = hasRules ? "No matching rules" : "No app rules yet";
            AppRulesEmptyDescriptionText.Text = hasRules
                ? "Clear the search field or try a different process, mode, or pack name."
                : "Create a rule for the current foreground app or type a process name in the editor.";
        }

        if (RuleSearchPlaceholderText is not null)
        {
            RuleSearchPlaceholderText.Visibility = string.IsNullOrWhiteSpace(GetRuleSearchText())
                ? Visibility.Visible
                : Visibility.Collapsed;
        }

        DefaultProfileText.Text = _activePack?.Name ?? "No pack selected";
        DefaultProfileTagText.Text = _activePack is null
            ? "Default"
            : new PackListItem(_activePack).TypeLabel;
        DefaultProfileImage.Source = _activePack is null ? null : CreatePackPreviewImageSource(_activePack);

        AppRulesList.SelectedItem = AppRulesList.Items
            .OfType<AppRuleListItem>()
            .FirstOrDefault(item => item.ProcessName.Equals(selectedProcess, StringComparison.OrdinalIgnoreCase));

        if (AppRulesList.SelectedItem is AppRuleListItem selected)
        {
            RuleEditorProcessText.Text = selected.ProcessName;
            ApplyRuleEditorIcon(selected.ProcessName);
        }
        else if (string.IsNullOrWhiteSpace(ProcessRuleTextBox.Text))
        {
            RuleEditorProcessText.Text = "New rule";
            ApplyRuleEditorIcon("");
        }
    }

    private bool ShouldDebounceKeyPress(KeyPressedEvent e, RuntimePlaybackProfile profile)
    {
        int debounceMilliseconds = profile.KeyDebounceMilliseconds;
        if (debounceMilliseconds <= 0)
        {
            _lastAcceptedKeyDownByCode[e.Key.Code] = e.Timestamp;
            return false;
        }

        if (_lastAcceptedKeyDownByCode.TryGetValue(e.Key.Code, out DateTimeOffset previous) &&
            e.Timestamp - previous < TimeSpan.FromMilliseconds(debounceMilliseconds))
        {
            return true;
        }

        _lastAcceptedKeyDownByCode[e.Key.Code] = e.Timestamp;
        return false;
    }

    private IReadOnlyList<AppRule> GetAppRuleDisplayRules() =>
        _settings.AppRules
            .Where(rule => !string.IsNullOrWhiteSpace(rule.ProcessName))
            .GroupBy(rule => rule.ProcessName, StringComparer.OrdinalIgnoreCase)
            .Select(group => group.Last())
            .OrderBy(rule => rule.ProcessName, StringComparer.OrdinalIgnoreCase)
            .ToList();

    private static string NormalizeRuleProcessName(string? processName)
    {
        if (string.IsNullOrWhiteSpace(processName))
        {
            return string.Empty;
        }

        string normalized = processName.Trim();
        return normalized.EndsWith(".exe", StringComparison.OrdinalIgnoreCase)
            ? normalized
            : $"{normalized}.exe";
    }

    private IReadOnlyList<AppRule> FilterAppRules(IReadOnlyList<AppRule> rules)
    {
        string query = GetRuleSearchText();
        if (string.IsNullOrWhiteSpace(query))
        {
            return rules;
        }

        return rules
            .Where(rule =>
                rule.ProcessName.Contains(query, StringComparison.OrdinalIgnoreCase) ||
                rule.Mode.ToString().Contains(query, StringComparison.OrdinalIgnoreCase) ||
                (!string.IsNullOrWhiteSpace(rule.SoundPackId) && ResolvePackDisplayName(rule.SoundPackId).Contains(query, StringComparison.OrdinalIgnoreCase)))
            .ToList();
    }

    private string GetRuleSearchText() =>
        RuleSearchTextBox is null ? string.Empty : RuleSearchTextBox.Text.Trim();

    private string ResolvePackDisplayName(string packId) =>
        _packsById.TryGetValue(packId, out SoundPackMetadata? pack) ? pack.Name : packId;

    private static string FormatRuleCount(int count) =>
        count == 1 ? "1 rule total" : $"{count} rules total";

    private void RefreshCurrentApp()
    {
        string? processName = _activeWindow.GetActiveProcessName();
        if (IsTrackableRecentProcess(processName))
        {
            _currentProcessName = processName;
            _lastDetectedProcessName = processName;
            if (!string.Equals(processName, _lastRecordedProcessName, StringComparison.OrdinalIgnoreCase))
            {
                _lastRecordedProcessName = processName;
                _recentApps.Record(processName);
                RefreshRecentApps();
            }
        }
        else
        {
            _currentProcessName = _lastDetectedProcessName;
        }

        string displayName = ResolveRulesPageForegroundDisplay(_currentProcessName);
        AppVisual currentAppVisual = AppVisual.ForProcess(displayName);
        CurrentAppIconText.Text = currentAppVisual.IconText;
        CurrentAppIconText.FontFamily = currentAppVisual.IconFontFamily;
        CurrentAppIconText.Foreground = currentAppVisual.IconForeground;
        CurrentAppIconImage.Source = currentAppVisual.IconSource;
        LastDetectedIconText.Text = currentAppVisual.IconText;
        LastDetectedIconText.FontFamily = currentAppVisual.IconFontFamily;
        LastDetectedIconText.Foreground = currentAppVisual.IconForeground;
        LastDetectedIconImage.Source = currentAppVisual.IconSource;
        CurrentAppText.Text = displayName;
        CurrentAppStatusText.Text = displayName.Equals("Unknown", StringComparison.OrdinalIgnoreCase) ? "Waiting for focus" : "Active now";
        LastDetectedAppText.Text = displayName;
        LastDetectedTimeText.Text = displayName.Equals("Unknown", StringComparison.OrdinalIgnoreCase) ? "No app detected" : "Updated just now";
        if (string.IsNullOrWhiteSpace(ProcessRuleTextBox.Text) && !displayName.Equals("Unknown", StringComparison.OrdinalIgnoreCase))
        {
            ProcessRuleTextBox.Text = displayName;
            RuleEditorProcessText.Text = displayName;
            ApplyRuleEditorIcon(displayName);
        }
    }

    private static string ResolveRulesPageForegroundDisplay(string? processName)
    {
        if (string.IsNullOrWhiteSpace(processName) ||
            processName.Equals("SoundType.exe", StringComparison.OrdinalIgnoreCase))
        {
            return "Unknown";
        }

        return processName;
    }

    private void RefreshStatus()
    {
        bool degraded = _settings.Enabled && _startupWarnings.Count > 0;
        StatusText.Text = !_settings.Enabled
            ? "Muted"
            : degraded
                ? "Needs attention"
                : "Active";
        StatusDot.Fill = (MediaBrush)FindResource(!_settings.Enabled || degraded ? "DangerBrush" : "AccentBrush");
        StatusText.Foreground = StatusDot.Fill;
        string statusDetails = _startupWarnings.Count > 0
            ? string.Join(Environment.NewLine, _startupWarnings)
            : _settings.Enabled ? "Listening for keyboard sounds." : "Keyboard sounds are muted.";
        StatusText.ToolTip = statusDetails;
        StatusDot.ToolTip = statusDetails;
        UpdateEnableButton();
        VolumeText.Text = $"{Math.Round(_settings.MasterVolume * 100)}%";
        PitchVariationText.Text = $"{Math.Round(PitchVariationSlider.Value)} st";
        RefreshKeyDebounceText();
        _trayIcon.Text = $"SoundType - {StatusText.Text}";
        if (_trayIcon.ContextMenuStrip?.Items["enabled"] is Forms.ToolStripMenuItem enabledItem)
        {
            enabledItem.Checked = _settings.Enabled;
        }

        if (_trayIcon.ContextMenuStrip?.Items["pack"] is Forms.ToolStripMenuItem packItem)
        {
            packItem.Text = $"Pack: {_activePack?.Name ?? "None"}";
        }

        if (KeyboardActivePackText is not null)
        {
            RefreshKeyboardActivePackSummary();
        }
    }

    private void RefreshTrayStatus()
    {
        TrayStatusText.Text = _settings.MinimizeToTray
            ? "Don't exit when the window is closed"
            : "Closing the window exits SoundType";
        RefreshTrayStartupIcons();
    }

    private void RefreshStartupStatus()
    {
        StartupStatusText.Foreground = (MediaBrush)FindResource(_settings.StartWithWindows ? "AccentHoverBrush" : "MutedTextBrush");
        StartupStatusText.Text = _settings.StartWithWindows ? "Enabled" : "Disabled";
        RefreshTrayStartupIcons();
    }

    private void RefreshTrayStartupIcons()
    {
        AnimateIconBrush(MinimizeToTrayIconPath, _settings.MinimizeToTray);
        AnimateIconBrush(HideToTrayIconPath, _settings.MinimizeToTray);
        AnimateIconBrush(StartWithWindowsIconPath, _settings.StartWithWindows);
        AnimateIconBrush(StartHiddenInTrayIconPath, _settings.StartHiddenInTray);
    }

    private static void AnimateIconBrush(TextBlock icon, bool enabled)
    {
        MediaColor target = enabled
            ? MediaColor.FromRgb(82, 226, 168)
            : MediaColor.FromRgb(167, 176, 184);
        MediaColor start = icon.Foreground is SolidColorBrush brush
            ? brush.Color
            : target;

        SolidColorBrush animatedBrush = new(start);
        icon.Foreground = animatedBrush;
        ColorAnimation animation = new(target, TimeSpan.FromMilliseconds(enabled ? 260 : 170))
        {
            EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut }
        };
        animatedBrush.BeginAnimation(SolidColorBrush.ColorProperty, animation);
    }

    private void RefreshSettingsOverview()
    {
        if (SettingsActivePackNameText is null)
        {
            return;
        }

        SoundPackMetadata? settingsDisplayPack = _activePack;
        PackListItem? settingsItem = settingsDisplayPack is null ? null : new(settingsDisplayPack);
        SettingsActivePackNameText.Text = settingsItem?.Name ?? "No pack selected";
        if (SettingsActivePackTypeText is not null)
        {
            SettingsActivePackTypeText.Text = settingsItem?.TypeLabel ?? "";
        }
        SettingsActivePackSizeText.Text = settingsItem?.DetailLine ?? "";
        SettingsActivePackPreviewImage.Source = settingsDisplayPack is null ? null : CreatePackPreviewImageSource(settingsDisplayPack);
        PacksFolderPathText.Text = _selectedPacksFolder ?? _packsRoot;
        SettingsPacksInstalledText.Text = _packs.Count.ToString();
    }

    // Pack list rows are rebuilt on every search keystroke; sizes only change when packs reload.
    private static readonly System.Collections.Concurrent.ConcurrentDictionary<string, long> DirectorySizeCache =
        new(StringComparer.OrdinalIgnoreCase);

    private static long GetDirectorySize(string folderPath) =>
        string.IsNullOrWhiteSpace(folderPath) ? 0 : DirectorySizeCache.GetOrAdd(folderPath, MeasureDirectorySize);

    private static long MeasureDirectorySize(string folderPath)
    {
        if (!Directory.Exists(folderPath))
        {
            return 0;
        }

        try
        {
            return Directory.EnumerateFiles(folderPath, "*", SearchOption.AllDirectories)
                .Sum(file => new FileInfo(file).Length);
        }
        catch (IOException)
        {
            return 0;
        }
        catch (UnauthorizedAccessException)
        {
            return 0;
        }
    }

    private static string FormatBytes(long bytes)
    {
        string[] units = ["B", "KB", "MB", "GB"];
        double value = bytes;
        int unit = 0;
        while (value >= 1024 && unit < units.Length - 1)
        {
            value /= 1024;
            unit++;
        }

        return unit == 0 ? $"{value:0} {units[unit]}" : $"{value:0.#} {units[unit]}";
    }

    private void SelectPackInLibrary(string packId)
    {
        PackListItem? selected = PacksList.Items
            .OfType<PackListItem>()
            .FirstOrDefault(item => item.Metadata.Id.Equals(packId, StringComparison.OrdinalIgnoreCase));
        if (selected is not null)
        {
            PacksList.SelectedItem = selected;
        }
    }

    private static bool ShouldStartHiddenInTray() =>
        Environment.GetCommandLineArgs().Any(arg =>
            arg.Equals("--tray", StringComparison.OrdinalIgnoreCase) ||
            arg.Equals("--hidden", StringComparison.OrdinalIgnoreCase) ||
            arg.Equals("--minimized", StringComparison.OrdinalIgnoreCase));

    private void UpdateEnableButton()
    {
        EnabledToggle.IsChecked = _settings.Enabled;
        EnabledToggle.Content = _settings.Enabled ? "Listening" : "Muted";
        EnabledToggle.Background = (MediaBrush)FindResource(_settings.Enabled ? "AccentSoftBrush" : "DisabledBackgroundBrush");
        EnabledToggle.BorderBrush = (MediaBrush)FindResource(_settings.Enabled ? "AccentBrush" : "ControlBorderBrush");
        EnabledToggle.Foreground = (MediaBrush)FindResource(_settings.Enabled ? "AccentHoverBrush" : "MutedTextBrush");
    }

    private void ShowLibrary_Click(object sender, RoutedEventArgs e) => ShowPage(LibraryPage);
    private void ShowAudio_Click(object sender, RoutedEventArgs e) => ShowPage(AudioPage);
    private void ShowKeyboard_Click(object sender, RoutedEventArgs e) => ShowPage(KeyboardPage);
    private void ShowRules_Click(object sender, RoutedEventArgs e) => ShowPage(RulesPage);
    private void ShowSettings_Click(object sender, RoutedEventArgs e) => ShowPage(SettingsPage);
    private void FocusNewRule_Click(object sender, RoutedEventArgs e)
    {
        ShowPage(RulesPage);
        AppRulesList.SelectedItem = null;
        RuleEditorProcessText.Text = string.IsNullOrWhiteSpace(ProcessRuleTextBox.Text)
            ? "New rule"
            : ProcessRuleTextBox.Text.Trim();
        ProcessRuleTextBox.Focus();
    }

    private void DetectCurrentApp_Click(object sender, RoutedEventArgs e)
    {
        RefreshCurrentApp();
        if (!string.IsNullOrWhiteSpace(_currentProcessName))
        {
            ProcessRuleTextBox.Text = _currentProcessName;
            RuleEditorProcessText.Text = _currentProcessName;
        }

        ShowPage(RulesPage);
        ProcessRuleTextBox.Focus();
    }

    private void ShowPage(FrameworkElement activePage)
    {
        FrameworkElement[] pages =
        [
            LibraryPage,
            AudioPage,
            KeyboardPage,
            RulesPage,
            SettingsPage,
        ];

        bool wasVisible = activePage.Visibility == Visibility.Visible;
        foreach (FrameworkElement page in pages)
        {
            page.Visibility = ReferenceEquals(page, activePage) ? Visibility.Visible : Visibility.Collapsed;
        }

        UpdateNavigationState(activePage);
        UpdateShellLayout(activePage);
        UpdateHeaderText(activePage);
        if (!wasVisible)
        {
            AnimatePageEntrance(activePage);
            AnimateHeaderEntrance();
        }
    }

    private void UpdateShellLayout(FrameworkElement activePage)
    {
        Sidebar.Visibility = Visibility.Visible;
        SidebarColumn.Width = new GridLength(320);
        Grid.SetColumn(PageHost, 1);
        Grid.SetColumnSpan(PageHost, 1);
    }

    private void AnimatePageEntrance(FrameworkElement page)
    {
        page.BeginAnimation(OpacityProperty, null);
        page.RenderTransform = new TranslateTransform(0, 10);
        page.Opacity = 0;

        CubicEase ease = new() { EasingMode = EasingMode.EaseOut };
        page.BeginAnimation(OpacityProperty, new DoubleAnimation
        {
            From = 0,
            To = 1,
            Duration = TimeSpan.FromMilliseconds(190),
            EasingFunction = ease
        });

        if (page.RenderTransform is TranslateTransform translate)
        {
            translate.BeginAnimation(TranslateTransform.YProperty, new DoubleAnimation
            {
                From = 10,
                To = 0,
                Duration = TimeSpan.FromMilliseconds(220),
                EasingFunction = ease
            });
        }
    }

    private void AnimateHeaderEntrance()
    {
        AnimateHeaderElement(PageTitleText, 0);
        AnimateHeaderElement(PageSubtitleText, 35);

        foreach (FrameworkElement actionGroup in new[] { LibraryHeaderActions, AudioHeaderActions, KeyboardHeaderActions, RulesHeaderActions, SettingsHeaderActions })
        {
            if (actionGroup.Visibility == Visibility.Visible)
            {
                AnimateHeaderElement(actionGroup, 55);
            }
        }
    }

    private static void AnimateHeaderElement(FrameworkElement element, int delayMs)
    {
        element.BeginAnimation(OpacityProperty, null);
        element.RenderTransform = new TranslateTransform(0, 4);
        element.Opacity = 0;

        CubicEase ease = new() { EasingMode = EasingMode.EaseOut };
        element.BeginAnimation(OpacityProperty, new DoubleAnimation
        {
            From = 0,
            To = 1,
            BeginTime = TimeSpan.FromMilliseconds(delayMs),
            Duration = TimeSpan.FromMilliseconds(160),
            EasingFunction = ease
        });

        if (element.RenderTransform is TranslateTransform translate)
        {
            translate.BeginAnimation(TranslateTransform.YProperty, new DoubleAnimation
            {
                From = 4,
                To = 0,
                BeginTime = TimeSpan.FromMilliseconds(delayMs),
                Duration = TimeSpan.FromMilliseconds(180),
                EasingFunction = ease
            });
        }
    }

    private void UpdateHeaderText(FrameworkElement activePage)
    {
        CancelHoverPreview();
        bool isKeyboardPage = ReferenceEquals(activePage, KeyboardPage);
        bool isRulesPage = ReferenceEquals(activePage, RulesPage);
        bool isAudioPage = ReferenceEquals(activePage, AudioPage);
        bool isSettingsPage = ReferenceEquals(activePage, SettingsPage);
        foreach (FrameworkElement actionGroup in new[] { LibraryHeaderActions, AudioHeaderActions, KeyboardHeaderActions, RulesHeaderActions, SettingsHeaderActions })
        {
            actionGroup.Visibility = Visibility.Collapsed;
            actionGroup.Opacity = 1;
        }
        LibraryViewTabs.Visibility = Visibility.Collapsed;
        PageSubtitleText.Visibility = Visibility.Visible;

        if (ReferenceEquals(activePage, LibraryPage))
        {
            LibraryHeaderActions.Visibility = Visibility.Visible;
        }
        else if (isAudioPage)
        {
            AudioHeaderActions.Visibility = Visibility.Visible;
        }
        else if (isKeyboardPage)
        {
            KeyboardHeaderActions.Visibility = Visibility.Visible;
        }
        else if (isRulesPage)
        {
            RulesHeaderActions.Visibility = Visibility.Visible;
        }
        else if (isSettingsPage)
        {
            SettingsHeaderActions.Visibility = Visibility.Visible;
        }

        if (ReferenceEquals(activePage, LibraryPage))
        {
            PageTitleText.Text = "Library";
            PageSubtitleText.Visibility = Visibility.Collapsed;
            LibraryViewTabs.Visibility = Visibility.Visible;
            RefreshLibraryViewButtons();
            return;
        }

        if (isAudioPage)
        {
            PageTitleText.Text = "Audio Effects";
            PageSubtitleText.Text = "Tune playback";
            PageSubtitleText.Margin = new Thickness(28, 6, 0, 0);
            return;
        }

        if (isKeyboardPage)
        {
            PageTitleText.Text = "Keyboard Rules";
            PageSubtitleText.Text = "Choose which keys make sound.";
            PageSubtitleText.Margin = new Thickness(28, 6, 0, 0);
            return;
        }

        if (isRulesPage)
        {
            PageTitleText.Text = "App Rules";
            PageSubtitleText.Text = "Per-app sound profiles";
            PageSubtitleText.Margin = new Thickness(28, 6, 0, 0);
            return;
        }

        PageTitleText.Text = "Settings";
        PageSubtitleText.Text = "Preferences";
        PageSubtitleText.Margin = new Thickness(28, 6, 0, 0);
    }

    private void UpdateNavigationState(FrameworkElement activePage)
    {
        (System.Windows.Controls.Button Button, FrameworkElement Page)[] nav =
        [
            (LibraryNavButton, LibraryPage),
            (AudioNavButton, AudioPage),
            (KeyboardNavButton, KeyboardPage),
            (RulesNavButton, RulesPage),
            (SettingsNavButton, SettingsPage)
        ];

        foreach ((System.Windows.Controls.Button button, FrameworkElement page) in nav)
        {
            bool selected = ReferenceEquals(page, activePage);
            button.Background = selected ? (MediaBrush)FindResource("PanelElevatedBrush") : System.Windows.Media.Brushes.Transparent;
            button.BorderBrush = selected ? (MediaBrush)FindResource("ControlBorderBrush") : System.Windows.Media.Brushes.Transparent;
            button.Foreground = (MediaBrush)FindResource("TextBrush");
            button.Tag = (MediaBrush)FindResource(selected ? "AccentBrush" : "TextBrush");
        }
    }

    private void ShellDrag_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        if (IsInteractiveElement(e.OriginalSource as DependencyObject))
        {
            return;
        }

        if (e.ClickCount == 2)
        {
            ToggleWindowMaximized();
            return;
        }

        if (e.ButtonState == MouseButtonState.Pressed)
        {
            DragMove();
        }
    }

    private void CloseDot_Click(object sender, RoutedEventArgs e) => Close();

    private void MinimizeDot_Click(object sender, RoutedEventArgs e) => WindowState = WindowState.Minimized;

    private void MaximizeDot_Click(object sender, RoutedEventArgs e) => ToggleWindowMaximized();

    private void ToggleWindowMaximized() =>
        WindowState = WindowState == WindowState.Maximized ? WindowState.Normal : WindowState.Maximized;

    private static bool IsInteractiveElement(DependencyObject? source)
    {
        while (source is not null)
        {
            if (source is System.Windows.Controls.Primitives.ButtonBase or
                System.Windows.Controls.Primitives.TextBoxBase or
                Selector or
                System.Windows.Controls.Primitives.RangeBase or
                System.Windows.Controls.Primitives.ScrollBar)
            {
                return true;
            }

            source = VisualTreeHelper.GetParent(source);
        }

        return false;
    }

    private void RegisterGlobalHotkey()
    {
        string? previousWarning = _globalHotkeyWarning;
        if (previousWarning is not null) _startupWarnings.Remove(previousWarning);
        _globalHotkeyWarning = null;
        string hotkeyText = string.IsNullOrWhiteSpace(_settings.GlobalToggleHotkey)
            ? HotkeyGesture.DefaultText
            : _settings.GlobalToggleHotkey;
        if (!HotkeyGesture.TryParse(hotkeyText, out HotkeyGesture gesture))
        {
            _settings.GlobalToggleHotkey = HotkeyGesture.DefaultText;
            gesture = HotkeyGesture.Default;
            ShowTrayBalloon($"Invalid global hotkey. Using {HotkeyGesture.DefaultText}.");
            _ = SaveSettingsAsync();
        }

        IntPtr windowHandle = new WindowInteropHelper(this).Handle;
        if (_hotkeySource is null)
        {
            _hotkeySource = HwndSource.FromHwnd(windowHandle);
            _hotkeySource?.AddHook(WndProc);
        }

        if (!_globalHotkey.TryRegister(windowHandle, ToggleHotkeyId, gesture, out string? errorMessage))
        {
            _globalHotkeyWarning = errorMessage ?? "Global hotkey unavailable.";
            AddStartupWarning(_globalHotkeyWarning);
        }
        else
        {
            if (previousWarning is not null && _startupWarnings.Count == 0 &&
                PackValidationText.Text.Contains(previousWarning, StringComparison.Ordinal))
            {
                PackValidationText.Foreground = (MediaBrush)FindResource("MutedTextBrush");
                PackValidationText.Text = _activePack is null ? "No active sound pack." :
                    $"{_activePack.Name} by {_activePack.Author} is active. {_activePack.Description}";
            }
            RefreshStartupWarnings();
            RefreshStatus();
        }
    }

    private IntPtr WndProc(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam, ref bool handled)
    {
        if (msg == GlobalHotkeyService.WmHotkey && wParam.ToInt32() == ToggleHotkeyId)
        {
            handled = true;
            ToggleEnabledFromHotkey();
        }

        return IntPtr.Zero;
    }

    private async void ToggleEnabledFromHotkey()
    {
        _settings.Enabled = !_settings.Enabled;
        EnabledToggle.IsChecked = _settings.Enabled;
        RefreshStatus();
        ShowTrayBalloon(_settings.Enabled ? "SoundType enabled" : "SoundType muted");
        await SaveSettingsAsync();
    }

    private void MainWindow_PreviewKeyDown(object sender, System.Windows.Input.KeyEventArgs e)
    {
        if (_recordingHotkeyTarget is not null)
        {
            CaptureHotkeyFromKeyDown(e);
            return;
        }

        if (IsInteractiveElement(Keyboard.FocusedElement as DependencyObject))
        {
            return;
        }

        if (MatchesHotkey(_settings.PreviewNormalHotkey, e))
        {
            PreviewPackGroup("normal");
            e.Handled = true;
            return;
        }

        if (MatchesHotkey(_settings.NextPackHotkey, e))
        {
            _ = ActivateAdjacentPackAsync(1);
            e.Handled = true;
            return;
        }

        if (MatchesHotkey(_settings.PreviousPackHotkey, e))
        {
            _ = ActivateAdjacentPackAsync(-1);
            e.Handled = true;
        }
    }

    private async Task ActivateAdjacentPackAsync(int direction)
    {
        if (_packs.Count == 0)
        {
            return;
        }

        string? currentId = _activePack?.Id ?? (PacksList.SelectedItem as PackListItem)?.Metadata.Id;
        int currentIndex = -1;
        for (int i = 0; i < _packs.Count; i++)
        {
            if (_packs[i].Id.Equals(currentId, StringComparison.OrdinalIgnoreCase))
            {
                currentIndex = i;
                break;
            }
        }
        int nextIndex = currentIndex < 0
            ? 0
            : (currentIndex + direction + _packs.Count) % _packs.Count;
        SoundPackMetadata nextPack = _packs[nextIndex];

        PackListItem? visibleItem = PacksList.Items
            .OfType<PackListItem>()
            .FirstOrDefault(item => item.Metadata.Id.Equals(nextPack.Id, StringComparison.OrdinalIgnoreCase));
        if (visibleItem is not null)
        {
            PacksList.SelectedItem = visibleItem;
            PacksList.ScrollIntoView(visibleItem);
        }

        await ActivatePackAsync(nextPack);
        RefreshSelectedPackDetails(nextPack);
    }

    private void StartHotkeyRecording_Click(object sender, RoutedEventArgs e)
    {
        if (sender is not System.Windows.Controls.Button button || button.Tag is not string target)
        {
            return;
        }

        _recordingHotkeyTarget = target;
        RefreshHotkeySettingsText(recordingTarget: target);
        button.Content = "Press keys";
        Focus();
    }

    private void CaptureHotkeyFromKeyDown(System.Windows.Input.KeyEventArgs e)
    {
        e.Handled = true;
        Key key = NormalizeShortcutKey(e);
        if (key == Key.Escape)
        {
            _recordingHotkeyTarget = null;
            RefreshHotkeySettingsText();
            return;
        }

        if (IsModifierKey(key))
        {
            return;
        }

        ModifierKeys modifiers = Keyboard.Modifiers;
        string shortcutText = FormatShortcut(modifiers, key);
        if (_recordingHotkeyTarget == HotkeyTargetToggleListening &&
            !HasShortcutModifier(modifiers))
        {
            ToggleListeningHotkeyText.Text = "Add Ctrl / Alt / Shift";
            return;
        }

        switch (_recordingHotkeyTarget)
        {
            case HotkeyTargetToggleListening:
                _settings.GlobalToggleHotkey = shortcutText;
                RegisterGlobalHotkey();
                break;
            case HotkeyTargetPreviewNormal:
                _settings.PreviewNormalHotkey = shortcutText;
                break;
            case HotkeyTargetNextPack:
                _settings.NextPackHotkey = shortcutText;
                break;
            case HotkeyTargetPreviousPack:
                _settings.PreviousPackHotkey = shortcutText;
                break;
        }

        _recordingHotkeyTarget = null;
        RefreshHotkeySettingsText();
        _ = SaveSettingsAsync();
    }

    private void RestoreHotkeys_Click(object sender, RoutedEventArgs e)
    {
        _recordingHotkeyTarget = null;
        _settings.GlobalToggleHotkey = HotkeyGesture.DefaultText;
        _settings.PreviewNormalHotkey = "Space";
        _settings.NextPackHotkey = "Ctrl+Alt+Right";
        _settings.PreviousPackHotkey = "Ctrl+Alt+Left";
        RegisterGlobalHotkey();
        RefreshHotkeySettingsText();
        _ = SaveSettingsAsync();
    }

    private void RefreshHotkeySettingsText(string? recordingTarget = null)
    {
        if (ToggleListeningHotkeyText is null)
        {
            return;
        }

        ToggleListeningHotkeyText.Text = recordingTarget == HotkeyTargetToggleListening ? "Press shortcut" : NormalizeShortcutText(_settings.GlobalToggleHotkey, HotkeyGesture.DefaultText);
        PreviewNormalHotkeyText.Text = recordingTarget == HotkeyTargetPreviewNormal ? "Press shortcut" : NormalizeShortcutText(_settings.PreviewNormalHotkey, "Space");
        NextPackHotkeyText.Text = recordingTarget == HotkeyTargetNextPack ? "Press shortcut" : NormalizeShortcutText(_settings.NextPackHotkey, "Ctrl+Alt+Right");
        PreviousPackHotkeyText.Text = recordingTarget == HotkeyTargetPreviousPack ? "Press shortcut" : NormalizeShortcutText(_settings.PreviousPackHotkey, "Ctrl+Alt+Left");

        ToggleListeningHotkeyRecordButton.Content = recordingTarget == HotkeyTargetToggleListening ? "Listening" : "Record";
        PreviewNormalHotkeyRecordButton.Content = recordingTarget == HotkeyTargetPreviewNormal ? "Listening" : "Record";
        NextPackHotkeyRecordButton.Content = recordingTarget == HotkeyTargetNextPack ? "Listening" : "Record";
        PreviousPackHotkeyRecordButton.Content = recordingTarget == HotkeyTargetPreviousPack ? "Listening" : "Record";
    }

    private static string NormalizeShortcutText(string? value, string fallback) =>
        string.IsNullOrWhiteSpace(value) ? fallback : value.Trim();

    private static bool MatchesHotkey(string? shortcutText, System.Windows.Input.KeyEventArgs e)
    {
        if (string.IsNullOrWhiteSpace(shortcutText))
        {
            return false;
        }

        Key key = NormalizeShortcutKey(e);
        if (IsModifierKey(key))
        {
            return false;
        }

        return string.Equals(FormatShortcut(Keyboard.Modifiers, key), shortcutText.Trim(), StringComparison.OrdinalIgnoreCase);
    }

    private static string FormatShortcut(ModifierKeys modifiers, Key key)
    {
        List<string> parts = [];
        if (modifiers.HasFlag(ModifierKeys.Control)) parts.Add("Ctrl");
        if (modifiers.HasFlag(ModifierKeys.Alt)) parts.Add("Alt");
        if (modifiers.HasFlag(ModifierKeys.Shift)) parts.Add("Shift");
        if (modifiers.HasFlag(ModifierKeys.Windows)) parts.Add("Win");
        parts.Add(FormatKeyName(key));
        return string.Join("+", parts);
    }

    private static string FormatKeyName(Key key) =>
        key switch
        {
            Key.Return => "Enter",
            Key.Prior => "PageUp",
            Key.Next => "PageDown",
            Key.Back => "Backspace",
            Key.OemPlus => "Plus",
            Key.OemMinus => "Minus",
            _ => new KeyConverter().ConvertToInvariantString(key) ?? key.ToString()
        };

    private static Key NormalizeShortcutKey(System.Windows.Input.KeyEventArgs e) =>
        e.Key switch
        {
            Key.System => e.SystemKey,
            Key.ImeProcessed => e.ImeProcessedKey,
            Key.DeadCharProcessed => e.DeadCharProcessedKey,
            _ => e.Key
        };

    private static bool HasShortcutModifier(ModifierKeys modifiers) =>
        (modifiers & (ModifierKeys.Control | ModifierKeys.Alt | ModifierKeys.Shift | ModifierKeys.Windows)) != ModifierKeys.None;

    private static bool IsModifierKey(Key key) =>
        key is Key.LeftCtrl or Key.RightCtrl
            or Key.LeftAlt or Key.RightAlt
            or Key.LeftShift or Key.RightShift
            or Key.LWin or Key.RWin
            or Key.System;

    private void ShowTrayBalloon(string message)
    {
        if (_trayIcon.Visible)
        {
            _trayIcon.ShowBalloonTip(1200, "SoundType", message, Forms.ToolTipIcon.Info);
        }
    }

    private async Task SaveSettingsAsync()
    {
        if (_loading)
        {
            return;
        }

        RebuildPlaybackProfile();
        _settingsSaveQueue.Schedule();
        await Task.CompletedTask;
    }

    private void RebuildPlaybackProfile() =>
        _playbackProfile = RuntimePlaybackProfile.FromSettings(_settings);

    private void ConfigureTray()
    {
        Forms.ContextMenuStrip menu = new();
        Forms.ToolStripMenuItem title = new("SoundType") { Enabled = false };
        Forms.ToolStripMenuItem pack = new("Pack: None") { Name = "pack", Enabled = false };
        Forms.ToolStripMenuItem update = new("Install update") { Name = "update", Visible = false };
        update.Click += async (_, _) => await StartPortableUpdateAsync();
        Forms.ToolStripMenuItem enabled = new("Enabled") { Name = "enabled", Checked = _settings.Enabled, CheckOnClick = true };
        enabled.Click += async (_, _) =>
        {
            _settings.Enabled = enabled.Checked;
            EnabledToggle.IsChecked = _settings.Enabled;
            RefreshStatus();
            await SaveSettingsAsync();
        };

        Forms.ToolStripMenuItem open = new("Open SoundType");
        open.Click += (_, _) => ShowFromTray();

        Forms.ToolStripMenuItem hide = new("Hide to tray");
        hide.Click += (_, _) => HideToTray(showBalloon: false);

        Forms.ToolStripMenuItem exit = new("Exit");
        exit.Click += (_, _) =>
        {
            _exitRequested = true;
            Close();
        };

        menu.Items.Add(title);
        menu.Items.Add(pack);
        menu.Items.Add(update);
        menu.Items.Add(new Forms.ToolStripSeparator());
        menu.Items.Add(open);
        menu.Items.Add(hide);
        menu.Items.Add(enabled);
        menu.Items.Add(new Forms.ToolStripSeparator());
        menu.Items.Add(exit);

        _trayIcon.Icon = CreateTrayIcon();
        _trayIcon.ContextMenuStrip = menu;
        _trayIcon.Visible = true;
        _trayIcon.DoubleClick += (_, _) => ShowFromTray();
    }

    private async Task CheckForUpdatesAsync()
    {
        if (_updateInstallStarted || _updateCheckRunning) return;
        _updateCheckRunning = true;
        UpdateAvailableButton.IsEnabled = false;
        UpdateStatusText.Text = "Checking for updates…";
        Version currentVersion = Assembly.GetExecutingAssembly().GetName().Version ?? new Version(1, 0, 0);
        try
        {
            UpdateCheckResult result = await _updateChecker.CheckLatestReleaseAsync(currentVersion);
            _latestReleaseUrl = result.ReleaseUrl;
            _latestPortableZipUrl = result.UpdateAvailable ? result.PortableZipUrl : null;
            _latestPortableChecksumUrl = result.UpdateAvailable ? result.PortableChecksumUrl : null;
            _latestReleaseVersion = result.UpdateAvailable ? result.LatestVersion : null;
            UpdateButtonLabel.Text = result.UpdateAvailable ? "Install update" : "Check for updates";
            string outcomeText = _updateOutcome is null ? "" : _updateOutcome.Succeeded
                ? $"Updated to {currentVersion.ToString(3)}. " : "Update failed. ";
            UpdateStatusText.Text = outcomeText + result.StatusMessage;
            UpdateAvailableButton.Visibility = Visibility.Visible;
            UpdateAvailableButton.ToolTip = result.UpdateAvailable
                ? $"Install {result.LatestTag}. SoundType will restart and keep your settings and custom packs."
                : "Check for updates";
            if (_trayIcon.ContextMenuStrip?.Items["update"] is Forms.ToolStripMenuItem updateItem)
            {
                updateItem.Visible = result.UpdateAvailable;
                updateItem.Text = $"Install update ({result.LatestTag})";
            }
        }
        finally
        {
            _updateCheckRunning = false;
            UpdateAvailableButton.IsEnabled = true;
        }
    }

    private static System.Drawing.Icon CreateTrayIcon()
    {
        string iconPath = Path.Combine(PortableInstallation.RootDirectory, "Assets", "SoundType.ico");
        return File.Exists(iconPath)
            ? new System.Drawing.Icon(iconPath)
            : System.Drawing.SystemIcons.Application;
    }

    internal void RestoreForLaunch()
    {
        // Startup may still be loading packs; the app also checks RestoreRequested when ready.
        if (!_loading) ShowFromTray();
    }

    private void ShowFromTray()
    {
        Show();
        ShowInTaskbar = true;
        WindowState = WindowState.Normal;
        Activate();
        RefreshTrayStatus();
    }

    private void HideToTray(bool showBalloon = true)
    {
        CancelHoverPreview();
        ShowInTaskbar = false;
        Hide();
        RefreshTrayStatus();
        if (showBalloon)
        {
            ShowTrayBalloon("SoundType is still running in the tray.");
        }
    }

    private void EnabledToggle_Click(object sender, RoutedEventArgs e)
    {
        if (_loading) return;
        _settings.Enabled = EnabledToggle.IsChecked == true;
        RefreshStatus();
        _ = SaveSettingsAsync();
    }

    private void MasterVolumeSlider_ValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
    {
        if (_loading) return;
        _settings.MasterVolume = Math.Clamp(MasterVolumeSlider.Value, 0.0, 1.0);
        if (_audio is not null)
        {
            _audio.MasterVolume = _settings.MasterVolume;
        }
        RefreshStatus();
        _ = SaveSettingsAsync();
    }

    private void PitchVariationSlider_ValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
    {
        if (_loading) return;
        _settings.PitchVariation = Math.Clamp(Math.Abs(PitchVariationSlider.Value) / 100.0, 0.0, 0.12);
        if (_audio is not null)
        {
            _audio.PitchVariation = _settings.PitchVariation;
        }
        RefreshStatus();
        _ = SaveSettingsAsync();
    }

    private void PacksList_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        RefreshSelectedPackDetails((PacksList.SelectedItem as PackListItem)?.Metadata);
        if (_loading || _refreshingPackLibrary) return;
        if (PacksList.SelectedItem is PackListItem item)
        {
            _ = ActivatePackAsync(item.Metadata);
        }
    }

    private void PackSearchTextBox_TextChanged(object sender, TextChangedEventArgs e)
    {
        UpdatePackSearchPlaceholder();

        if (_loading) return;
        // Rebuild once typing pauses rather than on every keystroke.
        _packSearchTimer.Stop();
        _packSearchTimer.Start();
    }

    private void PackSearchTimer_Tick(object? sender, EventArgs e)
    {
        _packSearchTimer.Stop();
        RefreshPackLibrary();
    }

    private async void PackSearchTextBox_PreviewKeyDown(object sender, System.Windows.Input.KeyEventArgs e)
    {
        if (e.Key == Key.Enter)
        {
            e.Handled = true;
            if (_packSearchTimer.IsEnabled)
            {
                PackSearchTimer_Tick(null, EventArgs.Empty);
            }

            if (PacksList.Items.Count > 0 && PacksList.Items[0] is PackListItem first)
            {
                await SelectAndActivatePackAsync(first);
            }
        }
        else if (e.Key == Key.Down && PacksList.Items.Count > 0)
        {
            e.Handled = true;
            PacksList.SelectedItem ??= PacksList.Items[0];
            (PacksList.ItemContainerGenerator.ContainerFromItem(PacksList.SelectedItem) as ListBoxItem)?.Focus();
        }
    }

    private void PackSearchTextBox_FocusChanged(object sender, RoutedEventArgs e) =>
        UpdatePackSearchPlaceholder();

    private void UpdatePackSearchPlaceholder()
    {
        PackSearchPlaceholder.Visibility =
            string.IsNullOrWhiteSpace(PackSearchTextBox.Text) && !PackSearchTextBox.IsKeyboardFocused
                ? Visibility.Visible
                : Visibility.Collapsed;
    }

    private void ClearPackSearch_Click(object sender, RoutedEventArgs e)
    {
        e.Handled = true;
        PackSearchTextBox.Clear();
        PackSearchTextBox.Focus();
    }

    private void PackTypeComboBox_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_loading) return;
        RefreshPackCategoryButtons();
        RefreshPackLibrary();
    }

    private void PackSortComboBox_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_loading || !_packFiltersConfigured) return;
        RefreshPackLibrary();
    }

    private void AllPacksCategory_Click(object sender, RoutedEventArgs e) =>
        SetPackFilter(PackFilter.All);

    private void MechanicalCategory_Click(object sender, RoutedEventArgs e) =>
        SetPackFilter(PackFilter.Switches);

    private void TypewriterCategory_Click(object sender, RoutedEventArgs e) =>
        SetPackFilter(PackFilter.Typewriters);

    private void QuietCategory_Click(object sender, RoutedEventArgs e) =>
        SetPackFilter(PackFilter.Quiet);

    private void DigitalCategory_Click(object sender, RoutedEventArgs e) =>
        SetPackFilter(PackFilter.Digital);

    private void BrowsePacksViewButton_Click(object sender, RoutedEventArgs e)
    {
        e.Handled = true;
        SetLibraryFavoritesView(false);
    }

    private void FavoritePacksViewButton_Click(object sender, RoutedEventArgs e)
    {
        e.Handled = true;
        SetLibraryFavoritesView(true);
    }

    private void SetLibraryFavoritesView(bool showFavorites)
    {
        if (_showingFavoritePacks == showFavorites)
        {
            RefreshPackLibrary();
            return;
        }

        _showingFavoritePacks = showFavorites;
        RefreshLibraryViewButtons();
        RefreshPackLibrary();
    }

    private void SelectedPackFavoriteButton_Click(object sender, RoutedEventArgs e)
    {
        e.Handled = true;
        if (PacksList.SelectedItem is not PackListItem item)
        {
            return;
        }

        ToggleFavoritePack(item.Metadata);
    }

    private void PackRowFavoriteButton_Click(object sender, RoutedEventArgs e)
    {
        e.Handled = true;
        if (sender is not System.Windows.Controls.Button button || button.Tag is not PackListItem item)
        {
            return;
        }

        ToggleFavoritePack(item.Metadata);
    }

    private void ToggleFavoritePack(SoundPackMetadata pack)
    {
        if (_settings.FavoriteSoundPackIds.Contains(pack.Id))
        {
            _settings.FavoriteSoundPackIds.Remove(pack.Id);
        }
        else
        {
            _settings.FavoriteSoundPackIds.Add(pack.Id);
        }

        string? selectedPackId = (PacksList.SelectedItem as PackListItem)?.Metadata.Id;
        if (selectedPackId is not null && selectedPackId.Equals(pack.Id, StringComparison.OrdinalIgnoreCase))
        {
            RefreshSelectedPackFavoriteButton(pack);
        }

        RefreshPackLibrary(selectedPackId);
        _ = SaveSettingsAsync();
    }

    private void SampleVariationChanged(object sender, RoutedEventArgs e)
    {
        if (_loading)
        {
            return;
        }

        if (SampleVariationModeComboBox.SelectedItem is SampleVariationModeListItem item)
        {
            _settings.SampleVariationMode = item.Mode;
        }

        _settings.SampleVariationAmount = Math.Clamp(SampleVariationSlider.Value, 0.0, 1.0);
        if (_audio is not null)
        {
            _audio.SampleVariationMode = _settings.SampleVariationMode;
            _audio.SampleVariationAmount = _settings.SampleVariationAmount;
        }

        RefreshSampleVariationText();
        _ = SaveSettingsAsync();
    }

    private void SetPackFilter(string filter)
    {
        if (PackTypeComboBox.SelectedItem as string == filter)
        {
            RefreshPackLibrary();
            return;
        }

        PackTypeComboBox.SelectedItem = filter;
    }

    private void PreviewNormal_Click(object sender, RoutedEventArgs e) => PreviewPackGroup("normal");
    private void PreviewEnter_Click(object sender, RoutedEventArgs e) => PreviewPackGroup("enter");

    private void PreviewEnterDing_Click(object sender, RoutedEventArgs e) =>
        TryPlayEnterDing(new KeyIdentity("Enter", "Enter", KeyCategory.Special), _currentProcessName, 1.0);
    private void PreviewSpace_Click(object sender, RoutedEventArgs e) => PreviewPackGroup("space");
    private void PreviewBackspace_Click(object sender, RoutedEventArgs e) => PreviewPackGroup("backspace");
    private void PreviewTab_Click(object sender, RoutedEventArgs e) => PreviewPackGroup("tab");

    private async void PreviewPackGroup(string group)
    {
        SoundPackMetadata? pack = (PacksList.SelectedItem as PackListItem)?.Metadata ?? _activePack;
        if (pack is null || !await ActivatePackAsync(pack))
        {
            return;
        }

        if (PacksList.SelectedItem is PackListItem selected &&
            !selected.Metadata.Id.Equals(pack.Id, StringComparison.OrdinalIgnoreCase)) return;
        _audio?.Preview(group, pack.Id);
    }

    private void HeaderMore_Click(object sender, RoutedEventArgs e)
    {
        e.Handled = true;
        System.Windows.Controls.ContextMenu menu = new();
        menu.Items.Add(CreateMenuItem("Open Packs Folder", (_, _) => OpenFolder(_packsRoot)));
        menu.Items.Add(CreateMenuItem("Open Settings", (_, _) => ShowPage(SettingsPage)));
        menu.Items.Add(new Separator());
        menu.Items.Add(CreateMenuItem("Reload Library", (_, _) => RefreshPackLibrary(_activePack?.Id)));
        OpenContextMenu(menu, sender as FrameworkElement);
    }

    private void PackRowMenuButton_Click(object sender, RoutedEventArgs e)
    {
        e.Handled = true;
        if (sender is not System.Windows.Controls.Button button || button.Tag is not PackListItem item)
        {
            return;
        }

        System.Windows.Controls.ContextMenu menu = new();
        menu.Items.Add(CreateMenuItem("Use This Pack", async (_, _) => await SelectAndActivatePackAsync(item)));
        menu.Items.Add(CreateMenuItem("Preview Normal", async (_, _) =>
        {
            if (await SelectAndActivatePackAsync(item))
                _audio?.Preview("normal", item.Metadata.Id);
        }));
        menu.Items.Add(new Separator());
        menu.Items.Add(CreateMenuItem("Open Pack Folder", (_, _) => OpenFolder(item.Metadata.FolderPath)));
        OpenContextMenu(menu, button);
    }

    private async Task<bool> SelectAndActivatePackAsync(PackListItem item)
    {
        PacksList.SelectedItem = item;
        return await ActivatePackAsync(item.Metadata);
    }

    private static MenuItem CreateMenuItem(string header, RoutedEventHandler click)
    {
        MenuItem item = new() { Header = header };
        item.Click += click;
        return item;
    }

    private void OpenContextMenu(System.Windows.Controls.ContextMenu menu, FrameworkElement? placementTarget)
    {
        menu.Style = (Style)FindResource(typeof(System.Windows.Controls.ContextMenu));
        foreach (object item in menu.Items)
        {
            if (item is MenuItem menuItem)
            {
                menuItem.Style = (Style)FindResource(typeof(MenuItem));
            }
            else if (item is Separator separator)
            {
                separator.Style = (Style)FindResource(typeof(Separator));
            }
        }

        menu.PlacementTarget = placementTarget;
        menu.Placement = PlacementMode.Bottom;
        menu.IsOpen = true;
    }

    private async void ImportSoundPack_Click(object sender, RoutedEventArgs e)
    {
        Microsoft.Win32.OpenFileDialog dialog = new()
        {
            Filter = "Sound packs (*.soundpack;*.zip)|*.soundpack;*.zip|All files (*.*)|*.*"
        };

        if (dialog.ShowDialog(this) != true)
        {
            return;
        }

        try
        {
            SoundPackMetadata metadata = TryImportPack(dialog.FileName, overwrite: false);
            await ReloadPacksAndSelectAsync(metadata.Id);
            PackValidationText.Foreground = (MediaBrush)FindResource("MutedTextBrush");
            PackValidationText.Text = BuildImportResultMessage("Imported", metadata);
        }
        catch (IOException ex) when (ex.Message.Contains("already exists", StringComparison.OrdinalIgnoreCase))
        {
            MessageBoxResult overwrite = System.Windows.MessageBox.Show(
                this,
                "A sound pack with this id already exists. Replace it?",
                "Replace sound pack",
                MessageBoxButton.YesNo,
                MessageBoxImage.Question);

            if (overwrite != MessageBoxResult.Yes)
            {
                return;
            }

            try
            {
                SoundPackMetadata metadata = TryImportPack(dialog.FileName, overwrite: true);
                await ReloadPacksAndSelectAsync(metadata.Id);
                PackValidationText.Foreground = (MediaBrush)FindResource("MutedTextBrush");
                PackValidationText.Text = BuildImportResultMessage("Replaced", metadata);
            }
            catch (Exception retryException)
            {
                ShowPackError(retryException.Message);
            }
        }
        catch (Exception ex)
        {
            ShowPackError(ex.Message);
        }
    }

    private void ExportActivePack_Click(object sender, RoutedEventArgs e)
    {
        if (_activePack is null)
        {
            ShowPackError("No active pack selected.");
            return;
        }

        Microsoft.Win32.SaveFileDialog dialog = new()
        {
            Filter = "Sound packs (*.soundpack)|*.soundpack|Zip archives (*.zip)|*.zip",
            FileName = $"{_activePack.Id}.soundpack",
            DefaultExt = ".soundpack"
        };

        if (dialog.ShowDialog(this) != true)
        {
            return;
        }

        try
        {
            _archiveService.ExportPack(_activePack.FolderPath, dialog.FileName);
            PackValidationText.Foreground = (MediaBrush)FindResource("MutedTextBrush");
            PackValidationText.Text = $"Exported {_activePack.Name} to {dialog.FileName}.";
        }
        catch (Exception ex)
        {
            ShowPackError(ex.Message);
        }
    }

    private SoundPackMetadata TryImportPack(string archivePath, bool overwrite) =>
        _archiveService.ImportPack(archivePath, _packsRoot, overwrite);

    private async void ImportAppRules_Click(object sender, RoutedEventArgs e)
    {
        Microsoft.Win32.OpenFileDialog dialog = new()
        {
            Filter = "SoundType app rules (*.json)|*.json|All files (*.*)|*.*"
        };

        if (dialog.ShowDialog(this) != true)
        {
            return;
        }

        try
        {
            await using FileStream stream = File.OpenRead(dialog.FileName);
            List<AppRule>? importedRules = await JsonSerializer.DeserializeAsync<List<AppRule>>(stream);
            if (importedRules is null)
            {
                throw new InvalidDataException("The selected file does not contain app rules.");
            }

            int importedCount = MergeAppRules(importedRules);
            RefreshAppRules();
            await SaveSettingsAsync();
            System.Windows.MessageBox.Show(
                this,
                $"Imported {FormatRuleCount(importedCount).Replace(" total", "", StringComparison.Ordinal)}.",
                "Import app rules",
                MessageBoxButton.OK,
                MessageBoxImage.Information);
        }
        catch (Exception ex)
        {
            System.Windows.MessageBox.Show(
                this,
                $"Could not import app rules: {ex.Message}",
                "Import app rules",
                MessageBoxButton.OK,
                MessageBoxImage.Error);
        }
    }

    private void ExportAppRules_Click(object sender, RoutedEventArgs e)
    {
        IReadOnlyList<AppRule> rules = GetAppRuleDisplayRules();
        if (rules.Count == 0)
        {
            System.Windows.MessageBox.Show(
                this,
                "There are no app rules to export.",
                "Export app rules",
                MessageBoxButton.OK,
                MessageBoxImage.Information);
            return;
        }

        Microsoft.Win32.SaveFileDialog dialog = new()
        {
            Filter = "SoundType app rules (*.json)|*.json",
            FileName = "soundtype-app-rules.json",
            DefaultExt = ".json"
        };

        if (dialog.ShowDialog(this) != true)
        {
            return;
        }

        try
        {
            JsonSerializerOptions options = new() { WriteIndented = true };
            File.WriteAllText(dialog.FileName, JsonSerializer.Serialize(rules, options));
        }
        catch (Exception ex)
        {
            System.Windows.MessageBox.Show(
                this,
                $"Could not export app rules: {ex.Message}",
                "Export app rules",
                MessageBoxButton.OK,
                MessageBoxImage.Error);
        }
    }

    private int MergeAppRules(IEnumerable<AppRule> importedRules)
    {
        int importedCount = 0;
        foreach (AppRule importedRule in importedRules)
        {
            string processName = NormalizeRuleProcessName(importedRule.ProcessName);
            if (string.IsNullOrWhiteSpace(processName))
            {
                continue;
            }

            AppRuleMode mode = Enum.IsDefined(importedRule.Mode) ? importedRule.Mode : AppRuleMode.Disabled;
            string? soundPackId = mode == AppRuleMode.UseSpecificPack && !string.IsNullOrWhiteSpace(importedRule.SoundPackId)
                ? importedRule.SoundPackId
                : null;
            double? volumeOverride = importedRule.VolumeOverride is double volume
                ? Math.Clamp(volume, 0.0, 1.5)
                : null;

            AppRule? existing = _settings.AppRules.FirstOrDefault(rule =>
                rule.ProcessName.Equals(processName, StringComparison.OrdinalIgnoreCase));
            if (existing is null)
            {
                _settings.AppRules.Add(new AppRule
                {
                    ProcessName = processName,
                    Mode = mode,
                    SoundPackId = soundPackId,
                    VolumeOverride = volumeOverride
                });
            }
            else
            {
                existing.Mode = mode;
                existing.SoundPackId = soundPackId;
                existing.VolumeOverride = volumeOverride;
            }

            importedCount++;
        }

        return importedCount;
    }

    private string BuildImportResultMessage(string action, SoundPackMetadata metadata)
    {
        SoundPackValidationResult validation = _packLoader.Validate(metadata, analyzeAudioQuality: true);
        return validation.Warnings.Count == 0
            ? $"{action} {metadata.Name}."
            : $"{action} {metadata.Name}. Warning: {validation.Warnings[0]}";
    }

    private async Task ReloadPacksAndSelectAsync(string packId)
    {
        _settings.ActiveSoundPackId = packId;
        await LoadPacksAsync();
        PackListItem? selected = PacksList.Items
            .OfType<PackListItem>()
            .FirstOrDefault(item => item.Metadata.Id.Equals(packId, StringComparison.OrdinalIgnoreCase));
        if (selected is not null)
        {
            PacksList.SelectedItem = selected;
        }
    }

    private void ShowPackError(string message)
    {
        PackValidationText.Foreground = (MediaBrush)FindResource("DangerBrush");
        PackValidationText.Text = message;
    }

    private void OpenPackFolder_Click(object sender, RoutedEventArgs e)
    {
        OpenFolder(_selectedPacksFolder ?? _activePack?.FolderPath ?? _packsRoot);
    }

    private void ReportIssue_Click(object sender, RoutedEventArgs e)
    {
        OpenUrl("https://github.com/M3RCU3Y/SoundType/issues/new/choose");
    }

    private async void UpdateAvailableButton_Click(object sender, RoutedEventArgs e)
    {
        if (_updateInstallStarted) { _updateCancellation?.Cancel(); return; }
        if (_latestPortableZipUrl is null) await CheckForUpdatesAsync();
        else await StartPortableUpdateAsync();
    }

    private async Task StartPortableUpdateAsync()
    {
        if (_updateInstallStarted ||
            _latestReleaseVersion is null ||
            string.IsNullOrWhiteSpace(_latestPortableZipUrl) ||
            string.IsNullOrWhiteSpace(_latestPortableChecksumUrl))
        {
            return;
        }

        _updateInstallStarted = true;
        _updateCancellation = new CancellationTokenSource();
        UpdateButtonLabel.Text = "Cancel download";
        CancelHoverPreview();
        UpdateAvailableButton.ToolTip = "Downloading update...";

        try
        {
            await _portableUpdate.StartUpdateAsync(_latestPortableZipUrl, _latestPortableChecksumUrl, _latestReleaseUrl, _latestReleaseVersion, new Progress<string>(status =>
            {
                if (!_updateInstallStarted) return;
                UpdateStatusText.Text = status;
                if (status.StartsWith("Restarting", StringComparison.Ordinal)) UpdateAvailableButton.IsEnabled = false;
            }), _updateCancellation.Token, async () =>
            {
                await _settingsSaveQueue.FlushAsync();
                await _settingsService.SaveAsync(_settings);
            });
            _exitRequested = true;
            Close();
        }
        catch (OperationCanceledException)
        {
            _updateInstallStarted = false;
            UpdateAvailableButton.IsEnabled = true;
            UpdateButtonLabel.Text = "Install update";
            UpdateStatusText.Text = "Download cancelled";
        }
        catch (Exception ex) when (PortableUpdateFailures.IsRecoverable(ex))
        {
            UpdateButtonLabel.Text = "Retry update";
            UpdateStatusText.Text = "Update failed. Click to retry.";
            _updateInstallStarted = false;
            UpdateAvailableButton.IsEnabled = true;
            UpdateAvailableButton.ToolTip = "Update failed. Click to try again.";
            Forms.MessageBox.Show(
                $"SoundType could not install the update automatically.\n\n{ex.Message}\n\nYou can still download it from:\n{_latestReleaseUrl}",
                "SoundType Update",
                Forms.MessageBoxButtons.OK,
                Forms.MessageBoxIcon.Warning);
        }
        finally
        {
            _updateCancellation?.Dispose();
            _updateCancellation = null;
        }
    }

    private void BrowsePacksFolder_Click(object sender, RoutedEventArgs e)
    {
        e.Handled = true;
        using Forms.FolderBrowserDialog dialog = new()
        {
            Description = "Choose the packs folder",
            SelectedPath = Directory.Exists(_selectedPacksFolder) ? _selectedPacksFolder : _packsRoot,
            UseDescriptionForTitle = true
        };

        if (dialog.ShowDialog() != Forms.DialogResult.OK || string.IsNullOrWhiteSpace(dialog.SelectedPath))
        {
            return;
        }

        _selectedPacksFolder = dialog.SelectedPath;
        PacksFolderPathText.Text = _selectedPacksFolder;
    }

    private static void OpenFolder(string folderPath)
    {
        Directory.CreateDirectory(folderPath);
        Process.Start(new ProcessStartInfo(folderPath) { UseShellExecute = true });
    }

    private static void OpenUrl(string url)
    {
        Process.Start(new ProcessStartInfo(url) { UseShellExecute = true });
    }

    private void VisualKeyboard_KeyToggled(object sender, KeyboardKeyToggledEventArgs e)
    {
        if (_loading)
        {
            return;
        }

        _selectedKeyboardCode = e.Code;
        if (e.IsExcluded)
        {
            _settings.ExcludedKeys.Add(e.Code);
        }
        else
        {
            _settings.ExcludedKeys.Remove(e.Code);
        }

        RefreshExcludedKeysText();
        RefreshSelectedKeyInspector();
        _ = SaveSettingsAsync();
    }

    private void VisualKeyboard_KeySelected(object sender, KeyboardKeySelectedEventArgs e)
    {
        _selectedKeyboardCode = e.Code;
        RefreshSelectedKeyInspector();
    }

    private void EnableAllKeys_Click(object sender, RoutedEventArgs e)
    {
        if (_loading)
        {
            return;
        }

        _settings.ExcludedKeys.Clear();
        BuildKeyRules();
        _ = SaveSettingsAsync();
    }

    private void RestoreDefaultKeyRules_Click(object sender, RoutedEventArgs e)
    {
        if (_loading)
        {
            return;
        }

        _settings.ExcludedKeys = AppSettings.DefaultExcludedKeys();
        BuildKeyRules();
        _ = SaveSettingsAsync();
    }

    private void KeyboardSearchTextBox_TextChanged(object sender, TextChangedEventArgs e)
    {
        if (KeyboardSearchPlaceholder is not null)
        {
            bool isEmpty = string.IsNullOrWhiteSpace(KeyboardSearchTextBox.Text);
            KeyboardSearchPlaceholder.Visibility = isEmpty ? Visibility.Visible : Visibility.Collapsed;
            KeyboardSearchClearButton.Visibility = isEmpty ? Visibility.Collapsed : Visibility.Visible;
        }

        ApplyKeyboardFilter();
    }

    private void KeyboardSearchClear_Click(object sender, RoutedEventArgs e)
    {
        KeyboardSearchTextBox.Clear();
        KeyboardSearchTextBox.Focus();
    }

    private void KeyboardShowAll_Click(object sender, RoutedEventArgs e) =>
        SetKeyboardFilter(KeyboardKeyFilter.All);

    private void KeyboardShowEnabled_Click(object sender, RoutedEventArgs e) =>
        SetKeyboardFilter(KeyboardKeyFilter.Enabled);

    private void KeyboardShowExcluded_Click(object sender, RoutedEventArgs e) =>
        SetKeyboardFilter(KeyboardKeyFilter.Excluded);

    private void SetKeyboardFilter(KeyboardKeyFilter filter)
    {
        _keyboardFilter = filter;
        KeyboardShowAllButton.Style = (Style)FindResource(filter == KeyboardKeyFilter.All
            ? "KeyboardSelectedToolbarButtonStyle"
            : "KeyboardToolbarButtonStyle");
        KeyboardShowEnabledButton.Style = (Style)FindResource(filter == KeyboardKeyFilter.Enabled
            ? "KeyboardSelectedToolbarButtonStyle"
            : "KeyboardToolbarButtonStyle");
        KeyboardShowExcludedButton.Style = (Style)FindResource(filter == KeyboardKeyFilter.Excluded
            ? "KeyboardSelectedToolbarButtonStyle"
            : "KeyboardToolbarButtonStyle");
        ApplyKeyboardFilter();
    }

    private void ApplyKeyboardFilter()
    {
        if (VisualKeyboard is null || KeyboardSearchTextBox is null)
        {
            return;
        }

        VisualKeyboard.ApplyFilter(KeyboardSearchTextBox.Text, _keyboardFilter);
    }

    private void SelectedKeyEnabledChanged(object sender, RoutedEventArgs e)
    {
        if (_loading || _updatingKeyboardInspector)
        {
            return;
        }

        bool isExcluded = SelectedKeyEnabledCheck.IsChecked != true;
        if (isExcluded)
        {
            _settings.ExcludedKeys.Add(_selectedKeyboardCode);
        }
        else
        {
            _settings.ExcludedKeys.Remove(_selectedKeyboardCode);
        }

        VisualKeyboard.SetKeyExcluded(_selectedKeyboardCode, isExcluded);
        RefreshExcludedKeysText();
        RefreshSelectedKeyInspector();
        _ = SaveSettingsAsync();
    }

    private void PreviewSelectedKey_Click(object sender, RoutedEventArgs e) =>
        PreviewPackGroup(ResolveSoundGroupForKey(_selectedKeyboardCode));

    private void ResetSelectedKey_Click(object sender, RoutedEventArgs e)
    {
        HashSet<string> defaults = AppSettings.DefaultExcludedKeys();
        bool isExcluded = defaults.Contains(_selectedKeyboardCode);
        if (isExcluded)
        {
            _settings.ExcludedKeys.Add(_selectedKeyboardCode);
        }
        else
        {
            _settings.ExcludedKeys.Remove(_selectedKeyboardCode);
        }

        VisualKeyboard.SetKeyExcluded(_selectedKeyboardCode, isExcluded);
        RefreshExcludedKeysText();
        RefreshSelectedKeyInspector();
        _ = SaveSettingsAsync();
    }

    private void RefreshExcludedKeysText()
    {
        if (ExcludedKeysText is null)
        {
            return;
        }

        if (_settings.ExcludedKeys.Count == 0)
        {
            ExcludedKeysText.Text = "Every key is active.";
            RefreshKeyboardStats();
            return;
        }

        string mutedKeys = string.Join(", ",
            _settings.ExcludedKeys
                .Order(StringComparer.OrdinalIgnoreCase)
                .Take(8)
                .Select(KeyIdentityMapper.GetDisplayName));
        int remaining = _settings.ExcludedKeys.Count - 8;
        ExcludedKeysText.Text = remaining > 0
            ? $"Muted: {mutedKeys}, +{remaining} more"
            : $"Muted: {mutedKeys}";
        RefreshKeyboardStats();
    }

    private void RefreshKeyboardStats()
    {
        if (KeyboardEnabledCountText is null)
        {
            return;
        }

        KeyboardEnabledCountText.Text = VisualKeyboard.EnabledCount.ToString();
        KeyboardExcludedCountText.Text = VisualKeyboard.ExcludedCount.ToString();
        RefreshKeyboardActivePackSummary();
    }

    private void RefreshKeyboardActivePackSummary()
    {
        if (KeyboardActivePackText is null)
        {
            return;
        }

        KeyboardActivePackText.Text = _activePack?.Name ?? "No pack";
        ImageSource? packImage = _activePack is null ? null : CreatePackPreviewImageSource(_activePack);
        KeyboardActivePackImage.Source = packImage;
        KeyboardActivePackImage.Visibility = packImage is null ? Visibility.Collapsed : Visibility.Visible;
        KeyboardActivePackFallbackText.Visibility = packImage is null ? Visibility.Visible : Visibility.Collapsed;
    }

    private void RefreshSelectedKeyInspector()
    {
        if (SelectedKeyNameText is null)
        {
            return;
        }

        string displayName = KeyIdentityMapper.GetDisplayName(_selectedKeyboardCode);
        string soundGroup = ResolveSoundGroupForKey(_selectedKeyboardCode);
        bool isExcluded = _settings.ExcludedKeys.Contains(_selectedKeyboardCode);

        _updatingKeyboardInspector = true;
        try
        {
            SelectedKeyTokenText.Text = displayName;
            SelectedKeyNameText.Text = displayName;
            SelectedKeyEnabledCheck.IsChecked = !isExcluded;
            SelectedKeyGroupComboBox.SelectedItem = ToTitleCase(soundGroup);
            SelectedKeySoundSlotComboBox.SelectedItem = ToTitleCase(soundGroup);
            SelectedKeyPackOverrideComboBox.SelectedItem = "Default Pack";
            SelectedKeyVolumeSlider.Value = _settings.GroupVolumes.GetVolumeForGroup(soundGroup);
            SelectedKeyVolumeText.Text = $"{Math.Round(_settings.GroupVolumes.GetVolumeForGroup(soundGroup) * 100)}%";
            double pitchSemitones = Math.Round(_settings.PitchVariation * 100);
            SelectedKeyPitchSlider.Value = pitchSemitones;
            SelectedKeyPitchText.Text = $"{pitchSemitones:0} st";
            KeyboardPreviewSelectedButton.Content = $"Preview {displayName}";
            SelectedKeyWaveformTitleText.Text = $"Waveform ({displayName})";
        }
        finally
        {
            _updatingKeyboardInspector = false;
        }

        RefreshSelectedKeyWaveform(soundGroup);
        RefreshKeyboardStats();
    }

    private void RefreshSelectedKeyWaveform(string soundGroup)
    {
        if (SelectedKeyWaveformPreview is null)
        {
            return;
        }

        if (_audio is null ||
            _activePack is null ||
            !_audio.TryGetLoadedPack(_activePack.Id, out LoadedSoundPack? loadedPack) ||
            loadedPack is null)
        {
            SelectedKeyWaveformPreview.Peaks = [];
            return;
        }

        LoadedSoundSample? sample = loadedPack.Samples
            .Where(group => group.Key.Equals(soundGroup, StringComparison.OrdinalIgnoreCase))
            .SelectMany(group => group.Value)
            .FirstOrDefault(candidate => candidate.DecodedSamples.Length > 0);
        if (sample is null)
        {
            sample = loadedPack.Samples
                .OrderBy(group => group.Key.Equals("normal", StringComparison.OrdinalIgnoreCase) ? 0 : 1)
                .SelectMany(group => group.Value)
                .FirstOrDefault(candidate => candidate.DecodedSamples.Length > 0);
        }

        SelectedKeyWaveformPreview.Peaks = sample is null
            ? []
            : _waveformPeakCache.GetPeaks(sample);
    }

    private string ResolveSoundGroupForKey(string code)
    {
        if (_activePack?.KeyOverrides.TryGetValue(code, out string? overrideGroup) == true &&
            HasGroup(_activePack, overrideGroup))
        {
            return overrideGroup;
        }

        string preferred = code switch
        {
            "Enter" => "enter",
            "Space" => "space",
            "Backspace" => "backspace",
            "Tab" => "tab",
            _ => "normal"
        };

        return HasGroup(_activePack, preferred) ? preferred : "normal";
    }

    private void SelectedKeyVolumeSlider_ValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
    {
        if (_loading || _updatingKeyboardInspector)
        {
            return;
        }

        string soundGroup = ResolveSoundGroupForKey(_selectedKeyboardCode);
        SetGroupVolume(soundGroup, SelectedKeyVolumeSlider.Value);
        _settings.GroupVolumes.Clamp();
        SelectedKeyVolumeText.Text = $"{Math.Round(_settings.GroupVolumes.GetVolumeForGroup(soundGroup) * 100)}%";
        RefreshGroupVolumeText();
        RefreshSelectedKeyInspector();
        _ = SaveSettingsAsync();
    }

    private void SelectedKeyPitchSlider_ValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
    {
        if (_loading || _updatingKeyboardInspector)
        {
            return;
        }

        double pitchSemitones = Math.Round(SelectedKeyPitchSlider.Value);
        _settings.PitchVariation = Math.Clamp(Math.Abs(pitchSemitones) / 100.0, 0.0, 0.12);
        PitchVariationSlider.Value = pitchSemitones;
        SelectedKeyPitchText.Text = $"{pitchSemitones:0} st";
        if (_audio is not null)
        {
            _audio.PitchVariation = _settings.PitchVariation;
        }

        RefreshStatus();
        _ = SaveSettingsAsync();
    }

    private void SetGroupVolume(string group, double value)
    {
        value = Math.Clamp(value, 0.0, 1.5);
        switch (group.Trim().ToLowerInvariant())
        {
            case "enter":
                _settings.GroupVolumes.Enter = value;
                break;
            case "space":
                _settings.GroupVolumes.Space = value;
                break;
            case "backspace":
                _settings.GroupVolumes.Backspace = value;
                break;
            case "tab":
                _settings.GroupVolumes.Tab = value;
                break;
            default:
                _settings.GroupVolumes.Normal = value;
                break;
        }
    }

    private static string ToTitleCase(string value) =>
        value.Length == 0 ? value : char.ToUpperInvariant(value[0]) + value[1..];

    private AppRuleMode GetSelectedRuleMode() =>
        RuleModeComboBox.SelectedItem is AppRuleModeOption option
            ? option.Mode
            : AppRuleMode.Disabled;

    private void SelectRuleMode(AppRuleMode mode)
    {
        RuleModeComboBox.SelectedItem = RuleModeComboBox.Items
            .OfType<AppRuleModeOption>()
            .FirstOrDefault(option => option.Mode == mode);
    }

    private void AddAppRule_Click(object sender, RoutedEventArgs e)
    {
        string processName = NormalizeRuleProcessName(ProcessRuleTextBox.Text);
        if (string.IsNullOrWhiteSpace(processName))
        {
            return;
        }

        AppRuleMode mode = GetSelectedRuleMode();
        if (RuleEnabledCheckBox.IsChecked != true)
        {
            mode = AppRuleMode.Disabled;
        }

        string? packId = RulePackComboBox.SelectedItem is PackListItem packItem
            ? packItem.Metadata.Id
            : null;
        double volumeOverride = Math.Clamp(RuleVolumeSlider.Value, 0.0, 1.5);

        AppRule? existing = _settings.AppRules.FirstOrDefault(rule =>
            rule.ProcessName.Equals(processName, StringComparison.OrdinalIgnoreCase));
        if (existing is null)
        {
            _settings.AppRules.Add(new AppRule
            {
                ProcessName = processName,
                Mode = mode,
                SoundPackId = mode == AppRuleMode.UseSpecificPack ? packId : null,
                VolumeOverride = Math.Abs(volumeOverride - 1.0) < 0.001 ? null : volumeOverride
            });
        }
        else
        {
            existing.Mode = mode;
            existing.SoundPackId = mode == AppRuleMode.UseSpecificPack ? packId : null;
            existing.VolumeOverride = Math.Abs(volumeOverride - 1.0) < 0.001 ? null : volumeOverride;
        }

        RefreshAppRules();
        RuleEditorProcessText.Text = processName;
        ApplyRuleEditorIcon(processName);
        _ = SaveSettingsAsync();
    }

    private void RemoveAppRule_Click(object sender, RoutedEventArgs e)
    {
        if (AppRulesList.SelectedItem is not AppRuleListItem selected)
        {
            return;
        }

        _settings.AppRules.RemoveAll(rule => rule.ProcessName.Equals(selected.Rule.ProcessName, StringComparison.OrdinalIgnoreCase));
        RefreshAppRules();
        _ = SaveSettingsAsync();
    }

    private void ApplyRuleEditorIcon(string processName)
    {
        if (RuleEditorIconText is null)
        {
            return;
        }

        AppVisual visual = AppVisual.ForProcess(processName);
        RuleEditorIconText.Text = visual.IconText;
        RuleEditorIconText.FontFamily = visual.IconFontFamily;
        RuleEditorIconText.Foreground = visual.IconForeground;
        RuleEditorIconImage.Source = visual.IconSource;
    }

    private void RefreshRecentApps()
    {
        if (RecentAppsList is null || RecentAppActivityList is null ||
            RecentAppActivityLaneTop is null || RecentAppActivityLaneBottom is null)
        {
            return;
        }

        string? selected = RecentAppsList.SelectedItem is RecentAppChipItem selectedChip
            ? selectedChip.ProcessName
            : null;
        IReadOnlyList<RecentAppEntry> recentApps = _recentApps.ListRecentApps()
            .Where(app => IsTrackableRecentProcess(app.ProcessName))
            .ToList();

        RecentAppsList.Items.Clear();
        foreach (RecentAppEntry app in recentApps.Take(4))
        {
            RecentAppsList.Items.Add(new RecentAppChipItem(app.ProcessName));
        }

        if (selected is not null)
        {
            RecentAppsList.SelectedItem = RecentAppsList.Items
                .OfType<RecentAppChipItem>()
                .FirstOrDefault(item => item.ProcessName.Equals(selected, StringComparison.OrdinalIgnoreCase));
        }

        RecentAppActivityList.Items.Clear();
        foreach (RecentAppEntry app in recentApps.Take(4))
        {
            RecentAppActivityList.Items.Add(new RecentAppActivityItem(
                app.ProcessName,
                FormatLastSeen(app.LastSeenUtc),
                GetRecentAppColor(app.ProcessName)));
        }

        RefreshRecentAppActivityTimeline(_recentApps.ListSwitchEvents(RecentAppActivityWindow));
    }

    private void RefreshRecentAppActivityTimeline(IReadOnlyList<RecentAppSwitchEvent> events)
    {
        List<MediaColor?> topLane = Enumerable.Repeat<MediaColor?>(null, RecentAppActivitySlots).ToList();
        List<MediaColor?> bottomLane = Enumerable.Repeat<MediaColor?>(null, RecentAppActivitySlots).ToList();
        DateTimeOffset nowUtc = DateTimeOffset.UtcNow;

        List<RecentAppSwitchEvent> trackableEvents = events
            .Where(app => IsTrackableRecentProcess(app.ProcessName))
            .ToList();

        foreach (RecentAppSwitchEvent appEvent in trackableEvents)
        {
            double ageRatio = Math.Clamp(
                (nowUtc - appEvent.SeenUtc).TotalMilliseconds / RecentAppActivityWindow.TotalMilliseconds,
                0,
                0.999);
            int slot = Math.Clamp(RecentAppActivitySlots - 1 - (int)Math.Floor(ageRatio * RecentAppActivitySlots), 0, RecentAppActivitySlots - 1);
            if (appEvent.Lane == 0)
            {
                topLane[slot] = GetRecentAppColor(appEvent.ProcessName);
            }
            else
            {
                bottomLane[slot] = GetRecentAppColor(appEvent.ProcessName);
            }
        }

        PopulateRecentAppActivityLane(RecentAppActivityLaneTop, topLane);
        PopulateRecentAppActivityLane(RecentAppActivityLaneBottom, bottomLane);
        RecentAppActivityEmptyText.Visibility = trackableEvents.Count == 0
            ? Visibility.Visible
            : Visibility.Collapsed;
    }

    private static void PopulateRecentAppActivityLane(UniformGrid lane, IReadOnlyList<MediaColor?> colors)
    {
        lane.Children.Clear();
        lane.Columns = RecentAppActivitySlots;
        foreach (MediaColor? color in colors)
        {
            lane.Children.Add(new ShapeRectangle
            {
                Width = 3,
                RadiusX = 2,
                RadiusY = 2,
                HorizontalAlignment = System.Windows.HorizontalAlignment.Center,
                Fill = color is MediaColor value
                    ? new SolidColorBrush(value)
                    : System.Windows.Media.Brushes.Transparent
            });
        }
    }

    private void RecentAppsList_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (RecentAppsList.SelectedItem is RecentAppChipItem { ProcessName: string processName })
        {
            ProcessRuleTextBox.Text = processName;
            RuleEditorProcessText.Text = processName;
            ApplyRuleEditorIcon(processName);
        }
    }

    private void RuleSearchTextBox_TextChanged(object sender, TextChangedEventArgs e)
    {
        if (AppRulesList is null)
        {
            return;
        }

        RefreshAppRules();
    }

    private static string FormatRecentAppSummary(RecentAppEntry app)
    {
        return $"{app.ProcessName}    {FormatLastSeen(app.LastSeenUtc)}";
    }

    private static string FormatLastSeen(DateTimeOffset lastSeenUtc)
    {
        TimeSpan age = DateTimeOffset.UtcNow - lastSeenUtc;
        return age.TotalSeconds < 30
            ? "Now"
            : age.TotalMinutes < 60
                ? $"{Math.Max(1, Math.Round(age.TotalMinutes))}m ago"
                : $"{Math.Round(age.TotalHours)}h ago";
    }

    private static bool IsTrackableRecentProcess(string? processName) =>
        !string.IsNullOrWhiteSpace(processName) &&
        !processName.Equals("Unknown", StringComparison.OrdinalIgnoreCase) &&
        !processName.Equals("SoundType.exe", StringComparison.OrdinalIgnoreCase);

    private static MediaColor GetRecentAppColor(string processName)
    {
        string normalized = processName.Trim().ToLowerInvariant();
        return normalized switch
        {
            "code.exe" or "devenv.exe" => MediaColor.FromRgb(53, 167, 255),
            "discord.exe" => MediaColor.FromRgb(99, 123, 255),
            "chrome.exe" => MediaColor.FromRgb(124, 240, 187),
            "spotify.exe" => MediaColor.FromRgb(78, 217, 154),
            "obs64.exe" => MediaColor.FromRgb(240, 109, 119),
            "explorer.exe" => MediaColor.FromRgb(255, 190, 83),
            "powershell.exe" => MediaColor.FromRgb(99, 123, 255),
            "notepad.exe" => MediaColor.FromRgb(84, 214, 255),
            _ => StableRecentAppColor(normalized)
        };
    }

    private static MediaColor StableRecentAppColor(string processName)
    {
        MediaColor[] palette =
        [
            MediaColor.FromRgb(78, 217, 154),
            MediaColor.FromRgb(53, 167, 255),
            MediaColor.FromRgb(99, 123, 255),
            MediaColor.FromRgb(175, 107, 255),
            MediaColor.FromRgb(255, 190, 83),
            MediaColor.FromRgb(240, 109, 119)
        ];
        int hash = StringComparer.OrdinalIgnoreCase.GetHashCode(processName);
        return palette[(hash & int.MaxValue) % palette.Length];
    }

    private void AppRulesList_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (AppRulesList.SelectedItem is not AppRuleListItem selected)
        {
            return;
        }

        AppRule rule = selected.Rule;
        _updatingAppRuleEditor = true;
        try
        {
            ProcessRuleTextBox.Text = rule.ProcessName;
            RuleEditorProcessText.Text = rule.ProcessName;
            ApplyRuleEditorIcon(rule.ProcessName);
            SelectRuleMode(rule.Mode);
            RuleVolumeSlider.Value = rule.VolumeOverride ?? 1.0;
            RuleEnabledCheckBox.IsChecked = rule.Mode != AppRuleMode.Disabled;

            if (!string.IsNullOrWhiteSpace(rule.SoundPackId))
            {
                RulePackComboBox.SelectedItem = RulePackComboBox.Items
                    .OfType<PackListItem>()
                    .FirstOrDefault(item => item.Metadata.Id.Equals(rule.SoundPackId, StringComparison.OrdinalIgnoreCase));
            }
            else
            {
                RulePackComboBox.SelectedItem = null;
            }
        }
        finally
        {
            _updatingAppRuleEditor = false;
        }
    }

    private void RuleEnabledCheckBox_Changed(object sender, RoutedEventArgs e)
    {
        if (_updatingAppRuleEditor)
        {
            return;
        }

        if (RuleEnabledCheckBox.IsChecked == true)
        {
            if (GetSelectedRuleMode() == AppRuleMode.Disabled)
            {
                SelectRuleMode(AppRuleMode.Default);
            }

            return;
        }

        SelectRuleMode(AppRuleMode.Disabled);
    }

    private void SettingsCheckChanged(object sender, RoutedEventArgs e)
    {
        if (_loading) return;
        _settings.IgnoreKeyRepeats = IgnoreRepeatsCheck.IsChecked == true;
        _settings.EnterDingEnabled = EnterDingEnabledCheck.IsChecked == true;
        _settings.MinimizeToTray = MinimizeToTrayCheck.IsChecked == true;
        RefreshTrayStatus();
        _ = SaveSettingsAsync();
    }

    private void KeyDebounceSlider_ValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
    {
        if (_loading) return;
        _settings.KeyDebounceMilliseconds = (int)Math.Round(KeyDebounceSlider.Value);
        RefreshKeyDebounceText();
        _ = SaveSettingsAsync();
    }

    private void RefreshKeyDebounceText()
    {
        if (KeyDebounceText is null)
        {
            return;
        }

        int milliseconds = (int)Math.Round(KeyDebounceSlider.Value);
        KeyDebounceText.Text = milliseconds == 0 ? "Off" : $"{milliseconds} ms";
    }

    private void EnterDingSoundComboBox_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_loading)
        {
            return;
        }

        if (EnterDingSoundComboBox.SelectedItem is EnterDingSoundListItem item)
        {
            _settings.EnterDingSoundGroup = item.SoundGroup;
            _ = SaveSettingsAsync();
        }
    }

    private void EnterDingVolumeSlider_ValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
    {
        if (_loading)
        {
            return;
        }

        _settings.EnterDingVolume = Math.Clamp(EnterDingVolumeSlider.Value, 0.0, 1.0);
        RefreshEnterDingVolumeText();
        _ = SaveSettingsAsync();
    }

    private void RefreshEnterDingVolumeText()
    {
        if (EnterDingVolumeText is null)
        {
            return;
        }

        EnterDingVolumeText.Text = $"{Math.Round(_settings.EnterDingVolume * 100)}%";
    }

    private void StartWithWindowsChanged(object sender, RoutedEventArgs e)
    {
        if (_loading) return;
        bool requested = StartWithWindowsCheck.IsChecked == true;
        bool startHidden = StartHiddenInTrayCheck.IsChecked == true;
        if (!_startup.TrySetEnabled(requested, startHidden, out string? errorMessage))
        {
            _loading = true;
            _settings.StartWithWindows = _startup.IsEnabled();
            StartWithWindowsCheck.IsChecked = _settings.StartWithWindows;
            StartHiddenInTrayCheck.IsChecked = _settings.StartHiddenInTray;
            _loading = false;
            StartupStatusText.Foreground = (MediaBrush)FindResource("DangerBrush");
            StartupStatusText.Text = $"Windows startup could not be updated: {errorMessage}";
            return;
        }

        _settings.StartWithWindows = requested;
        _settings.StartHiddenInTray = startHidden;
        RefreshStartupStatus();
        _ = SaveSettingsAsync();
    }

    private void HideToTray_Click(object sender, RoutedEventArgs e) => HideToTray();

    private async void ApplySettings_Click(object sender, RoutedEventArgs e)
    {
        await SaveSettingsAsync();
        RefreshSettingsOverview();
    }

    private async void ResetSettingsToDefaults_Click(object sender, RoutedEventArgs e)
    {
        bool wasLoading = _loading;
        _loading = true;
        _settings = new AppSettings
        {
            StartWithWindows = _startup.IsEnabled()
        };
        BindSettingsToUi();
        SelectPackInLibrary(_settings.ActiveSoundPackId);
        _loading = wasLoading;

        if (PacksList.SelectedItem is PackListItem selected)
        {
            await ActivatePackAsync(selected.Metadata);
        }

        await SaveSettingsAsync();
        RefreshSettingsOverview();
    }

    private void ClearWaveformCache_Click(object sender, RoutedEventArgs e)
    {
        _waveformPeakCache.Clear();
        if (_activePack is not null)
        {
            RefreshWaveformPreview(_activePack);
        }
    }

    private void EqChanged(object sender, RoutedEventArgs e)
    {
        if (_loading) return;
        _settings.Eq.Enabled = EqEnabledCheck.IsChecked == true;
        if (_audio is not null)
        {
            _audio.Eq = _settings.Eq;
        }
        RefreshEqText();
        _ = SaveSettingsAsync();
    }

    private void EqSliderChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
    {
        if (_loading) return;
        for (int i = 0; i < _eqBandSliders.Count; i++)
        {
            _settings.Eq.SetBandGainDb(i, _eqBandSliders[i].Value);
        }

        _settings.Eq.PresetName = "Custom";
        _loading = true;
        try
        {
            EqEnabledCheck.IsChecked = _settings.Eq.Enabled;
        }
        finally
        {
            _loading = false;
        }

        if (_audio is not null)
        {
            _audio.Eq = _settings.Eq;
        }
        RefreshEqText();
        _ = SaveSettingsAsync();
    }

    private void PanChanged(object sender, RoutedEventArgs e)
    {
        if (_loading) return;
        _settings.Pan.Enabled = PanEnabledCheck.IsChecked == true;
        if (PanModeComboBox.SelectedItem is PanModeListItem item)
        {
            _settings.Pan.Mode = item.Mode;
        }
        else if (PanModeComboBox.SelectedItem is PanMode mode)
        {
            _settings.Pan.Mode = mode;
        }

        _settings.Pan.Strength = PanStrengthSlider.Value;
        _settings.Pan.Normalize();
        if (_audio is not null)
        {
            _audio.Pan = _settings.Pan;
        }
        RefreshPanText();
        _ = SaveSettingsAsync();
    }

    private void GroupVolumeSliderChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
    {
        if (_loading) return;
        _settings.GroupVolumes.Normal = NormalVolumeSlider.Value;
        _settings.GroupVolumes.Enter = EnterVolumeSlider.Value;
        _settings.GroupVolumes.Space = SpaceVolumeSlider.Value;
        _settings.GroupVolumes.Backspace = BackspaceVolumeSlider.Value;
        _settings.GroupVolumes.Tab = TabVolumeSlider.Value;
        _settings.GroupVolumes.Clamp();
        RefreshGroupVolumeText();
        _ = SaveSettingsAsync();
    }

    private void RefreshGroupVolumeText()
    {
        if (NormalVolumeText is null)
        {
            return;
        }

        NormalVolumeText.Text = $"{Math.Round(_settings.GroupVolumes.Normal * 100)}%";
        EnterVolumeText.Text = $"{Math.Round(_settings.GroupVolumes.Enter * 100)}%";
        SpaceVolumeText.Text = $"{Math.Round(_settings.GroupVolumes.Space * 100)}%";
        BackspaceVolumeText.Text = $"{Math.Round(_settings.GroupVolumes.Backspace * 100)}%";
        TabVolumeText.Text = $"{Math.Round(_settings.GroupVolumes.Tab * 100)}%";
    }

    private void RefreshEqText()
    {
        if (_eqBandValueTexts.Count == 0)
        {
            return;
        }

        _settings.Eq.Normalize();
        for (int i = 0; i < _eqBandValueTexts.Count; i++)
        {
            _eqBandValueTexts[i].Text = FormatDb(_settings.Eq.GetBandGainDb(i));
        }

        EqPresetText.Text = _settings.Eq.Enabled
            ? $"{_settings.Eq.PresetName} EQ"
            : "Flat, no EQ trim";
    }

    private void RefreshPanText()
    {
        if (PanStatusText is null)
        {
            return;
        }

        PanStatusText.Text = $"{Math.Round(_settings.Pan.Strength * 100)}%";
    }

    private void RefreshSampleVariationText()
    {
        if (SampleVariationAmountText is null)
        {
            return;
        }

        SampleVariationAmountText.Text = $"{Math.Round(_settings.SampleVariationAmount * 100)}%";
        SampleVariationModeText.Text = _settings.SampleVariationMode switch
        {
            SampleVariationMode.Legacy => "Old",
            SampleVariationMode.Consistent => "Tight",
            SampleVariationMode.Random => "Wide",
            _ => "Alive"
        };
    }

    private void RefreshOutputMeter()
    {
        StereoOutputLevel level = _audio?.OutputLevel ?? default;
        UpdateOutputMeterBars(_leftOutputMeterBars, level.Left);
        UpdateOutputMeterBars(_rightOutputMeterBars, level.Right);
    }

    private void UpdateOutputMeterBars(IReadOnlyList<ShapeRectangle> bars, float level)
    {
        if (bars.Count == 0)
        {
            return;
        }

        MediaBrush activeBrush = (MediaBrush)FindResource("AccentBrush");
        SolidColorBrush inactiveBrush = new(MediaColor.FromRgb(41, 51, 60));
        int activeBars = ResolveOutputMeterBarCount(level, bars.Count);
        for (int i = 0; i < bars.Count; i++)
        {
            bars[i].Fill = i < activeBars ? activeBrush : inactiveBrush;
        }
    }

    private static int ResolveOutputMeterBarCount(float level, int barCount)
    {
        if (barCount <= 0 || level <= 0.000001f)
        {
            return 0;
        }

        double decibels = 20.0 * Math.Log10(Math.Clamp(level, 0.000001f, 1.0f));
        double normalized = Math.Clamp((decibels + 48.0) / 48.0, 0.0, 1.0);
        return (int)Math.Round(normalized * barCount);
    }

    private static string FormatDb(double value)
    {
        double rounded = Math.Round(value, 1);
        return rounded > 0 ? $"+{rounded:0.#} dB" : $"{rounded:0.#} dB";
    }

    private static string FormatFrequency(int hz) =>
        hz >= 1000 ? $"{hz / 1000.0:0.#}k" : hz.ToString();

    private static string FormatPanMode(PanMode mode) =>
        mode == PanMode.Random ? "Random pan" : "Key-position pan";

    private void RuleVolumeSlider_ValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
    {
        if (RuleVolumeText is not null)
        {
            RuleVolumeText.Text = $"{Math.Round(RuleVolumeSlider.Value * 100)}%";
        }
    }

    private void PresetFlat_Click(object sender, RoutedEventArgs e) => ApplyEqPreset("Flat", [0, 0, 0, 0, 0, 0, 0, 0, 0, 0]);
    private void PresetWarm_Click(object sender, RoutedEventArgs e) => ApplyEqPreset("Warm", [4, 4, 2, 1, 0, -1, -2, -2, -2, -2]);
    private void PresetThock_Click(object sender, RoutedEventArgs e) => ApplyEqPreset("Thock", [6, 5, 3, 2, 1, 0, -1, -2, -2, -2]);
    private void PresetCrisp_Click(object sender, RoutedEventArgs e) => ApplyEqPreset("Crisp", [-2, -1, 0, 0, 1, 2, 4, 5, 4, 3]);
    private void PresetSoftNight_Click(object sender, RoutedEventArgs e) => ApplyEqPreset("Soft Night", [-2, -2, -1, -1, -1, -2, -3, -4, -4, -4]);
    private void PresetDeep_Click(object sender, RoutedEventArgs e) => ApplyEqPreset("Deep", [5, 5, 4, 2, 0, -1, -1, 0, 1, 1]);
    private void PresetBright_Click(object sender, RoutedEventArgs e) => ApplyEqPreset("Bright", [-3, -2, -1, 0, 1, 2, 4, 5, 5, 4]);
    private void PresetTypewriter_Click(object sender, RoutedEventArgs e) => ApplyEqPreset("Typewriter", [-4, -3, -2, 1, 3, 4, 3, 1, -1, -2]);

    private void EqMoreButton_Click(object sender, RoutedEventArgs e)
    {
        if (EqMoreButton.ContextMenu is null)
        {
            return;
        }

        EqMoreButton.ContextMenu.PlacementTarget = EqMoreButton;
        EqMoreButton.ContextMenu.IsOpen = true;
    }

    private void ApplyEqPreset(string name, IReadOnlyList<double> gainsDb)
    {
        _settings.Eq.SetPreset(name, gainsDb);
        _loading = true;
        EqEnabledCheck.IsChecked = _settings.Eq.Enabled;
        for (int i = 0; i < _eqBandSliders.Count; i++)
        {
            _eqBandSliders[i].Value = _settings.Eq.GetBandGainDb(i);
        }

        _loading = false;
        if (_audio is not null)
        {
            _audio.Eq = _settings.Eq;
        }
        RefreshEqText();
        _ = SaveSettingsAsync();
    }

    private async void MainWindow_Closing(object? sender, System.ComponentModel.CancelEventArgs e)
    {
        CancelHoverPreview();
        if (_settings.MinimizeToTray && !_exitRequested)
        {
            e.Cancel = true;
            RebuildPlaybackProfile();
            // Hide first: a slow or failing save (OneDrive/AV lock) must not strand the window.
            HideToTray();
            await TrySaveSettingsAsync(async () =>
            {
                await _settingsSaveQueue.FlushAsync();
                await _settingsService.SaveAsync(_settings);
            });
            return;
        }

        if (_shutdownCleanupComplete)
        {
            return;
        }

        // Keep the window (and so the dispatcher) alive until the final save finishes; closing
        // immediately let the process exit mid-write and lose the last settings change.
        e.Cancel = true;
        if (_shutdownCleanupStarted)
        {
            return;
        }

        _shutdownCleanupStarted = true;
        _exitRequested = true;
        _updateCancellation?.Cancel();
        _keyboardHook.Dispose();
        _outputMeterTimer.Stop();
        _activeAppTimer.Stop();
        _hotkeySource?.RemoveHook(WndProc);
        _globalHotkey.Dispose();
        _trayIcon.Visible = false;
        _trayIcon.Dispose();
        if (_audio is not null)
        {
            await _audio.DisposeAsync();
        }
        RebuildPlaybackProfile();
        await TrySaveSettingsAsync(async () =>
        {
            await _settingsSaveQueue.DisposeAsync();
            await _settingsService.SaveAsync(_settings);
        });
        _shutdownCleanupComplete = true;
        Close();
    }

    private static async Task TrySaveSettingsAsync(Func<Task> save)
    {
        try
        {
            await save();
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or OperationCanceledException)
        {
            (System.Windows.Application.Current as App)?.ErrorLog.TryWrite("Settings save failed", ex);
        }
    }

    private static string? ResolvePackPreviewImagePath(SoundPackMetadata metadata)
    {
        if (string.IsNullOrWhiteSpace(metadata.PreviewImage) ||
            string.IsNullOrWhiteSpace(metadata.FolderPath))
        {
            return null;
        }

        string previewPath = Path.GetFullPath(Path.Combine(metadata.FolderPath, metadata.PreviewImage));
        string packFolder = Path.GetFullPath(metadata.FolderPath);
        if (!previewPath.StartsWith(packFolder.TrimEnd(Path.DirectorySeparatorChar) + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase) ||
            !File.Exists(previewPath))
        {
            return null;
        }

        string extension = Path.GetExtension(previewPath);
        return extension.Equals(".png", StringComparison.OrdinalIgnoreCase) ||
            extension.Equals(".jpg", StringComparison.OrdinalIgnoreCase) ||
            extension.Equals(".jpeg", StringComparison.OrdinalIgnoreCase)
                ? previewPath
                : null;
    }

    // Pack art ships at up to 1254 px; decoding it at display size once keeps search and
    // scrolling smooth instead of decoding every full-size PNG on each list refresh.
    private static readonly Dictionary<(string Path, int Width, DateTime Modified), ImageSource> PreviewImageCache = new();

    private static ImageSource? CreatePackPreviewImageSource(SoundPackMetadata metadata, int decodePixelWidth = 320)
    {
        string? previewPath = ResolvePackPreviewImagePath(metadata);
        if (previewPath is null)
        {
            return null;
        }

        try
        {
            var key = (previewPath, decodePixelWidth, File.GetLastWriteTimeUtc(previewPath));
            if (PreviewImageCache.TryGetValue(key, out ImageSource? cached))
            {
                return cached;
            }

            BitmapImage image = new();
            image.BeginInit();
            image.CacheOption = BitmapCacheOption.OnLoad;
            image.CreateOptions = BitmapCreateOptions.IgnoreColorProfile;
            image.DecodePixelWidth = decodePixelWidth;
            image.UriSource = new Uri(previewPath, UriKind.Absolute);
            image.EndInit();
            image.Freeze();
            PreviewImageCache[key] = image;
            return image;
        }
        catch (Exception ex) when (ex is IOException or InvalidOperationException or NotSupportedException or UnauthorizedAccessException)
        {
            return null;
        }
    }

    private sealed class PackListItem(SoundPackMetadata metadata, bool isFavorite = false)
    {
        public SoundPackMetadata Metadata { get; } = metadata;
        public bool IsFavorite { get; } = isFavorite;
        public string Name => Metadata.Name;
        public string Description => Metadata.Description;
        public string TypeLabel => ResolveTypeLabel(Metadata);
        public string TraitLabel => ResolveTraitLabel(Metadata);
        public string DetailLine { get; } = FormatBytes(GetDirectorySize(metadata.FolderPath));
        public string AuthorLine => string.IsNullOrWhiteSpace(Metadata.Author) ? "Unknown author" : Metadata.Author;
        public int SampleCount => Metadata.Groups.Values.SelectMany(files => files).Distinct(StringComparer.OrdinalIgnoreCase).Count();
        public string KeyCountText => (Metadata.KeyOverrides.Count == 0
            ? "All keys"
            : $"{Metadata.KeyOverrides.Count:N0} custom");
        public ImageSource? PreviewImage { get; } = CreatePackPreviewImageSource(metadata, 192);
        public string FavoriteGlyph => IsFavorite ? "\uE735" : "\uE734";
        public string FavoriteToolTip => IsFavorite ? "Remove from favorites" : "Add to favorites";

        public override string ToString() => Name;

        private static string ResolveTypeLabel(SoundPackMetadata metadata)
        {
            if (metadata.Tags.Any(tag => tag.Equals("typewriter", StringComparison.OrdinalIgnoreCase)))
            {
                return "Typewriter";
            }

            if (metadata.Tags.Any(tag => tag.Equals("switch", StringComparison.OrdinalIgnoreCase)))
            {
                return "Key Switch";
            }

            if (metadata.Tags.Any(tag => tag.Equals("laptop", StringComparison.OrdinalIgnoreCase)))
            {
                return "Laptop";
            }

            return metadata.Tags.Contains("keyboard") ? "Keyboard" : "Pack";
        }

        private static string ResolveTraitLabel(SoundPackMetadata metadata)
        {
            string? tag = metadata.Tags.FirstOrDefault(tag =>
                !tag.Equals("switch", StringComparison.OrdinalIgnoreCase) &&
                !tag.Equals("typewriter", StringComparison.OrdinalIgnoreCase) &&
                !tag.Equals("keyboard", StringComparison.OrdinalIgnoreCase) &&
                !tag.Equals("mechanical", StringComparison.OrdinalIgnoreCase));

            return string.IsNullOrWhiteSpace(tag)
                ? "General"
                : CultureInfo.CurrentCulture.TextInfo.ToTitleCase(tag.Replace('-', ' '));
        }
    }

    private void RefreshPackLibrary(string? preferredPackId = null)
    {
        string? previousSelection = preferredPackId
            ?? (PacksList.SelectedItem as PackListItem)?.Metadata.Id
            ?? _activePack?.Id;

        string? priorityPackId = preferredPackId ?? _settings.ActiveSoundPackId;

        IEnumerable<PackListItem> matches = _packs
            .Where(PackMatchesCurrentFilters)
            .Select(pack => new PackListItem(pack, _settings.FavoriteSoundPackIds.Contains(pack.Id)));
        List<PackListItem> visiblePacks = ((PackSortComboBox.SelectedItem as string) switch
        {
            PackSort.Name => matches.OrderBy(item => item.Name, StringComparer.OrdinalIgnoreCase),
            PackSort.Type => matches
                .OrderBy(item => HasTag(item.Metadata, "typewriter") ? 1 : HasTag(item.Metadata, "switch") ? 0 : 2)
                .ThenBy(item => item.Name, StringComparer.OrdinalIgnoreCase),
            PackSort.FavoritesFirst => matches
                .OrderBy(item => item.IsFavorite ? 0 : 1)
                .ThenBy(item => item.Name, StringComparer.OrdinalIgnoreCase),
            _ => matches
                .OrderBy(item => !string.IsNullOrWhiteSpace(priorityPackId) &&
                    item.Metadata.Id.Equals(priorityPackId, StringComparison.OrdinalIgnoreCase)
                        ? 0
                        : 1)
                .ThenBy(item => item.Name, StringComparer.OrdinalIgnoreCase)
        }).ToList();

        _refreshingPackLibrary = true;
        try
        {
            PacksList.Items.Clear();
            foreach (PackListItem item in visiblePacks)
            {
                PacksList.Items.Add(item);
            }

            // Filtering never selects a different pack: a selected row reads as the active one,
            // and clicking an already-selected row would not switch sounds. Only an explicit
            // request (startup, reload) falls back to the first row.
            PackListItem? selected = visiblePacks.FirstOrDefault(item =>
                !string.IsNullOrWhiteSpace(previousSelection) &&
                item.Metadata.Id.Equals(previousSelection, StringComparison.OrdinalIgnoreCase))
                ?? (preferredPackId is null ? null : visiblePacks.FirstOrDefault());
            PacksList.SelectedItem = selected;
            if (selected is not null)
            {
                PacksList.ScrollIntoView(selected);
            }
            RefreshSelectedPackDetails(selected?.Metadata ?? _activePack);
        }
        finally
        {
            _refreshingPackLibrary = false;
        }

        if (_showingFavoritePacks)
        {
            int favoriteCount = _packs.Count(pack => _settings.FavoriteSoundPackIds.Contains(pack.Id));
            PackCountText.Text = visiblePacks.Count == favoriteCount
                ? favoriteCount switch
                {
                    0 => "No favorites",
                    1 => "1 favorite",
                    _ => $"{favoriteCount} favorites"
                }
                : $"{visiblePacks.Count} of {favoriteCount} favorites";
        }
        else
        {
            PackCountText.Text = visiblePacks.Count == _packs.Count
                ? (_packs.Count == 1 ? "1 pack" : $"{_packs.Count} packs")
                : $"{visiblePacks.Count} of {_packs.Count} packs";
        }
        RefreshPackCategoryButtons();
        RefreshLibraryViewButtons();
    }

    private void RefreshLibraryViewButtons()
    {
        ApplyLibraryViewButtonState(BrowsePacksViewButton, !_showingFavoritePacks);
        ApplyLibraryViewButtonState(FavoritePacksViewButton, _showingFavoritePacks);
    }

    private void ApplyLibraryViewButtonState(System.Windows.Controls.Button button, bool selected)
    {
        button.Foreground = (MediaBrush)FindResource(selected ? "AccentHoverBrush" : "MutedTextBrush");
        button.FontWeight = selected ? FontWeights.SemiBold : FontWeights.Normal;
    }

    private void RefreshPackCategoryButtons()
    {
        string filter = PackTypeComboBox.SelectedItem as string ?? PackFilter.All;
        // Categories with no installed packs would only lead to an empty list.
        foreach ((System.Windows.Controls.Button button, string category) in new[]
        {
            (MechanicalCategoryButton, PackFilter.Switches), (TypewriterCategoryButton, PackFilter.Typewriters),
            (QuietCategoryButton, PackFilter.Quiet), (DigitalCategoryButton, PackFilter.Digital)
        })
        {
            button.Visibility = filter == category || _packs.Any(pack => PackMatchesCategory(pack, category))
                ? Visibility.Visible
                : Visibility.Collapsed;
        }

        ApplyCategoryButtonState(AllPacksCategoryButton, filter == PackFilter.All);
        ApplyCategoryButtonState(MechanicalCategoryButton, filter == PackFilter.Switches);
        ApplyCategoryButtonState(TypewriterCategoryButton, filter == PackFilter.Typewriters);
        ApplyCategoryButtonState(QuietCategoryButton, filter == PackFilter.Quiet);
        ApplyCategoryButtonState(DigitalCategoryButton, filter == PackFilter.Digital);
    }

    private void ApplyCategoryButtonState(System.Windows.Controls.Button button, bool selected)
    {
        button.Background = selected
            ? (MediaBrush)FindResource("AccentSoftBrush")
            : (MediaBrush)FindResource("PanelBrush");
        button.BorderBrush = selected
            ? (MediaBrush)FindResource("AccentBrush")
            : (MediaBrush)FindResource("ControlBorderBrush");
        button.Foreground = (MediaBrush)FindResource(selected ? "AccentHoverBrush" : "TextBrush");
        button.FontWeight = selected ? FontWeights.Bold : FontWeights.SemiBold;
    }

    private bool PackMatchesCurrentFilters(SoundPackMetadata pack)
    {
        if (_showingFavoritePacks && !_settings.FavoriteSoundPackIds.Contains(pack.Id))
        {
            return false;
        }

        string search = PackSearchTextBox.Text.Trim();
        if (!string.IsNullOrWhiteSpace(search) && !PackMatchesSearch(pack, search))
        {
            return false;
        }

        return PackMatchesCategory(pack, PackTypeComboBox.SelectedItem as string ?? PackFilter.All);
    }

    private static bool PackMatchesCategory(SoundPackMetadata pack, string filter) =>
        filter switch
        {
            PackFilter.Switches => HasTag(pack, "switch"),
            PackFilter.Typewriters => HasTag(pack, "typewriter"),
            PackFilter.Quiet => HasTag(pack, "quiet") || HasTag(pack, "soft") || HasTag(pack, "laptop"),
            PackFilter.Digital => HasTag(pack, "digital") || HasTag(pack, "terminal"),
            _ => true
        };

    private static bool PackMatchesSearch(SoundPackMetadata pack, string search) =>
        Contains(pack.Name, search) ||
        Contains(pack.Author, search) ||
        Contains(pack.Description, search) ||
        pack.Tags.Any(tag => Contains(tag, search));

    private static bool Contains(string value, string search) =>
        value.Contains(search, StringComparison.OrdinalIgnoreCase);

    private static bool HasTag(SoundPackMetadata pack, string tag) =>
        pack.Tags.Any(candidate => candidate.Equals(tag, StringComparison.OrdinalIgnoreCase));

    private static bool HasGroup(SoundPackMetadata? pack, string group) =>
        pack is not null &&
        pack.Groups.TryGetValue(group, out List<string>? files) &&
        files.Count > 0;

    private static bool HasAnyReleaseGroup(SoundPackMetadata? pack) =>
        pack is not null &&
        pack.Groups.Any(group =>
            group.Key.EndsWith("-release", StringComparison.OrdinalIgnoreCase) &&
            group.Value.Count > 0);

    private void RefreshSelectedPackDetails(SoundPackMetadata? pack)
    {
        if (pack is null)
        {
            SelectedPackNameText.Text = "No pack selected";
            SelectedPackAuthorText.Text = "";
            SelectedPackTypeText.Text = "";
            SelectedPackTraitText.Text = "";
            SelectedPackDescriptionText.Text = "Try another search or category.";
            SelectedPackVersionText.Text = "";
            SelectedPackReleasedText.Text = "";
            SelectedPackSizeText.Text = "";
            SelectedPackSummarySizeText.Text = "";
            SelectedPackSamplesText.Text = "";
            SelectedPackSummarySamplesText.Text = "";
            SelectedPackKeysText.Text = "";
            SelectedPackSummaryKeysText.Text = "";
            SelectedPackCompatibilityText.Text = "";
            SelectedPackSummaryCompatibilityText.Text = "";
            SelectedPackNotesText.Text = "";
            SelectedPackPreviewImage.Source = null;
            RefreshSelectedPackFavoriteButton(null);
            PackWaveformPreview.Peaks = [];
            AudioWaveformPreview.Peaks = [];
            return;
        }

        PackListItem item = new(pack);
        SelectedPackNameText.Text = item.Name;
        SelectedPackAuthorText.Text = item.AuthorLine;
        SelectedPackTypeText.Text = item.TypeLabel;
        SelectedPackTraitText.Text = item.TraitLabel;
        SelectedPackDescriptionText.Text = item.Description;
        SelectedPackPreviewImage.Source = CreatePackPreviewImageSource(pack);
        SelectedPackVersionText.Text = string.IsNullOrWhiteSpace(pack.Version) ? "Not specified" : pack.Version;
        SelectedPackReleasedText.Text = "Not specified";
        SelectedPackSizeText.Text = item.DetailLine;
        SelectedPackSummarySizeText.Text = item.DetailLine;
        SelectedPackSamplesText.Text = item.SampleCount.ToString("N0");
        SelectedPackSummarySamplesText.Text = item.SampleCount.ToString("N0");
        SelectedPackKeysText.Text = item.KeyCountText;
        SelectedPackSummaryKeysText.Text = item.KeyCountText;
        SelectedPackCompatibilityText.Text = "All keyboards";
        SelectedPackSummaryCompatibilityText.Text = "All keyboards";
        SelectedPackNotesText.Text = BuildPackNotes(pack);
        RefreshSelectedPackFavoriteButton(pack);
        RefreshWaveformPreview(pack);
    }

    private void RefreshSelectedPackFavoriteButton(SoundPackMetadata? pack)
    {
        bool isFavorite = pack is not null && _settings.FavoriteSoundPackIds.Contains(pack.Id);
        SelectedPackFavoriteButton.IsEnabled = pack is not null;
        SelectedPackFavoriteButton.Content = isFavorite ? "\uE735" : "\uE734";
        SelectedPackFavoriteButton.Foreground = isFavorite
            ? new SolidColorBrush(MediaColor.FromRgb(248, 201, 90))
            : (MediaBrush)FindResource("MutedTextBrush");
        SelectedPackFavoriteButton.ToolTip = isFavorite ? "Remove from favorites" : "Add to favorites";
    }

    private static string BuildPackNotes(SoundPackMetadata pack)
    {
        List<string> notes = [];
        if (!string.IsNullOrWhiteSpace(pack.License))
        {
            // Most pack licenses are already sentences ("CC0 1.0; see SOURCE.txt.").
            string license = pack.License.Trim();
            notes.Add(license.EndsWith('.') ? license : $"License: {license}.");
        }

        int groupCount = pack.Groups.Count(group => group.Value.Count > 0);
        if (groupCount > 0)
        {
            notes.Add(groupCount == 1 ? "1 sound group available." : $"{groupCount:N0} sound groups available.");
        }

        if (notes.Count == 0)
        {
            notes.Add("No additional notes.");
        }

        return string.Join(Environment.NewLine, notes);
    }

    private void RefreshWaveformPreview(SoundPackMetadata pack)
    {
        if (_audio is null || !_audio.TryGetLoadedPack(pack.Id, out LoadedSoundPack? loadedPack) || loadedPack is null)
        {
            PackWaveformPreview.Peaks = [];
            AudioWaveformPreview.Peaks = [];
            PackWaveformCaptionText.Text = _audio is null ? "" : "Loading…";
            _ = LoadWaveformInBackgroundAsync(pack);
            return;
        }

        LoadedSoundSample? sample = loadedPack.Samples
            .OrderBy(group => group.Key.Equals("normal", StringComparison.OrdinalIgnoreCase) ? 0 : 1)
            .SelectMany(group => group.Value)
            .FirstOrDefault(candidate => candidate.DecodedSamples.Length > 0);

        IReadOnlyList<double> peaks = sample is null
            ? []
            : _waveformPeakCache.GetPeaks(sample);
        PackWaveformPreview.Peaks = peaks;
        AudioWaveformPreview.Peaks = peaks;
        PackWaveformCaptionText.Text = sample is null
            ? ""
            : $"{Path.GetFileName(sample.RelativePath)}  ·  {sample.DecodedSamples.Length / sample.WaveFormat.Channels * 1000.0 / sample.WaveFormat.SampleRate:0} ms";
    }

    // Filtering or searching selects a pack without activating it; decode it off the UI
    // thread so its waveform still appears in the details panel.
    private async Task LoadWaveformInBackgroundAsync(SoundPackMetadata pack)
    {
        if (_audio is null || !_waveformLoadsInFlight.Add(pack.Id))
        {
            return;
        }

        try
        {
            LoadedSoundPack? loaded = await Task.Run(() =>
                _packLoader.Validate(pack).IsValid ? _packLoader.Load(pack) : null);
            if (loaded is null || _audio is null)
            {
                return;
            }

            if (!_audio.TryGetLoadedPack(pack.Id, out _))
            {
                _audio.LoadPack(loaded, makeActive: false);
            }

            if ((PacksList.SelectedItem as PackListItem)?.Metadata.Id.Equals(pack.Id, StringComparison.OrdinalIgnoreCase) == true)
            {
                RefreshWaveformPreview(pack);
            }
        }
        catch
        {
            // The details panel keeps an empty waveform; selecting the pack reports the error.
        }
        finally
        {
            _waveformLoadsInFlight.Remove(pack.Id);
        }
    }

    private static class PackFilter
    {
        public const string All = "All";
        public const string Switches = "Mechanical switches";
        public const string Typewriters = "Typewriters";
        public const string Quiet = "Quiet";
        public const string Digital = "Digital";
    }

    private static class PackSort
    {
        public const string ActiveFirst = "Sort: Active first";
        public const string Name = "Sort: Name A–Z";
        public const string Type = "Sort: Keyboards, typewriters";
        public const string FavoritesFirst = "Sort: Favorites first";
        public static readonly string[] All = [ActiveFirst, Name, Type, FavoritesFirst];
    }

}
