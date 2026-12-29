using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Net.Http;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Animation;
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

namespace SoundType.App;

public partial class MainWindow : Window
{
    private const int ToggleHotkeyId = 0x534B;
    private const string EnterDingPackId = "soundtype-enter-ding";
    private static readonly TimeSpan EnterDingMinimumInterval = TimeSpan.FromMilliseconds(150);
    private static readonly IReadOnlyList<EnterDingSoundListItem> EnterDingSounds =
    [
        new("random", "Random"),
        new("ding-21", "Brass Plunger"),
        new("ding-22", "Porcelain Drop"),
        new("ding-23", "Crystal Tick"),
        new("ding-24", "Amber Bell"),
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
    private readonly List<string> _startupWarnings = [];
    private string? _globalHotkeyWarning;
    private readonly Dictionary<string, DateTimeOffset> _lastAcceptedKeyDownByCode = new(StringComparer.OrdinalIgnoreCase);
    private readonly DebouncedAsyncAction _settingsSaveQueue;
    private readonly WaveformPeakCache _waveformPeakCache = new();
    private AudioEngine? _audio;
    private AppSettings _settings = new();
    private RuntimePlaybackProfile _playbackProfile = RuntimePlaybackProfile.FromSettings(new AppSettings());
    private IReadOnlyList<SoundPackMetadata> _packs = [];
    private readonly Dictionary<string, PackListItem> _libraryRows = new(StringComparer.OrdinalIgnoreCase);
    private IReadOnlyDictionary<string, SoundPackMetadata> _packsById = new Dictionary<string, SoundPackMetadata>(StringComparer.OrdinalIgnoreCase);
    private HashSet<string> _releasePackIds = new(StringComparer.OrdinalIgnoreCase);
    private readonly DispatcherTimer _packSearchTimer = new() { Interval = TimeSpan.FromMilliseconds(140) };
    private SoundPackMetadata? _enterDingPack;
    private SoundPackMetadata? _activePack;
    private string? _activatingPackId;
    private Task<bool> _packActivationTask = Task.FromResult(false);
    private HwndSource? _hotkeySource;
    private ForegroundApp _foreground;
    private string? _selectedPacksFolder;
    private bool _loading = true;
    private bool _exitRequested;
    private bool _shutdownCleanupStarted;
    private bool _shutdownCleanupComplete;
    private bool _packFiltersConfigured;
    private bool _refreshingPackLibrary;
    private bool _showingFavoritePacks;
    private bool _updatingAppRuleEditor;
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
        UpdateStatusText.Text = $"SoundType v{AppVersion.ToString(3)}";
        // Use the designed content size as the lower bound for the layout, even
        // on a short work area. Fixed-height rows must fit above the window edge.
        var layout = new System.Windows.Size(Width, Height);
        MinWidth = Math.Min(MinWidth, SystemParameters.WorkArea.Width);
        MinHeight = Math.Min(MinHeight, SystemParameters.WorkArea.Height);
        Width = Math.Min(Width, SystemParameters.WorkArea.Width);
        Height = Math.Min(Height, SystemParameters.WorkArea.Height);
        SizeChanged += (_, _) =>
        {
            double scale = Math.Min(1, Math.Min(ActualWidth / layout.Width, ActualHeight / layout.Height));
            WorkspaceScale.ScaleX = WorkspaceScale.ScaleY = scale;
            System.Windows.Shell.WindowChrome.GetWindowChrome(this).CaptionHeight = 96 * scale;
        };
        _settingsSaveQueue = new DebouncedAsyncAction(
            TimeSpan.FromMilliseconds(400),
            async cancellationToken =>
            {
                // Take a consistent UI-thread snapshot before normalizing or writing on the worker.
                var json = await Dispatcher.InvokeAsync(() => System.Text.Json.JsonSerializer.SerializeToUtf8Bytes(_settings));
                var snapshot = System.Text.Json.JsonSerializer.Deserialize<AppSettings>(json)!;
                await _settingsService.SaveAsync(snapshot, cancellationToken);
            });
        BuildEqBandControls();
        ConfigureStudio();
        StateChanged += WindowStateChanged;
        IsVisibleChanged += (_, _) => UpdateWindowActivity();
        LabPage.Audition += AuditionKey;
        LabPage.ChangePack += async direction => await ActivateAdjacentPackAsync(direction);
        _packsRoot = Path.Combine(PortableInstallation.RootDirectory, "assets", "packs");
        Loaded += MainWindow_Loaded;
        Closing += MainWindow_Closing;
        Activated += (_, _) =>
        {
            if (!_loading && !_shutdownCleanupStarted) RefreshCurrentApp(onlyWhenChanged: true);
        };
        Deactivated += (_, _) =>
        {
            CancelHoverPreview();
            StopDemo();
            // Let Windows finish transferring focus before resolving the new process.
            Dispatcher.InvokeAsync(() =>
            {
                if (!_loading && !_shutdownCleanupStarted) RefreshCurrentApp(onlyWhenChanged: true);
            });
        };
        PreviewKeyDown += MainWindow_PreviewKeyDown;
        _keyboardHook.KeyPressed += KeyboardHook_KeyPressed;
        _keyboardHook.HandlerFaulted += (_, ex) =>
            (System.Windows.Application.Current as App)?.ErrorLog.TryWrite("Key handler failed", ex);
        _activeAppTimer.Tick += (_, _) => RefreshCurrentApp(onlyWhenChanged: true);
        _outputMeterTimer.Tick += (_, _) => RefreshOutputMeter();
        _packSearchTimer.Tick += PackSearchTimer_Tick;
        _noticeTimer.Tick += (_, _) => { _noticeTimer.Stop(); Notice.Visibility = Visibility.Collapsed; };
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

        string? processName = _foreground.ProcessName;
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
            : profile.ResolveGroup(e.Key, decisionPack);
        string? soundGroup = e.IsRelease ? RuleEngine.ResolveReleaseGroup(decisionPack, baseGroup) : baseGroup;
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
            PlayCachedEnterDing(e.Key, processName, decision.VolumeMultiplier);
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

    private async Task LoadPacksAsync()
    {
        _waveformPeakCache.Clear();
        _libraryRows.Clear();
        DirectorySizeCache.Clear();
        _artworkPack = null;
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
        foreach (SoundPackMetadata pack in _packs)
        {
            RulePackComboBox.Items.Add(GetLibraryRow(pack));
        }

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
        }
        else
        {
            PackValidationText.Text = "No sound packs were found. Run tools/generate-placeholder-sounds.ps1 from the repo root.";
            PackCountText.Text = "No packs available.";
            RefreshSelectedPackDetails(null);
        }
        _ = PrepareForegroundRulePackAsync();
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

    private void LibraryLayout_Changed(object sender, RoutedEventArgs e)
    {
        if (_loading || _settings.ShowPackGallery == (sender == CoverView)) return;
        _settings.ShowPackGallery = sender == CoverView;
        ApplyLibraryLayout();
        _ = SaveSettingsAsync();
    }

    private void ApplyLibraryLayout()
    {
        bool gallery = _settings.ShowPackGallery;
        (gallery ? CoverView : ListView).IsChecked = true;
        // Keep the same ListBox, selection, favorites, filters and in-flight demo.
        PacksList.ItemsPanel = (ItemsPanelTemplate)PacksList.Resources[gallery ? "PackGrid" : "PackRows"];
        PacksList.ItemTemplate = (DataTemplate)PacksList.Resources[gallery ? "PackCoverTemplate" : "PackRowTemplate"];
        if (PacksList.SelectedItem is { } selected)
            Dispatcher.InvokeAsync(() =>
            {
                if (PacksList.SelectedItem == selected) PacksList.ScrollIntoView(selected);
            }, DispatcherPriority.Loaded);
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
            ShowPackError(string.Join(Environment.NewLine, validation.Errors));
            return false;
        }

        if (_audio is null)
        {
            _activePack = pack;
            _settings.ActiveSoundPackId = pack.Id;
            PackStateText.Text = "AUDIO UNAVAILABLE";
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
        DemoButton.IsEnabled = true;
        PackStateText.Text = "ACTIVE PACK";
        RefreshStatus();
        RefreshSelectedKeyInspector();
        RefreshSettingsOverview();
        _ = SaveSettingsAsync();
        return true;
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
            _audio.LoadPack(_packLoader.Load(_enterDingPack), makeActive: false);
            return true;
        }
        catch (Exception ex) when (ex is IOException or InvalidOperationException or InvalidDataException or UnauthorizedAccessException or NotSupportedException)
        {
            return false;
        }
    }

