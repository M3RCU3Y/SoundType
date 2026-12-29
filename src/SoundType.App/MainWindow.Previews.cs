using System.IO;
using System.Windows;
using System.Windows.Controls;
using SoundType.App.Controls;
using SoundType.App.ViewModels;
using SoundType.Audio;
using SoundType.Core.Models;
using SoundType.Core.Rules;
using Button = System.Windows.Controls.Button;
using Brush = System.Windows.Media.Brush;

namespace SoundType.App;

public partial class MainWindow
{
    private readonly System.Windows.Threading.DispatcherTimer _noticeTimer = new() { Interval = TimeSpan.FromSeconds(3) };

    private void ShowNotice(string message)
    {
        _noticeTimer.Stop();
        NoticeText.Text = message;
        Notice.Visibility = Visibility.Visible;
        _noticeTimer.Start();
    }

    private async void TestRule_Click(object sender, RoutedEventArgs e)
    {
        AppRuleMode mode = GetSelectedRuleMode();
        if (mode == AppRuleMode.Disabled || RuleVolumeSlider.Value == 0 ||
            BlockedByAllowlist(mode, NormalizeRuleProcessName(ProcessRuleTextBox.Text)))
        {
            ShowNotice("This rule silences typing.");
            return;
        }
        SoundPackMetadata? pack = mode == AppRuleMode.UseSpecificPack
            ? (RulePackComboBox.SelectedItem as PackListItem)?.Metadata : _activePack;
        if (pack is null || _audio is null) { ShowNotice("Choose an available pack to test the rule."); return; }
        double level = RuleVolumeSlider.Value;
        try
        {
            if (!_audio.TryGetLoadedPack(pack.Id, out _))
            {
                LoadedSoundPack loaded = await Task.Run(() => _packLoader.Load(pack));
                if (!RulesPage.IsVisible || _updateInstallStarted) return;
                _audio.LoadPack(loaded, makeActive: false);
            }
            KeyIdentity key = new("A", "A", KeyCategory.Character);
            string group = _playbackProfile.ResolveGroup(key, pack);
            bool played = _audio.TryPlay(new PlaybackRequest
            {
                SoundPackId = pack.Id, Key = key, SoundGroup = group,
                VolumeMultiplier = level * _settings.GroupVolumes.GetVolumeForGroup(group)
            });
            ShowNotice(played ? $"{pack.Name}  ·  {level:0%} rule volume" : "Preview unavailable");
        }
        catch (Exception ex) { ShowPackError(ex.Message); }
    }

    private CancellationTokenSource? _demo;
    private string? _demoPackId;

    private void PreviewVolumeChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
    {
        if (_loading) return;
        _settings.PreviewVolume = e.NewValue;
        _ = SaveSettingsAsync();
    }

    private void PreviousBell_Click(object sender, RoutedEventArgs e) => StepBell(-1);
    private void NextBell_Click(object sender, RoutedEventArgs e) => StepBell(1);

    private void StepBell(int step)
    {
        int count = EnterDingSoundComboBox.Items.Count;
        if (count == 0) return;
        CancelHoverPreview();
        EnterDingSoundComboBox.SelectedIndex = (EnterDingSoundComboBox.SelectedIndex + step + count) % count;
        TryPlayEnterDing(new KeyIdentity("Enter", "Enter", KeyCategory.Special), _foreground.ProcessName, 1);
    }

    private void SetDemoPack(string? id)
    {
        _demoPackId = id;
        foreach (PackListItem item in PacksList.Items)
            item.SetPlaying(item.Metadata.Id == id);
    }

    private void ShowCredits_Click(object sender, RoutedEventArgs e)
    {
        if (_activePack is { } pack)
            System.Windows.MessageBox.Show(this, $"{pack.Name} — {pack.Author}\n\n{pack.Description}\n\n{BuildPackNotes(pack)}",
                "Source and license", MessageBoxButton.OK, MessageBoxImage.Information);
    }

