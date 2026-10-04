using System.IO;
using System.Windows;
using System.Windows.Controls;
using SoundType.App.ViewModels;
using SoundType.Audio;
using SoundType.Core.Models;

namespace SoundType.App;

public partial class MainWindow
{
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
            BeginHoverPreview(row, _enterDingPack, ResolveEnterDingSoundGroup(item.SoundGroup), 1, delayMilliseconds: 160);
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
        menu.PlacementTarget = sender as UIElement;
        menu.IsOpen = true;
    }
}