    private void TryPlayEnterDing(KeyIdentity key, string? processName, double volumeMultiplier)
    {
        if (TryLoadEnterDingPack()) PlayCachedEnterDing(key, processName, volumeMultiplier);
    }

    // The keyboard hook must never validate files or decode bells. Startup preloads this
    // system pack and explicit preview actions can retry if it was unavailable then.
    private void PlayCachedEnterDing(KeyIdentity key, string? processName, double volumeMultiplier)
    {
        string soundGroup = TypingDemo.BellGroup(_settings.EnterDingSoundGroup);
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

    private void BuildEqBandControls()
    {
        EqBandsPanel.Children.Clear();
        _eqBandSliders.Clear();

        for (int i = 0; i < EqSettings.BandCount; i++)
        {
            int frequency = EqSettings.Frequencies[i];
            Slider slider = new()
            {
                Style = (Style)FindResource("EqVerticalSliderStyle"),
                Minimum = -12,
                Maximum = 12,
                TickFrequency = 0.5,
                SmallChange = 0.5,
                LargeChange = 2,
                IsSnapToTickEnabled = true,
                AutoToolTipPlacement = System.Windows.Controls.Primitives.AutoToolTipPlacement.TopLeft,
                AutoToolTipPrecision = 1,
                Margin = new Thickness(0, 10, 0, 10),
                Tag = i
            };
            System.Windows.Automation.AutomationProperties.SetName(slider, $"{frequency} Hz gain in decibels");
            slider.MouseDoubleClick += (_, e) =>
            {
                slider.Value = 0;
                e.Handled = true;
            };
            slider.ValueChanged += EqSliderChanged;

            TextBlock labelText = new()
            {
                Text = FormatFrequency(frequency),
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
            stack.Children.Add(slider);
            stack.Children.Add(labelText);
            EqBandsPanel.Children.Add(stack);
            _eqBandSliders.Add(slider);
        }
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
        ApplyLibraryLayout();
        PreviewVolumeSlider.Value = _settings.PreviewVolume;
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
        MinimizeToTrayCheck.IsChecked = _settings.HideWhenMinimized;
        CloseToTrayCheck.IsChecked = _settings.MinimizeToTray;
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
        PreampSlider.Value = _settings.Eq.PreampDb;
        BalanceSlider.Value = _settings.Pan.Balance;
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

    private void RefreshStatus()
    {
        bool degraded = _settings.Enabled && _startupWarnings.Count > 0;
        string status = !_settings.Enabled
            ? "Paused"
            : degraded
                ? "Needs attention"
                : "Active";
        OutputWarning.Visibility = degraded ? Visibility.Visible : Visibility.Collapsed;
        OutputWarning.ToolTip = degraded ? string.Join(Environment.NewLine, _startupWarnings) : null;
        OutputMute.ToolTip = _settings.MasterVolume == 0 ? "Restore volume" : "Mute volume";
        VolumeIcon.Kind = _settings.MasterVolume switch
        {
            0 => Symbol.Muted,
            < 0.4 => Symbol.Quiet,
            _ => Symbol.Speaker
        };
        UpdateEnableButton();
        VolumeText.Text = $"{Math.Round(_settings.MasterVolume * 100)}%";
        PitchVariationText.Text = $"{Math.Round(PitchVariationSlider.Value)}%";
        RefreshKeyDebounceText();
        OutputPack.Text = _activePack?.Name ?? "No pack selected";
        var activeRow = _activePack is null ? null : GetLibraryRow(_activePack);
        OutputCover.ImageSource = activeRow?.PreviewImage;
        DefaultProfileText.Text = OutputPack.Text;
        DefaultProfileTagText.Text = activeRow?.TypeLabel ?? "Default";
        DefaultProfileImage.ImageSource = activeRow?.PreviewImage;
        if (RulesPage.IsVisible) RefreshRulePreview();
        OutputDescription.Text = activeRow is null ? "Choose in Library" : $"{activeRow.TypeLabel} · {activeRow.TraitLabel}";
        RevealOutputPack.ToolTip = activeRow is null ? "Open Library" : $"Show {activeRow.Name} in Library";
        OutputDemo.IsEnabled = activeRow is not null;
        LabPage.SetPack(OutputPack.Text, activeRow?.PreviewImage, _activePack?.PreviewAccent);
        Ribbon.SetAccent(_activePack?.PreviewAccent);
        Ribbon.Opacity = _settings.Enabled && _settings.MasterVolume > 0 ? 1 : 0.35;
        EnabledToggle.ToolTip = $"{(_settings.Enabled ? "Pause" : "Resume")} listening  ·  {_settings.GlobalToggleHotkey}";
        var trayTitle = $"SoundType · {status} · {OutputPack.Text} · {VolumeText.Text}";
        _trayIcon.Text = trayTitle.Length > 120 ? trayTitle[..119] + "…" : trayTitle;
        if (_trayIcon.ContextMenuStrip?.Items["enabled"] is Forms.ToolStripMenuItem enabledItem)
        {
            enabledItem.Checked = _settings.Enabled;
        }

        if (_trayIcon.ContextMenuStrip?.Items["pack"] is Forms.ToolStripMenuItem packItem)
        {
            packItem.Text = $"Pack: {OutputPack.Text.Replace("&", "&&")}";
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
        StartupStatusIcon.Kind = _settings.StartWithWindows ? Symbol.Ready : Symbol.Power;
        RefreshTrayStartupIcons();
    }

    private void RefreshTrayStartupIcons()
    {
        AnimateIconBrush(MinimizeToTrayIconPath, _settings.HideWhenMinimized);
        AnimateIconBrush(HideToTrayIconPath, _settings.MinimizeToTray);
        AnimateIconBrush(StartWithWindowsIconPath, _settings.StartWithWindows);
        AnimateIconBrush(StartHiddenInTrayIconPath, _settings.StartHiddenInTray);
    }

    private static void AnimateIconBrush(Glyph icon, bool enabled)
    {
        MediaColor target = enabled
            ? MediaColor.FromRgb(82, 226, 168)
            : MediaColor.FromRgb(167, 176, 184);
        if (!icon.IsVisible || !SystemParameters.ClientAreaAnimation)
        {
            icon.Foreground = new SolidColorBrush(target);
            return;
        }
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
        PackListItem? settingsItem = settingsDisplayPack is null ? null : GetLibraryRow(settingsDisplayPack);
        SettingsActivePackNameText.Text = settingsItem?.Name ?? "No pack selected";
        if (SettingsActivePackTypeText is not null)
        {
            SettingsActivePackTypeText.Text = settingsItem?.TypeLabel ?? "";
        }
        SettingsActivePackSizeText.Text = settingsItem?.DetailLine ?? "";
        SettingsActivePackPreviewImage.ImageSource = settingsItem?.PreviewImage;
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
        EnabledToggle.Content = _settings.Enabled ? "Listening" : "Paused";
    }

    private void ShowLibrary_Click(object sender, RoutedEventArgs e) => ShowPage(LibraryPage);
    private void ShowAudio_Click(object sender, RoutedEventArgs e) => ShowPage(AudioPage);
    private void ShowKeyboard_Click(object sender, RoutedEventArgs e) => ShowPage(KeyboardPage);
    private void ShowRules_Click(object sender, RoutedEventArgs e) => ShowPage(RulesPage);
    private void ShowSettings_Click(object sender, RoutedEventArgs e) => ShowPage(SettingsPage);
    private sealed record Section(FrameworkElement Page, System.Windows.Controls.Button Nav,
        FrameworkElement Actions, string Title, string? Subtitle);

    private void ShowPage(FrameworkElement activePage)
    {
        Section[] sections =
        [
            new(LibraryPage, LibraryNavButton, LibraryHeaderActions, "Library", null),
            new(StudioPage, StudioNavButton, StudioHeaderActions, "Studio", "Mixes & comparison"),
            new(AudioPage, AudioNavButton, AudioHeaderActions, "Audio Effects", "Tune playback"),
            new(LabPage, LabNavButton, LabHeaderActions, "Typing Lab", "Try your sound"),
            new(KeyboardPage, KeyboardNavButton, KeyboardHeaderActions, "Keyboard Rules", "Choose which keys make sound."),
            new(RulesPage, RulesNavButton, RulesHeaderActions, "App Rules", "Per-app sound profiles"),
            new(SettingsPage, SettingsNavButton, SettingsHeaderActions, "Settings", "Preferences")
        ];
        Section current = sections.Single(section => section.Page == activePage);
        bool wasVisible = activePage.Visibility == Visibility.Visible;
        CancelHoverPreview();
        StopDemo();
        foreach (var section in sections)
        {
            bool selected = section == current;
            section.Page.Visibility = section.Actions.Visibility = selected ? Visibility.Visible : Visibility.Collapsed;
            section.Actions.Opacity = 1;
            Selector.SetIsSelected(section.Nav, selected);
        }

        PageTitleText.Text = current.Title;
        PageSubtitleText.Text = current.Subtitle;
        PageSubtitleText.Visibility = current.Subtitle is null ? Visibility.Collapsed : Visibility.Visible;
        PageSubtitleText.Margin = new Thickness(28, 6, 0, 0);
        LibraryViewTabs.Visibility = activePage == LibraryPage ? Visibility.Visible : Visibility.Collapsed;
        if (activePage == LibraryPage) RefreshLibraryViewButtons();
        if (activePage == StudioPage) RefreshStudio();
        if (activePage == RulesPage)
        {
            RefreshRecentApps();
            RefreshRulePreview();
        }
        if (activePage == LabPage)
        {
            LabPage.FocusInput();
            ResumePracticeAfterClick(LabNavButton);
        }
        else LabPage.ClearSession();
        if (!wasVisible)
        {
            AnimatePageEntrance(activePage);
            AnimateHeaderElement(PageTitleText, 0);
            AnimateHeaderElement(PageSubtitleText, 35);
            AnimateHeaderElement(current.Actions, 55);
        }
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
        ShowTrayBalloon(_settings.Enabled ? "Listening resumed" : "Listening paused");
        await SaveSettingsAsync();
    }

    private void MainWindow_PreviewKeyDown(object sender, System.Windows.Input.KeyEventArgs e)
    {
        if (_recordingHotkeyTarget is not null)
        {
            CaptureHotkeyFromKeyDown(e);
            return;
        }

        if (e.Key == Key.Escape && _demo is not null)
        {
            StopDemo();
            e.Handled = true;
            return;
        }
        if ((KeyboardPage.IsVisible || LibraryPage.IsVisible) && e.Key == Key.F && Keyboard.Modifiers == ModifierKeys.Control)
        {
            var search = KeyboardPage.IsVisible ? KeyboardSearchTextBox : PackSearchTextBox;
            search.Focus();
            search.SelectAll();
            e.Handled = true;
            return;
        }
        if (IsInteractiveElement(Keyboard.FocusedElement as DependencyObject) && Keyboard.Modifiers == ModifierKeys.None)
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
        int count = PacksList.Items.Count;
        if (count == 0) return;
        int index = PacksList.SelectedIndex;
        int nextIndex = index < 0 ? (direction > 0 ? 0 : count - 1) : (index + direction + count) % count;
        if (PacksList.Items[nextIndex] is PackListItem item)
        {
            PacksList.ScrollIntoView(item);
            if (await SelectAndActivatePackAsync(item) && StudioPage.Visibility == Visibility.Visible)
                RefreshStudio();
        }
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

    private void RebuildPlaybackProfile()
    {
        _playbackProfile = RuntimePlaybackProfile.FromSettings(_settings);
        // When rules affect typing, detect focus changes promptly even while the UI is hidden.
        var interval = TimeSpan.FromMilliseconds(_settings.AppRules.Count > 0 ? 200 : 2000);
        if (_activeAppTimer.Interval != interval) _activeAppTimer.Interval = interval;
        _ = PrepareForegroundRulePackAsync();
    }

    private static readonly Version AppVersion = typeof(MainWindow).Assembly.GetName().Version ?? new Version(1, 0, 0);

    private async Task CheckForUpdatesAsync()
    {
        if (_updateInstallStarted || _updateCheckRunning) return;
        _updateCheckRunning = true;
        UpdateAvailableButton.IsEnabled = false;
        UpdateStatusText.Text = "Checking for updates…";
        try
        {
            UpdateCheckResult result = await _updateChecker.CheckLatestReleaseAsync(AppVersion);
            _latestReleaseUrl = result.ReleaseUrl;
            _latestPortableZipUrl = result.UpdateAvailable ? result.PortableZipUrl : null;
            _latestPortableChecksumUrl = result.UpdateAvailable ? result.PortableChecksumUrl : null;
            _latestReleaseVersion = result.UpdateAvailable ? result.LatestVersion : null;
            UpdateSymbol.Foreground = (MediaBrush)FindResource(result.UpdateAvailable ? "AccentBrush" : "TextBrush");
            UpdateSymbol.Kind = result.UpdateAvailable ? Symbol.Import : Symbol.Refresh;
            UpdateButtonLabel.Text = result.UpdateAvailable ? "Install update" : "Check for updates";
            string outcomeText = _updateOutcome is null ? "" : _updateOutcome.Succeeded
                ? $"Updated to {AppVersion.ToString(3)}. " : "Update failed. ";
            UpdateStatusText.Text = _updateOutcome is null && result.CheckSucceeded && !result.NewerReleaseAvailable && !result.UpdateAvailable
                ? $"v{AppVersion.ToString(3)}  ·  {result.StatusMessage}"
                : outcomeText + result.StatusMessage;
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
            ? new System.Drawing.Icon(iconPath, Forms.SystemInformation.SmallIconSize)
            : System.Drawing.SystemIcons.Application;
    }

    internal void RestoreForLaunch()
    {
        // Startup may still be loading packs; the app also checks RestoreRequested when ready.
        if (!_loading) ShowFromTray();
    }

    private void ShowFromTray()
    {
        ShowInTaskbar = true;
        if (WindowState == WindowState.Minimized) WindowState = WindowState.Normal;
        Show();
        Activate();
        RefreshTrayStatus();
    }

    private void HideToTray(bool showBalloon = true)
    {
        CancelHoverPreview();
        Hide();
        ShowInTaskbar = false;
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

    private void RevealOutputPack_Click(object sender, RoutedEventArgs e)
    {
        ShowPage(LibraryPage);
        if (_activePack is not { } pack) return;
        PackListItem row = GetLibraryRow(pack);
        if (!PacksList.Items.Contains(row)) ResetLibrary_Click(sender, e);
        if (PacksList.Items.Contains(row))
        {
            PacksList.ScrollIntoView(row);
            PacksList.Focus();
        }
    }

    private void MasterVolumeSlider_MouseWheel(object sender, MouseWheelEventArgs e)
    {
        MasterVolumeSlider.Value = Math.Clamp(MasterVolumeSlider.Value + e.Delta / 120d * 0.05, 0, 1);
        e.Handled = true;
    }

    private void MasterVolumeSlider_ValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
    {
        if (_loading) return;
        if (e.NewValue == 0 && e.OldValue > 0) _lastChannelVolumes[MasterVolumeSlider] = e.OldValue;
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
        if (_loading || _refreshingPackLibrary) return;
        StopDemo();
        RefreshSelectedPackDetails((PacksList.SelectedItem as PackListItem)?.Metadata);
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
        else if (e.Key == Key.Escape)
        {
            PackSearchTextBox.Clear();
            e.Handled = true;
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
        ClearSearchButton.Visibility = PackSearchTextBox.Text.Length > 0 ? Visibility.Visible : Visibility.Collapsed;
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

    private bool _showingNewPacks;

    private void NewPacksViewButton_Click(object sender, RoutedEventArgs e) =>
        SetLibraryFavoritesView(false, showNew: true);

    private void SetLibraryFavoritesView(bool showFavorites, bool showNew = false)
    {
        _showingNewPacks = showNew;
        _showingFavoritePacks = showFavorites;
        RefreshLibraryViewButtons();
        RefreshPackLibrary();
    }

    private void ResetLibrary_Click(object sender, RoutedEventArgs e)
    {
        PackSearchTextBox.Clear();
        _packSearchTimer.Stop();
        SetPackFilter(PackFilter.All);
        SetLibraryFavoritesView(false);
    }

    private void SelectedPackFavoriteButton_Click(object sender, RoutedEventArgs e)
    {
        e.Handled = true;
        if ((PacksList.SelectedItem as PackListItem)?.Metadata is { } selected) ToggleFavoritePack(selected);
        else if (_activePack is { } active) ToggleFavoritePack(active);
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

        RefreshPackLibrary();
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
        TryPlayEnterDing(new KeyIdentity("Enter", "Enter", KeyCategory.Special), _foreground.ProcessName, 1.0);
    private void PreviewSpace_Click(object sender, RoutedEventArgs e) => PreviewPackGroup("space");
    private void PreviewBackspace_Click(object sender, RoutedEventArgs e) => PreviewPackGroup("backspace");
    private void PreviewTab_Click(object sender, RoutedEventArgs e) => PreviewPackGroup("tab");

    private async void PreviewPackGroup(string group)
    {
        SoundPackMetadata? pack = (PacksList.SelectedItem as PackListItem)?.Metadata ?? _activePack;
        if (pack is null) return;
        StopDemo();
        if (!await ActivatePackAsync(pack) || _activePack != pack) return;
        KeyIdentity key = KeyboardPage.IsVisible ? new(_selectedKeyboardCode, _selectedKeyboardCode, KeyCategory.Special) :
            new("Preview", "Preview", KeyCategory.Special);
        if (!PlayPreview(pack, group, key, CancellationToken.None, LibraryPage.IsVisible ? null : SoundMix.Capture("Preview", _settings))) ShowNotice("Preview unavailable. Check your audio output.");
        RefreshWaveformPreview(pack, group);
        HighlightPad(group);
    }

    private void HeaderMore_Click(object sender, RoutedEventArgs e)
    {
        e.Handled = true;
        System.Windows.Controls.ContextMenu menu = new();
        if (_activePack is { } pack)
            menu.Items.Add(CreateMenuItem("Save demo as WAV…", async (_, _) => await SaveTypingDemoAsync(pack), Symbol.Export));
        menu.Items.Add(CreateMenuItem("Open Packs Folder", (_, _) => OpenFolder(_packsRoot), Symbol.Folder));
        menu.Items.Add(CreateMenuItem("Open Settings", (_, _) => ShowPage(SettingsPage), Symbol.Sliders));
        menu.Items.Add(new Separator());
        menu.Items.Add(CreateMenuItem("Reload Library", (_, _) => RefreshPackLibrary(_activePack?.Id), Symbol.Refresh));
        OpenContextMenu(menu, sender as FrameworkElement);
    }

    private void PackRowMenuButton_Click(object sender, RoutedEventArgs e)
    {
        e.Handled = true;
        if (sender is not System.Windows.Controls.Button button || button.Tag is not PackListItem item)
        {
            return;
        }

        OpenPackActions(button, item, PlacementMode.Bottom);
    }

    private void PacksList_RightButtonDown(object sender, MouseButtonEventArgs e)
    {
        // Right-click opens the actions without activating a different pack.
        if (e.OriginalSource is DependencyObject target && PacksList.ContainerFromElement(target) is ListBoxItem)
            e.Handled = true;
    }

    private void PacksList_ContextMenuOpening(object sender, ContextMenuEventArgs e)
    {
        if (e.OriginalSource is not DependencyObject target ||
            PacksList.ContainerFromElement(target) is not ListBoxItem { DataContext: PackListItem item } row) return;
        e.Handled = true;
        OpenPackActions(row, item, e.CursorLeft < 0 ? PlacementMode.Bottom : PlacementMode.MousePoint);
    }

    private void OpenPackActions(FrameworkElement source, PackListItem item, PlacementMode placement)
    {
        System.Windows.Controls.ContextMenu menu = new();
        menu.Items.Add(CreateMenuItem("Use This Pack", async (_, _) => await SelectAndActivatePackAsync(item), Symbol.Check));
        menu.Items.Add(CreateMenuItem("Compare in Studio", (_, _) => ComparePack(item.Metadata), Symbol.Compare));
        menu.Items.Add(CreateMenuItem("Play typing demo", (_, _) => StartDemo(item.Metadata), Symbol.Play));
        menu.Items.Add(CreateMenuItem("Save demo as WAV…", async (_, _) => await SaveTypingDemoAsync(item.Metadata), Symbol.Export));
        menu.Items.Add(CreateMenuItem(item.FavoriteToolTip, (_, _) => ToggleFavoritePack(item.Metadata), item.FavoriteGlyph));
        menu.Items.Add(new Separator());
        menu.Items.Add(CreateMenuItem("Open Pack Folder", (_, _) => OpenFolder(item.Metadata.FolderPath), Symbol.Folder));
        OpenContextMenu(menu, source, placement);
    }

    private async Task<bool> SelectAndActivatePackAsync(PackListItem item)
    {
        PacksList.SelectedItem = item;
        return await ActivatePackAsync(item.Metadata);
    }

    private static MenuItem CreateMenuItem(string header, RoutedEventHandler click, Symbol glyph = Symbol.Equalizer)
    {
        MenuItem item = new() { Header = header, Icon = new Glyph { Kind = glyph, Size = 17 } };
        item.Click += click;
        return item;
    }

    private void OpenContextMenu(System.Windows.Controls.ContextMenu menu, FrameworkElement? placementTarget, PlacementMode placement = PlacementMode.Bottom)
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
        menu.Placement = placement;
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

    private string BuildImportResultMessage(string action, SoundPackMetadata metadata)
    {
        SoundPackValidationResult validation = _packLoader.Validate(metadata, analyzeAudioQuality: true);
        return validation.Warnings.Count == 0
            ? $"{action} {metadata.Name}."
            : $"{action} {metadata.Name}. Warning: {validation.Warnings[0]}";
    }

    private async Task ReloadPacksAndSelectAsync(string packId)
    {
        // A replacement can reuse an ID, including one currently decoding or selected.
        CancelHoverPreview();
        Interlocked.Increment(ref _packActivationVersion);
        _activatingPackId = null;
        _audio?.InvalidatePack(packId);
        ResetLibrary_Click(this, new RoutedEventArgs());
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
        ShowNotice(message);
    }

    private void OpenPackFolder_Click(object sender, RoutedEventArgs e)
    {
        OpenFolder(SettingsPage.IsVisible ? _selectedPacksFolder ?? _packsRoot : _activePack?.FolderPath ?? _packsRoot);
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

    private static string ToTitleCase(string value) =>
        value.Length == 0 ? value : char.ToUpperInvariant(value[0]) + value[1..];

    private void SettingsCheckChanged(object sender, RoutedEventArgs e)
    {
        if (_loading) return;
        _settings.IgnoreKeyRepeats = IgnoreRepeatsCheck.IsChecked == true;
        _settings.EnterDingEnabled = EnterDingEnabledCheck.IsChecked == true;
        _settings.MinimizeToTray = CloseToTrayCheck.IsChecked == true;
        _settings.HideWhenMinimized = MinimizeToTrayCheck.IsChecked == true;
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
        await _settingsSaveQueue.FlushAsync();
        RefreshSettingsOverview();
        ShowNotice("Settings saved");
    }

    private async void ResetSettingsToDefaults_Click(object sender, RoutedEventArgs e)
    {
        if (System.Windows.MessageBox.Show(this, "Reset audio, shortcuts, favorites and rules to their defaults? Installed packs will be kept.",
            "Reset SoundType", MessageBoxButton.YesNo, MessageBoxImage.Question, MessageBoxResult.No) != MessageBoxResult.Yes) return;
        bool wasLoading = _loading;
        _loading = true;
        _previousKeyRules = null;
        _settings = new AppSettings
        {
            StartWithWindows = _startup.IsEnabled(),
            SavedMixes = _settings.SavedMixes
        };
        _undoMix = null;
        LinkMixer.IsChecked = false;
        _lastChannelVolumes.Clear();
        RebuildPlaybackProfile();
        BindSettingsToUi();
        BuildKeyRules();
        ResetLibrary_Click(sender, e);
        SelectPackInLibrary(_settings.ActiveSoundPackId);
        RefreshSelectedPackDetails((PacksList.SelectedItem as PackListItem)?.Metadata);
        RegisterGlobalHotkey();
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

    private void PreampChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
    {
        if (_loading) return;
        _settings.Eq.PreampDb = e.NewValue;
        if (e.NewValue != 0) EqEnabledCheck.IsChecked = true;
        EqChanged(sender, e);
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
        if (_loading || sender is not Slider { Tag: int band }) return;
        _settings.Eq.SetBandGainDb(band, e.NewValue);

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
        _settings.Pan.Balance = BalanceSlider.Value;
        if ((sender == BalanceSlider || sender == PanStrengthSlider) && !_settings.Pan.Enabled)
        {
            PanEnabledCheck.IsChecked = true;
            return;
        }
        _settings.Pan.Normalize();
        if (_audio is not null)
        {
            _audio.Pan = _settings.Pan;
        }
        RefreshPanText();
        _ = SaveSettingsAsync();
    }

    private bool _syncingMixer;
    private bool _mutingChannel;
    private readonly Dictionary<Slider, double> _lastChannelVolumes = [];

    private void MuteChannel_Click(object sender, RoutedEventArgs e)
    {
        if (sender is System.Windows.Controls.Button { Tag: Slider slider })
            ToggleVolume(slider == MasterMixSlider ? MasterVolumeSlider : slider);
    }

    private void ToggleVolume(Slider slider)
    {
        _mutingChannel = true;
        try
        {
            if (slider.Value == 0) slider.Value = _lastChannelVolumes.GetValueOrDefault(slider, 0.72);
            else
            {
                _lastChannelVolumes[slider] = slider.Value;
                slider.Value = 0;
            }
        }
        finally { _mutingChannel = false; }
    }

    private void GroupVolumeSliderChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
    {
        if (_loading || _syncingMixer) return;
        if (LinkMixer.IsChecked == true && !_mutingChannel && AudioPage.IsVisible)
        {
            _syncingMixer = true;
            try
            {
                foreach (Slider channel in new[] { NormalVolumeSlider, EnterVolumeSlider, SpaceVolumeSlider, BackspaceVolumeSlider, TabVolumeSlider })
                    channel.Value = e.NewValue;
            }
            finally { _syncingMixer = false; }
        }
        _settings.GroupVolumes.Normal = NormalVolumeSlider.Value;
        _settings.GroupVolumes.Enter = EnterVolumeSlider.Value;
        _settings.GroupVolumes.Space = SpaceVolumeSlider.Value;
        _settings.GroupVolumes.Backspace = BackspaceVolumeSlider.Value;
        _settings.GroupVolumes.Tab = TabVolumeSlider.Value;
        _settings.GroupVolumes.Clamp();
        RefreshSelectedKeyInspector();
        _ = SaveSettingsAsync();
    }

    private void RefreshEqText()
    {
        _settings.Eq.Normalize();
        for (int i = 0; i < _eqBandSliders.Count; i++)
            _eqBandSliders[i].ToolTip = $"{EqSettings.Frequencies[i]} Hz  ·  {FormatDb(_settings.Eq.BandGainsDb[i])}\nDouble-click to reset this band.";

        foreach (System.Windows.Controls.Button button in EqPresetButtons.Children.OfType<System.Windows.Controls.Button>())
        {
            if (button == EqMoreButton) continue;
            if (Equals(button.Content, _settings.Eq.PresetName))
                button.Style = (Style)FindResource("EqSelectedPresetButtonStyle");
            else button.ClearValue(StyleProperty);
        }
        EqPresetText.Text = _settings.Eq.Enabled
            ? $"{_settings.Eq.PresetName} EQ"
            : "Bypassed";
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
        StereoOutputLevel level = _audio?.TakeOutputPeak() ?? default;
        Ribbon.Update(Math.Max(level.Left, level.Right));
        if (!AudioPage.IsVisible) return;
        LeftOutputMeter.Update(level.Left);
        RightOutputMeter.Update(level.Right);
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

    private void PresetFlat_Click(object sender, RoutedEventArgs e) => ApplyEqPreset("Flat");
    private void PresetWarm_Click(object sender, RoutedEventArgs e) => ApplyEqPreset("Warm");
    private void PresetThock_Click(object sender, RoutedEventArgs e) => ApplyEqPreset("Thock");
    private void PresetCrisp_Click(object sender, RoutedEventArgs e) => ApplyEqPreset("Crisp");
    private void PresetSoftNight_Click(object sender, RoutedEventArgs e) => ApplyEqPreset("Soft Night");
    private void PresetDeep_Click(object sender, RoutedEventArgs e) => ApplyEqPreset("Deep");
    private void PresetBright_Click(object sender, RoutedEventArgs e) => ApplyEqPreset("Bright");
    private void PresetTypewriter_Click(object sender, RoutedEventArgs e) => ApplyEqPreset("Typewriter");

    private void EqMoreButton_Click(object sender, RoutedEventArgs e)
    {
        if (EqMoreButton.ContextMenu is null)
        {
            return;
        }

        EqMoreButton.ContextMenu.PlacementTarget = EqMoreButton;
        EqMoreButton.ContextMenu.IsOpen = true;
    }

    private void ApplyEqPreset(string name)
    {
        if (name == "Flat") _settings.Eq.PreampDb = 0;
        _settings.Eq.SetPreset(name);
        _loading = true;
        PreampSlider.Value = _settings.Eq.PreampDb;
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
        StopDemo();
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
        _trayIcon.ContextMenuStrip?.Dispose();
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

    private SoundPackMetadata? _artworkPack;

    private void ShowPackArtwork(SoundPackMetadata? pack)
    {
        if (ReferenceEquals(_artworkPack, pack) && pack is not null) return;
        _artworkPack = pack;
        StudioArtwork.ImageSource = pack is null ? null : PackArtwork.Spotlight(pack) ??
            (ImageSource)FindResource(HasTag(pack, "typewriter") ? "TypewriterArt" : HasTag(pack, "switch") ? "SwitchArt" : "KeyboardArt");
        if (SystemParameters.ClientAreaAnimation && SpotlightFrame.IsVisible)
            SpotlightFrame.BeginAnimation(OpacityProperty, new DoubleAnimation(0.38, 1, TimeSpan.FromMilliseconds(210))
                { DecelerationRatio = 0.85, FillBehavior = FillBehavior.Stop });
    }

    private sealed class PackListItem(SoundPackMetadata metadata, bool isFavorite = false) : System.ComponentModel.INotifyPropertyChanged
    {
        public event System.ComponentModel.PropertyChangedEventHandler? PropertyChanged;
        private bool _playing;
        public Symbol DemoIcon => _playing ? Symbol.Stop : Symbol.Play;
        public string DemoTip => _playing ? $"Stop {Name} demo" : $"Hear {Name} without switching packs";

        public void SetPlaying(bool playing)
        {
            if (_playing == playing) return;
            _playing = playing;
            PropertyChanged?.Invoke(this, new(nameof(DemoIcon)));
            PropertyChanged?.Invoke(this, new(nameof(DemoTip)));
        }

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
        private readonly PackArtwork.Covers _covers = PackArtwork.CreateCovers(metadata);
        public ImageSource? PreviewImage => _covers.Thumbnail;
        public ImageSource GalleryImage => _covers.Gallery;
        public Symbol FavoriteGlyph => IsFavorite ? Symbol.Favorite : Symbol.Star;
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
                return "Mechanical";
            }

            if (metadata.Tags.Any(tag => tag.Equals("laptop", StringComparison.OrdinalIgnoreCase)))
            {
                return "Laptop";
            }

            return HasTag(metadata, "keyboard") ? "Keyboard" : "Pack";
        }

        private static string ResolveTraitLabel(SoundPackMetadata metadata)
        {
            if (HasTag(metadata, "keyboardsounds-pro"))
            {
                return metadata.Id.ToLowerInvariant() switch
                {
                    "ksp-mx-blue" => "Clicky",
                    "ksp-mx-brown" or "ksp-holy-panda" => "Tactile",
                    "ksp-opera-gx" => "Crisp",
                    _ when HasTag(metadata, "low-profile") => "Low profile",
                    _ => "Linear"
                };
            }
            string? tag = metadata.Tags.FirstOrDefault(tag =>
                !tag.Equals("switch", StringComparison.OrdinalIgnoreCase) &&
                !tag.Equals("typewriter", StringComparison.OrdinalIgnoreCase) &&
                !tag.Equals("keyboard", StringComparison.OrdinalIgnoreCase) &&
                !tag.Equals("laptop", StringComparison.OrdinalIgnoreCase) &&
                !tag.Equals("mechanical", StringComparison.OrdinalIgnoreCase));

            return string.IsNullOrWhiteSpace(tag)
                ? "General"
                : CultureInfo.CurrentCulture.TextInfo.ToTitleCase(tag.Replace('-', ' '));
        }
    }

    private PackListItem GetLibraryRow(SoundPackMetadata pack)
    {
        bool favorite = _settings.FavoriteSoundPackIds.Contains(pack.Id);
        if (!_libraryRows.TryGetValue(pack.Id, out var row) || row.IsFavorite != favorite)
            _libraryRows[pack.Id] = row = new PackListItem(pack, favorite);
        return row;
    }

    private void RefreshPackLibrary(string? preferredPackId = null, bool fallbackToFirst = true)
    {
        StopDemo();
        string? previousSelection = preferredPackId
            ?? (PacksList.SelectedItem as PackListItem)?.Metadata.Id
            ?? _activePack?.Id;

        string? priorityPackId = preferredPackId ?? _settings.ActiveSoundPackId;

        IEnumerable<PackListItem> matches = _packs
            .Where(PackMatchesCurrentFilters)
            .Select(GetLibraryRow);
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
            // One collection reset avoids repeated layout and accessibility updates.
            PacksList.ItemsSource = visiblePacks;

            // Filtering never selects a different pack: a selected row reads as the active one,
            // and clicking an already-selected row would not switch sounds. Only an explicit
            // request (startup, reload) falls back to the first row.
            PackListItem? selected = visiblePacks.FirstOrDefault(item =>
                !string.IsNullOrWhiteSpace(previousSelection) &&
                item.Metadata.Id.Equals(previousSelection, StringComparison.OrdinalIgnoreCase))
                ?? (preferredPackId is null || !fallbackToFirst ? null : visiblePacks.FirstOrDefault());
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

        EmptyLibrary.Visibility = visiblePacks.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
        EmptyLibraryTitle.Text = _showingFavoritePacks ? "No favorites here" : "No matching packs";
        EmptyLibraryHint.Text = _showingFavoritePacks ? "Star a pack to save it here, or clear your filters." : "Try another name or category.";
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
        else if (_showingNewPacks)
        {
            PackCountText.Text = $"{visiblePacks.Count} new";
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
        ApplyLibraryViewButtonState(BrowsePacksViewButton, !_showingFavoritePacks && !_showingNewPacks);
        ApplyLibraryViewButtonState(NewPacksViewButton, _showingNewPacks);
        ApplyLibraryViewButtonState(FavoritePacksViewButton, _showingFavoritePacks);
    }

    private void ApplyLibraryViewButtonState(System.Windows.Controls.Button button, bool selected)
    {
        button.Background = selected ? (MediaBrush)FindResource("AccentSoftBrush") : System.Windows.Media.Brushes.Transparent;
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
        if (_showingNewPacks && !HasTag(pack, "soundtype-original")) return false;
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
            SelectedPackSummarySizeText.Text = "";
            SelectedPackSummarySamplesText.Text = "";
            SelectedPackSummaryKeysText.Text = "";
            ShowPackArtwork(null);
            DemoButton.IsEnabled = false;
            RefreshSelectedPackFavoriteButton(null);
            PackWaveformPreview.Peaks = [];
            AudioWaveformPreview.Peaks = [];
            return;
        }

        PackListItem item = GetLibraryRow(pack);
        SelectedPackNameText.Text = item.Name;
        SelectedPackAuthorText.Text = item.AuthorLine;
        SelectedPackTypeText.Text = item.TypeLabel;
        SelectedPackTraitText.Text = item.TraitLabel;
        SelectedPackDescriptionText.Text = item.Description;
        ShowPackArtwork(pack);
        bool isActive = ReferenceEquals(pack, _activePack);
        DemoButton.IsEnabled = _audio is not null && isActive;
        PackStateText.Text = isActive ? "ACTIVE PACK" : "LOADING PACK";
        HighlightPad("normal");
        SelectedPackVersionText.Text = string.IsNullOrWhiteSpace(pack.Version) ? "Not specified" : pack.Version;
        SelectedPackSummarySizeText.Text = item.DetailLine;
        SelectedPackSummarySamplesText.Text = item.SampleCount.ToString("N0");
        SelectedPackSummaryKeysText.Text = item.KeyCountText;
        RefreshSelectedPackFavoriteButton(pack);
        RefreshWaveformPreview(pack);
    }

    private void RefreshSelectedPackFavoriteButton(SoundPackMetadata? pack)
    {
        bool isFavorite = pack is not null && _settings.FavoriteSoundPackIds.Contains(pack.Id);
        SelectedPackFavoriteButton.IsEnabled = pack is not null;
        SelectedPackFavoriteButton.Content = isFavorite ? Symbol.Favorite : Symbol.Star;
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

    private static LoadedSoundSample? FindWaveformSample(LoadedSoundPack pack, string groupName) =>
        pack.Samples.OrderBy(group => group.Key.Equals(groupName, StringComparison.OrdinalIgnoreCase) ? 0 :
                group.Key.Equals("normal", StringComparison.OrdinalIgnoreCase) ? 1 : 2)
            .SelectMany(group => group.Value)
            .FirstOrDefault(candidate => candidate.DecodedSamples.Length > 0);

    private void RefreshWaveformPreview(SoundPackMetadata pack, string groupName = "normal")
    {
        if (_audio is null || !_audio.TryGetLoadedPack(pack.Id, out LoadedSoundPack? loadedPack) || loadedPack is null)
        {
            PackWaveformPreview.Peaks = [];
            AudioWaveformPreview.Peaks = [];
            PackWaveformCaptionText.Text = _audio is null ? "" : "Loading…";
            AudioLengthText.Text = AudioClipText.Text = "";
            return;
        }

        LoadedSoundSample? sample = FindWaveformSample(loadedPack, groupName);

        IReadOnlyList<double> peaks = sample is null
            ? []
            : _waveformPeakCache.GetPeaks(sample);
        PackWaveformPreview.Peaks = peaks;
        AudioWaveformPreview.Peaks = peaks;
        AudioLengthText.Text = sample is null ? "" : $"{sample.DecodedSamples.Length / sample.WaveFormat.Channels * 1000.0 / sample.WaveFormat.SampleRate:0} ms";
        AudioClipText.Text = sample is null ? "" : Path.GetFileName(sample.RelativePath);
        PackWaveformCaptionText.Text = sample is null
            ? ""
            : $"{AudioClipText.Text}  ·  {AudioLengthText.Text}";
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
        public const string Type = "Sort: Type";
        public const string FavoritesFirst = "Sort: Favorites first";
        public static readonly string[] All = [ActiveFirst, Name, Type, FavoritesFirst];
    }

}