    private void PlayRowDemo_Click(object sender, RoutedEventArgs e)
    {
        e.Handled = true;
        if (sender is Button { Tag: PackListItem item }) StartDemo(item.Metadata);
    }

    private void ToggleDemo_Click(object sender, RoutedEventArgs e)
    {
        if (_demo is not null) StopDemo();
        else if (_activePack is { } pack) StartDemo(pack);
    }

    private void HighlightPad(string? group)
    {
        foreach (Button pad in KeyPads.Children)
        {
            bool selected = Equals(group, pad.Tag);
            pad.Background = (Brush)FindResource(selected ? "AccentSoftBrush" : "PanelElevatedBrush");
            pad.BorderBrush = (Brush)FindResource(selected ? "AccentBrush" : "ControlBorderHoverBrush");
            pad.Foreground = (Brush)FindResource(selected ? "AccentHoverBrush" : "TextBrush");
        }
    }

    private Button? _demoButton;
    private bool _playingPair;

    private void StopDemo()
    {
        if (_demo is null) return;
        _demo.Cancel();
        _demoButton?.ClearValue(Button.ContentProperty);
        _demoButton = null;
        _playingPair = false;
        StudioPage.PlayPair.Content = "Play A → B";
        StudioPage.PlayPair.Tag = Symbol.Play;
        StudioPage.Progress.Value = 0;
        _demo = null;
        SetDemoPack(null);
        DemoLabel.Text = "Play typing demo";
        TestMixButton.Content = "Test mix";
        TestMixButton.Tag = Symbol.Play;
        DemoGlyph.Kind = Symbol.Play;
        OutputDemo.ToolTip = "Play typing demo";
        SoundPreviewTitle.Text = "Sound preview";
        HighlightPad("normal");
        if (_activePack is { } pack) RefreshWaveformPreview(pack);
    }

    private bool PlayPreview(SoundPackMetadata pack, string group, KeyIdentity key, CancellationToken token, SoundMix? mix = null) =>
        _audio?.TryPlay(new PlaybackRequest
        {
            SoundPackId = pack.Id, SoundGroup = group, Key = key,
            PreviewCancellation = token, PreviewMix = mix,
            VolumeMultiplier = mix is null ? _settings.PreviewVolume :
                mix.Levels.GetVolumeForGroup(group.Replace("-release", "", StringComparison.OrdinalIgnoreCase))
        }) == true;

    private bool _savingDemo;

    private async Task SaveTypingDemoAsync(SoundPackMetadata pack)
    {
        if (_savingDemo || _updateInstallStarted) return;
        var name = string.Concat(pack.Name.Split(Path.GetInvalidFileNameChars()));
        var dialog = new Microsoft.Win32.SaveFileDialog
        {
            Title = "Save typing demo with current effects and Enter bell",
            Filter = "Stereo WAV audio (*.wav)|*.wav",
            FileName = $"{name[..Math.Min(name.Length, 80)]} - SoundType.wav",
            DefaultExt = ".wav",
            OverwritePrompt = true
        };
        if (dialog.ShowDialog(this) != true) return;
        if (!Path.GetExtension(dialog.FileName).Equals(".wav", StringComparison.OrdinalIgnoreCase))
        {
            ShowNotice("Use a .wav filename to save a typing demo.");
            return;
        }

        _savingDemo = true;
        try
        {
            var mix = SoundMix.Capture(pack.Name, _settings);
            mix.PackId = pack.Id;
            var bellPack = _enterDingPack;
            string target = dialog.FileName;
            await Task.Run(async () =>
            {
                var loader = new SoundPackLoader();
                var bells = mix.BellEnabled && bellPack is not null ? loader.Load(bellPack) : null;
                byte[] audio = await TypingDemo.RenderWavAsync(loader.Load(pack), mix, bells);
                // A failed render or write leaves any previously selected file intact.
                string temp = Path.Combine(Path.GetDirectoryName(target)!, $".soundtype-{Guid.NewGuid():N}.tmp");
                try
                {
                    await File.WriteAllBytesAsync(temp, audio);
                    File.Move(temp, target, overwrite: true);
                }
                finally { File.Delete(temp); }
            });
            ShowNotice($"Saved {Path.GetFileName(target)}");
        }
        catch (Exception ex) { ShowNotice($"Could not save demo. {ex.Message}"); }
        finally { _savingDemo = false; }
    }

