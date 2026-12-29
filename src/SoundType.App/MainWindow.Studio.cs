using System.Windows;
using System.Windows.Input;
using System.Windows.Media.Imaging;
using SoundType.App.Controls;
using SoundType.Core.Models;
using Button = System.Windows.Controls.Button;
using ComboBox = System.Windows.Controls.ComboBox;
using Forms = System.Windows.Forms;

namespace SoundType.App;

public partial class MainWindow
{
    private SoundMix? _undoMix;
    private IReadOnlyList<SoundPackMetadata>? _studioLibrary;
    private readonly SoundMix[] _scenes =
    [
        Scene("Deep Focus", "soundtype-midnight-marble", "Thock", "ding-22", 0.28),
        Scene("After Hours", "soundtype-willow-air", "Soft Night", null, 0),
        Scene("Press Room", "soundtype-night-press", "Typewriter", "ding-21", 0.33)
    ];

    private static SoundMix Scene(string name, string packId, string eq, string? bell, double volume)
    {
        SoundMix mix = new()
        {
            Name = name, PackId = packId, Bell = bell ?? "random",
            BellEnabled = bell is not null, BellVolume = volume,
            PitchVariation = 0.02, VariationAmount = 0.45
        };
        mix.Eq.SetPreset(eq);
        if (eq == "Soft Night")
            mix.Levels = new() { Normal = 0.51, Space = 0.43, Enter = 0.55, Backspace = 0.48, Tab = 0.46 };
        return mix;
    }

    private void ShowStudio_Click(object sender, RoutedEventArgs e) => ShowPage(StudioPage);

    private void ConfigureStudio()
    {
        StudioPage.Listen += (button, mix) =>
        {
            if (_packsById.TryGetValue(mix.PackId, out var pack)) PlayDemo(pack, mix, button);
            else ShowNotice("Install the missing pack to preview this mix.");
        };
        StudioPage.Apply += async mix => await ApplyStudioMixAsync(mix);
        StudioPage.Delete += async mix =>
        {
            if (!ConfirmMixAction($"Delete “{mix.Name}” from My mixes?")) return;
            StopDemo();
            _settings.SavedMixes.RemoveAll(item => item.Name == mix.Name);
            RefreshStudio();
            await SaveSettingsAsync();
        };
        StudioPage.Save.Click += async (_, _) => await SaveMixAsync();
        StudioPage.MixName.KeyDown += async (_, e) =>
        {
            if (e.Key != Key.Enter) return;
            e.Handled = true;
            await SaveMixAsync();
        };
        ConfigureDeck(StudioPage.PackA, StudioPage.PlayA, StudioPage.UseA);
        ConfigureDeck(StudioPage.PackB, StudioPage.PlayB, StudioPage.UseB);
        StudioPage.PlayPair.Click += (_, _) =>
        {
            if (_playingPair) StopDemo();
            else if (StudioPage.PackA.SelectedItem is PackListItem a && StudioPage.PackB.SelectedItem is PackListItem b)
                PlayDemo(a.Metadata, source: StudioPage.PlayA, followUp: b.Metadata);
        };
        StudioPage.Shuffle.Click += (_, _) =>
        {
            int count = StudioPage.PackA.Items.Count;
            if (count < 2) return;
            int first = Random.Shared.Next(count);
            int second = (first + Random.Shared.Next(1, count)) % count;
            if (first == StudioPage.PackA.SelectedIndex && second == StudioPage.PackB.SelectedIndex)
                (first, second) = (second, first);
            StudioPage.PackA.SelectedIndex = first;
            StudioPage.PackB.SelectedIndex = second;
        };
    }

    private void ConfigureDeck(ComboBox selector, Button play, Button use)
    {
        selector.SelectionChanged += (_, _) =>
        {
            if (_playingPair || _demoButton == play) StopDemo();
            StudioPage.PlayPair.IsEnabled = StudioPage.PackA.SelectedIndex >= 0 && StudioPage.PackB.SelectedIndex >= 0;
            use.IsEnabled = play.IsEnabled = selector.SelectedItem is PackListItem;
        };
        play.Click += (_, _) =>
        {
            if (selector.SelectedItem is PackListItem item) PlayDemo(item.Metadata, source: play);
        };
        use.Click += async (_, _) =>
        {
            if (selector.SelectedItem is not PackListItem item) return;
            var mix = SoundMix.Capture(item.Name, _settings);
            mix.PackId = item.Metadata.Id;
            await ApplyStudioMixAsync(mix);
        };
    }

    private void ComparePack(SoundPackMetadata pack)
    {
        ShowPage(StudioPage);
        StudioPage.PackB.SelectedValue = pack.Id;
        StudioPage.PackA.SelectedValue = _activePack?.Id;
        if (StudioPage.PackA.SelectedIndex == StudioPage.PackB.SelectedIndex)
            StudioPage.PackA.SelectedIndex = StudioPage.PackB.SelectedIndex == 0 ? 1 : 0;
    }

    private StudioControl.Card DescribeMix(SoundMix mix, bool scene = false)
    {
        _packsById.TryGetValue(mix.PackId, out var pack);
        var image = pack is null ? null : GetLibraryRow(pack).PreviewImage;
        if (scene)
        {
            var cover = new BitmapImage();
            cover.BeginInit();
            cover.UriSource = new Uri($"pack://application:,,,/SoundType;component/Assets/{mix.Name.Replace(" ", "")}.png");
            cover.DecodePixelWidth = 960;
            cover.CacheOption = BitmapCacheOption.OnLoad;
            cover.EndInit();
            cover.Freeze();
            image = cover;
        }
        var eq = mix.Eq.Enabled ? mix.Eq.PresetName + " EQ" : "EQ off";
        var bell = mix.BellEnabled ? EnterDingSounds.FirstOrDefault(item => item.SoundGroup == mix.Bell)?.ToString() ?? "Random bell" : "Bell off";
        return new(mix, image, $"{pack?.Name ?? "Missing pack"}  ·  {eq}", bell);
    }

