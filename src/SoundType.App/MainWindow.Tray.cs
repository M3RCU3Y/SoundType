using System.Windows;
using SoundType.App.Controls;
using SoundType.Core.Models;
using Forms = System.Windows.Forms;

namespace SoundType.App;

public partial class MainWindow
{
    private void ConfigureTray()
    {
        Forms.ContextMenuStrip menu = new();
        TrayMenuRenderer.Style(menu);

        var title = new Forms.ToolStripMenuItem("SoundType") { Name = "brand", Enabled = false };
        TrayMenuRenderer.SetImage(title, BrandMark.Source);
        menu.Items.Add(title);

        var packs = TrayMenuRenderer.Dynamic("Switch pack", PopulateTrayPacks);
        packs.Name = "pack";
        menu.Items.Add(packs);
        var mixes = CreateMixMenu();
        TrayMenuRenderer.SetImage(mixes, SectionArt.Studio);
        menu.Items.Add(mixes);
        var next = Action("Next pack", Symbol.Next, async (_, _) => await ActivateAdjacentPackAsync(1));
        var previous = Action("Previous pack", Symbol.Previous, async (_, _) => await ActivateAdjacentPackAsync(-1));

        var update = Action("Install update", Symbol.Import, async (_, _) => await StartPortableUpdateAsync());
        update.Name = "update";
        update.Visible = false;
        menu.Items.Add(new Forms.ToolStripSeparator());

        Forms.ToolStripMenuItem enabled = new("Listening") { Name = "enabled", Checked = _settings.Enabled, CheckOnClick = true };
        enabled.Click += async (_, _) =>
        {
            _settings.Enabled = enabled.Checked;
            EnabledToggle.IsChecked = _settings.Enabled;
            RefreshStatus();
            await SaveSettingsAsync();
        };
        menu.Items.Add(enabled);
        var volume = TrayMenuRenderer.Dynamic("Volume", PopulateTrayVolume);
        menu.Items.Add(volume);
        menu.Items.Add(new Forms.ToolStripSeparator());
        var open = Action("Open SoundType", Symbol.Launch, (_, _) => ShowFromTray());
        var hide = Action("Hide to tray", Symbol.MinimizeToTray, (_, _) => HideToTray(showBalloon: false));
        Action("Exit", Symbol.Power, (_, _) =>
        {
            _exitRequested = true;
            Close();
        });

        _trayIcon.Icon = CreateTrayIcon();
        _trayIcon.ContextMenuStrip = menu;
        _trayIcon.Visible = true;
        _trayIcon.MouseClick += (_, e) =>
        {
            if (e.Button == Forms.MouseButtons.Left) ShowFromTray();
        };
        menu.Opening += (_, _) =>
        {
            hide.Visible = IsVisible;
            enabled.ShortcutKeyDisplayString = _settings.GlobalToggleHotkey;
            open.Text = IsVisible ? "Bring to front" : "Open SoundType";
            next.Enabled = previous.Enabled = PacksList.Items.Count > 0;
            next.ShortcutKeyDisplayString = NextPackHotkeyText.Text;
            previous.ShortcutKeyDisplayString = PreviousPackHotkeyText.Text;
            volume.Text = $"Volume  ·  {VolumeText.Text}";
            TrayMenuRenderer.SetIcon(volume, VolumeIcon.Kind);
            TrayMenuRenderer.SetImage(packs, OutputCover.ImageSource ?? SectionArt.Library);
        };

        Forms.ToolStripMenuItem Action(string label, Symbol glyph, EventHandler handler)
        {
            var item = new Forms.ToolStripMenuItem(label, null, handler);
            TrayMenuRenderer.SetIcon(item, glyph);
            menu.Items.Add(item);
            return item;
        }
    }

    private void PopulateTrayPacks(Forms.ToolStripItemCollection items)
    {
        var rows = _packs.Select(GetLibraryRow).OrderBy(row => row.Name, StringComparer.CurrentCultureIgnoreCase).ToList();
        AddGroup("Favorites", rows.Where(row => row.IsFavorite));
        AddGroup("Mechanical switches", rows.Where(row => HasTag(row.Metadata, "switch")), "SwitchArt");
        AddGroup("Typewriters", rows.Where(row => HasTag(row.Metadata, "typewriter") && !HasTag(row.Metadata, "switch")), "TypewriterArt");
        AddGroup("Keyboards & other", rows.Where(row => !HasTag(row.Metadata, "switch") && !HasTag(row.Metadata, "typewriter")), "KeyboardArt");
        if (items.Count != 0) items.Add(new Forms.ToolStripSeparator());
        var browse = items.Add("Open Library", null, (_, _) =>
        {
            ShowFromTray();
            RevealOutputPack_Click(this, new RoutedEventArgs());
        });
        TrayMenuRenderer.SetIcon(browse, Symbol.Library);

        void AddGroup(string label, IEnumerable<PackListItem> group, string? art = null)
        {
            var entries = group.ToList();
            if (entries.Count == 0) return;
            var submenu = TrayMenuRenderer.Dynamic(label.Replace("&", "&&"), children =>
            {
                foreach (var row in entries)
                {
                    var choice = new Forms.ToolStripMenuItem(row.Name.Replace("&", "&&"))
                    {
                        Checked = row.Metadata.Id == _activePack?.Id
                    };
                    if (!choice.Checked && row.PreviewImage is { } cover) TrayMenuRenderer.SetImage(choice, cover);
                    choice.Click += async (_, _) => await SwitchFromTrayAsync(row.Metadata);
                    children.Add(choice);
                }
            });
            if (art is null) TrayMenuRenderer.SetIcon(submenu, Symbol.Favorite);
            else TrayMenuRenderer.SetImage(submenu, (System.Windows.Media.ImageSource)FindResource(art));
            items.Add(submenu);
        }
    }

    private async Task SwitchFromTrayAsync(SoundPackMetadata pack)
    {
        if (_updateInstallStarted || !_packsById.ContainsKey(pack.Id)) return;
        StopDemo();
        if (!await ActivatePackAsync(pack) || _activePack != pack) return;
        // Keep search and category filters intact even when the chosen pack is outside the view.
        RefreshPackLibrary(pack.Id, fallbackToFirst: false);
        if (StudioPage.Visibility == Visibility.Visible) RefreshStudio();
    }

    private void PopulateTrayVolume(Forms.ToolStripItemCollection items)
    {
        var mute = items.Add(OutputMute.ToolTip?.ToString(), null, (_, _) => ToggleVolume(MasterVolumeSlider));
        TrayMenuRenderer.SetIcon(mute, MasterVolumeSlider.Value == 0 ? Symbol.Speaker : Symbol.Muted);
        items.Add(new Forms.ToolStripSeparator());
        foreach (int percent in new[] { 10, 25, 50, 75, 100 })
        {
            var level = new Forms.ToolStripMenuItem($"{percent}%")
            {
                Checked = Math.Round(MasterVolumeSlider.Value * 100) == percent
            };
            level.Click += (_, _) => MasterVolumeSlider.Value = percent / 100d;
            items.Add(level);
        }
    }
}