    private void StartDemo(SoundPackMetadata pack) =>
        PlayDemo(pack, AudioPage.Visibility == Visibility.Visible ? SoundMix.Capture("Test mix", _settings) : null);

    private async void PlayDemo(SoundPackMetadata pack, SoundMix? mix = null, Button? source = null, SoundPackMetadata? followUp = null)
    {
        bool toggleOff = followUp is null && _demoPackId == pack.Id && _demoButton == source;
        StopDemo();
        if (toggleOff || _audio is null || _updateInstallStarted) return;
        using CancellationTokenSource session = new();
        _demo = session;
        _playingPair = followUp is not null;
        if (_playingPair)
        {
            StudioPage.PlayPair.Content = "Stop pair";
            StudioPage.PlayPair.Tag = Symbol.Stop;
        }
        CancellationToken token = session.Token;
        TestMixButton.Content = "Stop mix";
        TestMixButton.Tag = Symbol.Stop;
        DemoLabel.Text = "Stop demo";
        DemoGlyph.Kind = Symbol.Stop;
        OutputDemo.ToolTip = "Stop demo";
        try
        {
            await PlayPhraseAsync(pack, mix, source, token);
            if (followUp is not null)
            {
                await Task.Delay(230, token);
                await PlayPhraseAsync(followUp, null, StudioPage.PlayB, token);
            }
        }
        catch (OperationCanceledException) when (token.IsCancellationRequested) { }
        catch (Exception ex)
        {
            ShowPackError(ex.Message);
        }
        finally
        {
            if (ReferenceEquals(_demo, session)) StopDemo();
        }
    }

    private async Task PlayPhraseAsync(SoundPackMetadata pack, SoundMix? mix, Button? source, CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        _demoButton?.ClearValue(Button.ContentProperty);
        _demoButton = source;
        if (source is not null) source.Content = Symbol.Stop;
        bool compare = source == StudioPage.PlayA || source == StudioPage.PlayB;
        SetDemoPack(pack.Id);
        SoundPreviewTitle.Text = "Playing · " + pack.Name;
        if (_audio is null) return;
        if (!_audio.TryGetLoadedPack(pack.Id, out _))
        {
            LoadedSoundPack loaded = await Task.Run(() => _packLoader.Load(pack), token);
            token.ThrowIfCancellationRequested();
            _audio.LoadPack(loaded, makeActive: false);
        }

        int step = 0;
        foreach ((string code, int interval) in TypingDemo.Phrase)
        {
            token.ThrowIfCancellationRequested();
            KeyIdentity key = TypingDemo.Key(code);
            string group = AudioPage.Visibility == Visibility.Visible ? _playbackProfile.ResolveGroup(key, pack) : RuleEngine.ResolveGroup(key, pack);
            if (!PlayPreview(pack, group, key, token, mix))
            {
                ShowNotice("Preview unavailable. Check your audio output.");
                StopDemo();
                return;
            }
            HighlightPad(code.Length == 1 ? "normal" : code.ToLowerInvariant());
            RefreshWaveformPreview(pack, group);
            if (compare)
            {
                StudioPage.Wave.Peaks = PackWaveformPreview.Peaks;
                StudioPage.Progress.Value = 100.0 * ++step / TypingDemo.Phrase.Count;
            }
            int delay = compare ? (int)(interval / StudioPage.Tempo.Value) : interval;
            if (code == "Enter" && mix?.BellEnabled == true && TryLoadEnterDingPack())
            {
                _audio.TryPlay(new PlaybackRequest
                {
                    Key = key, SoundGroup = TypingDemo.BellGroup(mix.Bell),
                    SoundPackId = EnterDingPackId, VolumeMultiplier = mix.BellVolume,
                    BypassSoundShaping = true, UsePackSampleSelection = true, PreviewCancellation = token
                });
                delay = 1250;
            }
            int down = TypingDemo.HoldMilliseconds(delay);
            await Task.Delay(down, token);
            HighlightPad(null);
            if (RuleEngine.ResolveReleaseGroup(pack, group) is { } release)
                PlayPreview(pack, release, key, token, mix);
            await Task.Delay(delay - down, token);
        }
    }