    private void RefreshStudio()
    {
        if (_studioLibrary != _packs)
        {
            _studioLibrary = _packs;
            StudioPage.Scenes.ItemsSource = _scenes.Select(mix => DescribeMix(mix, true)).ToList();
            var choices = RulePackComboBox.Items.OfType<PackListItem>().OrderBy(item => item.Name).ToList();
            StudioPage.PackA.SelectedValuePath = StudioPage.PackB.SelectedValuePath = "Metadata.Id";
            StudioPage.PackA.ItemsSource = StudioPage.PackB.ItemsSource = choices;
            StudioPage.PackA.SelectedValue = _activePack?.Id;
            StudioPage.PackB.SelectedValue = _scenes.FirstOrDefault(mix => mix.PackId != _activePack?.Id)?.PackId;
            if (StudioPage.PackB.SelectedIndex < 0)
                StudioPage.PackB.SelectedItem = choices.FirstOrDefault(c => c.Metadata != _activePack);
            StudioPage.Shuffle.IsEnabled = choices.Count > 1;
        }
        PageSubtitleText.Text = _settings.SavedMixes.Count > 0 && _activePack is not null
            ? "Now using " + _activePack.Name : "Mixes & comparison";
        var current = DescribeMix(SoundMix.Capture("Current", _settings));
        StudioPage.CurrentCover.ImageSource = current.Cover;
        StudioPage.CurrentName.Text = "Now using " + (_activePack?.Name ?? "no pack");
        StudioPage.CurrentEffects.Text = (_settings.Eq.Enabled ? _settings.Eq.PresetName + " EQ" : "EQ off") + "  ·  " + current.BellLabel;
        StudioPage.Current.Visibility = _settings.SavedMixes.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
        StudioPage.Saved.ItemsSource = _settings.SavedMixes.Select(mix => DescribeMix(mix)).ToList();
        StudioPage.Wave.Peaks = PackWaveformPreview.Peaks;
        UndoMixButton.IsEnabled = _undoMix is not null;
        UndoMixButton.ToolTip = _undoMix is null ? "Switch sounds in Studio to enable undo" : "Return to " + ResolvePackDisplayName(_undoMix.PackId);
    }

    private bool ConfirmMixAction(string message) =>
        System.Windows.MessageBox.Show(this, message, "SoundType Studio", MessageBoxButton.YesNo,
            MessageBoxImage.Question, MessageBoxResult.No) == MessageBoxResult.Yes;

    private async Task SaveMixAsync()
    {
        if (_activePack is null) { ShowNotice("Choose a pack to save a mix."); return; }
        var mix = SoundMix.Capture(StudioPage.MixName.Text, _settings);
        if (mix.Name.Length == 0)
        {
            ShowNotice("Give your mix a name first.");
            StudioPage.MixName.Focus();
            return;
        }
        var existing = _settings.SavedMixes.Find(m => m.Name.Equals(mix.Name, StringComparison.OrdinalIgnoreCase));
        if (existing is not null && !ConfirmMixAction($"Replace “{existing.Name}” with your current sound?")) return;
        StopDemo();
        if (existing is not null) _settings.SavedMixes.Remove(existing);
        _settings.SavedMixes.Insert(0, mix);
        StudioPage.MixName.Clear();
        RefreshStudio();
        await SaveSettingsAsync();
        ShowNotice($"Saved {mix.Name} to My mixes.");
    }

    private async void UndoMix_Click(object sender, RoutedEventArgs e)
    {
        if (_undoMix is { } previous) await ApplyStudioMixAsync(previous, undo: true);
    }

    private async Task ApplyStudioMixAsync(SoundMix mix, bool undo = false)
    {
        if (_updateInstallStarted) return;
        if (!_packsById.TryGetValue(mix.PackId, out var pack))
        {
            ShowNotice("Install the missing pack before using this mix.");
            return;
        }
        StopDemo();
        var previous = SoundMix.Capture("Previous sound", _settings);
        if (_audio is null || !await ActivatePackAsync(pack) || _activePack != pack)
        {
            ShowNotice("Couldn’t switch sounds. Check the pack and audio output.");
            return;
        }
        _undoMix = undo ? null : previous;
        var wasLoading = _loading;
        _loading = true;
        try
        {
            mix.ApplyTo(_settings);
            _lastChannelVolumes.Clear();
            RebuildPlaybackProfile();
            BindSettingsToUi();
            RefreshPackLibrary(pack.Id, fallbackToFirst: false);
            if (StudioPage.Visibility == Visibility.Visible) RefreshStudio();
        }
        finally { _loading = wasLoading; }
        await SaveSettingsAsync();
        ShowNotice(undo ? "Restored your previous sound." : $"Now using {mix.Name}");
    }

    private Forms.ToolStripMenuItem CreateMixMenu() => TrayMenuRenderer.Dynamic("Studio mixes", items =>
    {
        foreach (var mix in _scenes.Concat(_settings.SavedMixes))
        {
            if (mix == _settings.SavedMixes.FirstOrDefault()) items.Add(new Forms.ToolStripSeparator());
            var item = items.Add(mix.Name.Replace("&", "&&"));
            item.Enabled = _packsById.TryGetValue(mix.PackId, out var pack);
            if (pack is not null && GetLibraryRow(pack).PreviewImage is { } cover)
                TrayMenuRenderer.SetImage(item, cover);
            item.Click += async (_, _) => await ApplyStudioMixAsync(mix);
        }
    });
}
