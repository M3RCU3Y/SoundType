using SoundType.Core.Models;

namespace SoundType.App;

public partial class MainWindow
{
    private SoundPackMetadata? _preparedRulePack;

    // Resolve against the same settings snapshot and foreground process as the keyboard hook.
    // Changes to unrelated controls (e.g. a volume slider) must not restart a pending decode.
    private async Task PrepareForegroundRulePackAsync()
    {
        if (_audio is null || _shutdownCleanupStarted) return;
        SoundPackMetadata? pack = null;
        if (_playbackProfile.ResolveRulePackForCache(_foreground.ProcessName, _preparedRulePack?.Id) is { } id)
            _packsById.TryGetValue(id, out pack);

        if (ReferenceEquals(_preparedRulePack, pack)) return;
        _preparedRulePack = pack;
        try
        {
            await _audio.PrepareRulePackAsync(pack, _packLoader.Load);
        }
        catch (Exception ex)
        {
            if (_shutdownCleanupStarted || !ReferenceEquals(_preparedRulePack, pack)) return;
            (System.Windows.Application.Current as App)?.ErrorLog.TryWrite("Could not load app rule pack", ex);
            if (IsVisible) ShowNotice("Couldn’t load the pack for this app. Check App Rules.");
        }
    }
}