    private CancellationTokenSource? _hoverPreview;

    private void CancelHoverPreview()
    {
        _hoverPreview?.Cancel();
        _hoverPreview?.Dispose();
        _hoverPreview = null;
    }

    private void PreviewRow_MouseLeave(object sender, System.Windows.Input.MouseEventArgs e) => CancelHoverPreview();
    private void BellPreview_DropDownClosed(object? sender, EventArgs e) => CancelHoverPreview();
    private void BellPreview_PreviewMouseWheel(object sender, System.Windows.Input.MouseWheelEventArgs e) => CancelHoverPreview();
    private void BellRow_MouseEnter(object sender, System.Windows.Input.MouseEventArgs e)
    {
        if (EnterDingSoundComboBox.IsDropDownOpen &&
            sender is ComboBoxItem { Content: EnterDingSoundListItem item } row && _enterDingPack is not null)
            BeginHoverPreview(row, _enterDingPack, TypingDemo.BellGroup(item.SoundGroup), 1, delayMilliseconds: 160);
    }

    private async void BeginHoverPreview(FrameworkElement row, SoundPackMetadata pack, string group, int count, int delayMilliseconds = 280)
    {
        CancelHoverPreview();
        if (_audio is null || !IsActive || _updateInstallStarted) return;
        _hoverPreview = new CancellationTokenSource();
        CancellationToken token = _hoverPreview.Token;
        try
        {
            await Task.Delay(delayMilliseconds, token);
            if (!row.IsMouseOver || !IsActive) return;
            if (!_audio.TryGetLoadedPack(pack.Id, out _))
            {
                LoadedSoundPack loaded = await Task.Run(() => _packLoader.Load(pack), token);
                token.ThrowIfCancellationRequested();
                _audio.LoadPack(loaded, makeActive: false);
            }
            for (int i = 0; i < count; i++)
            {
                token.ThrowIfCancellationRequested();
                if (!row.IsMouseOver || !IsActive) return;
                _audio.TryPlay(new PlaybackRequest
                {
                    SoundPackId = pack.Id, SoundGroup = group,
                    Key = new KeyIdentity("Preview", "Preview", KeyCategory.Special),
                    BypassSoundShaping = pack.Id == EnterDingPackId,
                    UsePackSampleSelection = pack.Id == EnterDingPackId,
                    PreviewCancellation = token, VolumeMultiplier = pack.Id == EnterDingPackId ? _settings.EnterDingVolume : 0.8
                });
                if (i + 1 < count) await Task.Delay(210, token);
            }
        }
        catch (OperationCanceledException) { }
        catch (Exception ex) when (ex is IOException or InvalidOperationException or UnauthorizedAccessException or NotSupportedException)
        {
            // A broken optional preview must not interrupt navigation or change the active pack.
            System.Diagnostics.Debug.WriteLine($"Pack preview failed: {ex.Message}");
        }
    }

    private void AudioPresets_Click(object sender, RoutedEventArgs e)
    {
        ContextMenu menu = new();
        menu.Items.Add(CreateMenuItem("Flat", (_, args) => PresetFlat_Click(sender, args)));
        menu.Items.Add(CreateMenuItem("Warm", (_, args) => PresetWarm_Click(sender, args)));
        menu.Items.Add(CreateMenuItem("Thock", (_, args) => PresetThock_Click(sender, args)));
        menu.Items.Add(CreateMenuItem("Crisp", (_, args) => PresetCrisp_Click(sender, args)));
        menu.Items.Add(CreateMenuItem("Soft Night", (_, args) => PresetSoftNight_Click(sender, args)));
        OpenContextMenu(menu, sender as FrameworkElement);
    }
}
