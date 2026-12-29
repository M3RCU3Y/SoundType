using System.IO;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using SoundType.App.Controls;
using SoundType.App.ViewModels;
using SoundType.Core.Models;
using SoundType.Core.Rules;
using SoundType.Core.Services;
using MediaColor = System.Windows.Media.Color;
using ShapeRectangle = System.Windows.Shapes.Rectangle;

namespace SoundType.App;

public partial class MainWindow
{
    private void ConfigureAppRuleEditors()
    {
        RuleModeComboBox.Items.Clear();
        foreach (AppRuleMode mode in new[] { AppRuleMode.Default, AppRuleMode.UseSpecificPack,
                                             AppRuleMode.Disabled, AppRuleMode.EnabledOnly })
            RuleModeComboBox.Items.Add(new AppRuleModeOption(mode, AppRuleListItem.Label(mode)));

        LoadRuleEditor(null, "");
    }

    private void RefreshCurrentApp(bool onlyWhenChanged = false)
    {
        string? processName = IsActive ? ForegroundApp.SoundType : _activeWindow.GetActiveProcessName();
        ForegroundApp next = _foreground.Observe(processName);
        bool changed = _foreground != next;
        if (changed)
        {
            if (ForegroundApp.IsExternal(_foreground.ProcessName))
                _recentApps.MarkInactive(_foreground.ProcessName);
            _foreground = next;
            if (ForegroundApp.IsExternal(next.ProcessName))
                _recentApps.Record(next.ProcessName);
            _ = PrepareForegroundRulePackAsync();
        }

        // Resolve shell artwork only when the page is actually in view.
        if (RulesPage.IsVisible && (changed || !onlyWhenChanged || DateTimeOffset.UtcNow >= _nextRecentRefresh))
            RefreshRecentApps();
    }

    private DateTimeOffset _nextRecentRefresh;

    private void PreviewRuleApp(string? processName)
    {
        CurrentAppIconImage.Source = AppVisual.ForProcess(processName);
        CurrentAppText.Text = processName ?? "No recent app";
        CurrentAppStatusText.Text = processName is null ? "Switch to another window to detect it" :
            ForegroundApp.IsExternal(_foreground.ProcessName) ? "Active now" : "Last used outside SoundType";
    }

    private void FocusNewRule_Click(object sender, RoutedEventArgs e)
    {
        ShowPage(RulesPage);
        EditProcess("");
    }

    private void DetectCurrentApp_Click(object sender, RoutedEventArgs e)
    {
        RefreshCurrentApp();
        ShowPage(RulesPage);
        if (_foreground.LastExternal is { } name) EditProcess(name);
        else ShowNotice("Switch to the app you want to use, then return here.");
    }

    private void EditProcess(string name)
    {
        RuleSearchTextBox.Clear();
        var row = AppRulesList.Items.OfType<AppRuleListItem>()
            .FirstOrDefault(item => item.ProcessName.Equals(name, StringComparison.OrdinalIgnoreCase));
        AppRulesList.SelectedItem = row;
        if (row is null) LoadRuleEditor(null, name);
        else AppRulesList.ScrollIntoView(row);
        ProcessRuleTextBox.Focus();
        ProcessRuleTextBox.SelectAll();
    }

    private void LoadRuleEditor(AppRule? rule, string name)
    {
        _updatingAppRuleEditor = true;
        try
        {
            ProcessRuleTextBox.Text = name;
            RuleEditorProcessText.Text = name.Length == 0 ? "New rule" : name;
            ApplyRuleEditorIcon(name);
            SelectRuleMode(rule?.Mode ?? AppRuleMode.Default);
            RuleVolumeSlider.Value = rule?.VolumeOverride ?? 1;
            string? packId = rule?.SoundPackId ?? _activePack?.Id;
            RulePackComboBox.SelectedItem = RulePackComboBox.Items.OfType<PackListItem>()
                .FirstOrDefault(item => item.Metadata.Id.Equals(packId, StringComparison.OrdinalIgnoreCase));
        }
        finally { _updatingAppRuleEditor = false; }
        RefreshRulePreview();
    }

    private void ProcessRuleTextChanged(object sender, TextChangedEventArgs e)
    {
        if (_updatingAppRuleEditor || _loading) return;
        var name = NormalizeRuleProcessName(ProcessRuleTextBox.Text);
        if (AppRulesList.SelectedItem is AppRuleListItem row &&
            !row.ProcessName.Equals(name, StringComparison.OrdinalIgnoreCase))
            AppRulesList.SelectedItem = null;
        // No process or registry lookups while typing a name.
        if (AppRulesList.SelectedItem is null)
        {
            RuleEditorProcessText.Text = "New rule";
            ApplyRuleEditorIcon("");
        }
        RefreshRulePreview();
    }

    private void AppRulesList_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_updatingAppRuleEditor) return;
        if (AppRulesList.SelectedItem is AppRuleListItem row) LoadRuleEditor(row.Rule, row.ProcessName);
        else DeleteRuleButton.IsEnabled = false;
    }

    private void RuleChoiceChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_updatingAppRuleEditor || _loading) return;
        if (sender == RuleModeComboBox && GetSelectedRuleMode() == AppRuleMode.UseSpecificPack &&
            RulePackComboBox.SelectedItem is null)
            RulePackComboBox.SelectedItem = ActiveRulePack();
        RefreshRulePreview();
    }

    private PackListItem? ActiveRulePack() => _activePack is null ? null : GetLibraryRow(_activePack);

    private void SetRuleLevel_Click(object sender, RoutedEventArgs e)
    {
        if (sender is not FrameworkElement { Tag: string value }) return;
        if (value == "mute") SelectRuleMode(AppRuleMode.Disabled);
        else if (int.TryParse(value, out int percent))
        {
            if (GetSelectedRuleMode() == AppRuleMode.Disabled) SelectRuleMode(AppRuleMode.Default);
            RuleVolumeSlider.Value = percent / 100d;
        }
    }

    private void RuleVolumeSlider_ValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
    {
        if (!_updatingAppRuleEditor && !_loading) RefreshRulePreview();
    }

    private bool BlockedByAllowlist(AppRuleMode mode, string name) =>
        mode != AppRuleMode.EnabledOnly && _settings.AppRules.Any(rule =>
            rule.Mode == AppRuleMode.EnabledOnly && !rule.ProcessName.Equals(name, StringComparison.OrdinalIgnoreCase)
            && !string.IsNullOrWhiteSpace(rule.ProcessName));

    private void RefreshRulePreview()
    {
        if (RuleResultName is null) return;
        var mode = GetSelectedRuleMode();
        string name = NormalizeRuleProcessName(ProcessRuleTextBox.Text);
        bool specific = mode == AppRuleMode.UseSpecificPack;
        bool blocked = BlockedByAllowlist(mode, name);
        bool muted = mode == AppRuleMode.Disabled || RuleVolumeSlider.Value == 0 || blocked;
        var pack = specific ? RulePackComboBox.SelectedItem as PackListItem : ActiveRulePack();
        RulePackComboBox.IsEnabled = specific;
        RulePackComboBox.Visibility = specific ? Visibility.Visible : Visibility.Collapsed;
        RuleInheritedPack.Text = mode == AppRuleMode.Disabled ? "No sound" : "Follows Library";
        RuleVolumeSlider.IsEnabled = mode != AppRuleMode.Disabled;
        RuleVolumeText.Text = mode == AppRuleMode.Disabled ? "Muted" : $"{RuleVolumeSlider.Value:0%}";
        DeleteRuleButton.IsEnabled = AppRulesList.SelectedItem is AppRuleListItem selected
            && selected.ProcessName.Equals(name, StringComparison.OrdinalIgnoreCase);
        SaveRuleButton.IsEnabled = name.Length > 0 && (!specific || pack is not null);
        RuleResultIcon.Source = muted ? SectionArt.Apps : pack?.PreviewImage ?? SectionArt.Library;
        RuleResultName.Text = muted ? "Silent" : pack?.Name ?? "Choose a pack";
        RuleResultLevel.Text = muted ? "Muted" : RuleVolumeText.Text;
        RuleResultHint.Text = mode switch
        {
            AppRuleMode.Disabled => "Typing in this app will be silent. Other apps keep their own settings.",
            AppRuleMode.EnabledOnly => "Only apps with this mode will make sounds. All other apps will be silent.",
            _ when blocked => "An Only listed apps rule is active. Choose that mode here to include this app.",
            _ when specific && pack is null => "Select an installed pack to replace the missing sound.",
            _ when muted => "Move the volume slider above zero to hear this app.",
            AppRuleMode.UseSpecificPack => "This app keeps its own sound when you switch packs in the Library.",
            _ => "This app follows your Library selection. The volume adjustment applies only to this app."
        };
    }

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

    private void ApplyRuleEditorIcon(string processName) =>
        RuleEditorIconImage.Source = AppVisual.ForProcess(processName);

    private void AddAppRule_Click(object sender, RoutedEventArgs e)
    {
        var name = NormalizeRuleProcessName(ProcessRuleTextBox.Text);
        var mode = GetSelectedRuleMode();
        if (name.Length == 0) return;
        string? id = mode == AppRuleMode.UseSpecificPack ? (RulePackComboBox.SelectedItem as PackListItem)?.Metadata.Id : null;
        if (mode == AppRuleMode.UseSpecificPack && id is null) return;

        if (AppRulesList.SelectedItem is null && _settings.AppRules.Any(rule =>
            rule.ProcessName.Equals(name, StringComparison.OrdinalIgnoreCase)))
        {
            EditProcess(name);
            ShowNotice("This app already has a rule. Review it before saving changes.");
            return;
        }

        double volume = RuleVolumeSlider.Value;
        _settings.AppRules.RemoveAll(rule => rule.ProcessName.Equals(name, StringComparison.OrdinalIgnoreCase));
        _settings.AppRules.Add(new AppRule
        {
            ProcessName = name, Mode = mode, SoundPackId = id,
            VolumeOverride = Math.Abs(volume - 1.0) < 0.001 ? null : volume
        });
        RefreshAppRules();
        EditProcess(name);
        _ = SaveSettingsAsync();
        ShowNotice($"Rule saved for {name}.");
    }

    private void RemoveAppRule_Click(object sender, RoutedEventArgs e)
    {
        if (AppRulesList.SelectedItem is not AppRuleListItem row ||
            !row.ProcessName.Equals(NormalizeRuleProcessName(ProcessRuleTextBox.Text), StringComparison.OrdinalIgnoreCase)) return;

        _settings.AppRules.RemoveAll(rule => rule.ProcessName.Equals(row.ProcessName, StringComparison.OrdinalIgnoreCase));
        RefreshAppRules();
        // Keep the values in the editor so Save Rule can undo an accidental removal.
        AppRulesList.SelectedItem = null;
        RuleEditorProcessText.Text = "New rule";
        RefreshRulePreview();
        _ = SaveSettingsAsync();
        ShowNotice($"Removed {row.ProcessName}. Save the draft to restore it.");
    }

    private void RecentAppsList_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (RecentAppsList.SelectedItem is not RecentAppChipItem app) return;
        RecentAppsList.SelectedItem = null;
        EditProcess(app.ProcessName);
    }

    private void ShowRecentApps_Click(object sender, RoutedEventArgs e)
    {
        var menu = BuildRecentAppsMenu();
        if (menu.Items.Count == 0) return;
        OpenContextMenu(menu, AllRecentButton);
    }

    private ContextMenu BuildRecentAppsMenu()
    {
        ContextMenu menu = new() { MinWidth = 260, MaxWidth = 390, MaxHeight = Math.Min(425, SystemParameters.WorkArea.Height * 0.68) };
        var now = DateTimeOffset.UtcNow;
        foreach (var app in _recentApps.ListRecentApps())
        {
            MenuItem item = new()
            {
                Header = app.ProcessName, InputGestureText = app.LastSeenLabel(now),
                Icon = new System.Windows.Controls.Image { Source = AppVisual.ForProcess(app.ProcessName), Width = 20, Height = 20 }
            };
            item.Click += (_, _) => EditProcess(app.ProcessName);
            menu.Items.Add(item);
        }
        return menu;
    }

    private void RefreshRecentApps()
    {
        var now = DateTimeOffset.UtcNow;
        _nextRecentRefresh = now.AddSeconds(15);
        var apps = _recentApps.ListRecentApps().Where(app => ForegroundApp.IsExternal(app.ProcessName)).ToList();
        PreviewRuleApp(_foreground.LastExternal);
        AllRecentButton.IsEnabled = apps.Count > 0;
        var seen = apps.ToDictionary(app => app.ProcessName, app => app.LastSeenLabel(now), StringComparer.OrdinalIgnoreCase);
        foreach (AppRuleListItem item in AppRulesList.Items)
            item.SetLastSeen(seen.GetValueOrDefault(item.ProcessName, "—"));

        RecentAppsList.Items.Clear();
        RecentAppActivityList.Items.Clear();
        foreach (RecentAppEntry app in apps.Take(4))
        {
            RecentAppsList.Items.Add(new RecentAppChipItem(app.ProcessName));
            RecentAppActivityList.Items.Add(new RecentAppActivityItem(
                app.ProcessName, app.LastSeenLabel(now), GetRecentAppColor(app.ProcessName)));
        }
        RefreshRecentAppActivityTimeline(_recentApps.ListSwitchEvents(RecentAppActivityWindow));
    }

    private void RefreshRecentAppActivityTimeline(IReadOnlyList<RecentAppSwitchEvent> events)
    {
        List<MediaColor?> topLane = Enumerable.Repeat<MediaColor?>(null, RecentAppActivitySlots).ToList();
        List<MediaColor?> bottomLane = Enumerable.Repeat<MediaColor?>(null, RecentAppActivitySlots).ToList();
        DateTimeOffset nowUtc = DateTimeOffset.UtcNow;

        List<RecentAppSwitchEvent> trackableEvents = events
            .Where(app => ForegroundApp.IsExternal(app.ProcessName))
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

    private void RuleSearchTextBox_TextChanged(object sender, TextChangedEventArgs e)
    {
        if (AppRulesList is null)
        {
            return;
        }

        RefreshAppRules();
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
            var cover = rule.Mode == AppRuleMode.UseSpecificPack && rule.SoundPackId is { } id &&
                _packsById.TryGetValue(id, out var pack) ? GetLibraryRow(pack).PreviewImage : null;
            AppRulesList.Items.Add(new AppRuleListItem(rule, _packsById, cover));
        }

        int muted = allRules.Count(rule => rule.Mode == AppRuleMode.Disabled || rule.VolumeOverride == 0);
        RuleCountText.Text = allRules.Count.ToString();
        ActiveRulesText.Text = allRules.Any(r => r.Mode == AppRuleMode.EnabledOnly) ? "Only listed apps" : $"{muted} muted";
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
                : "Choose a recent app or enter its process name to give it a different pack, volume or silence.";
        }

        if (RuleSearchPlaceholderText is not null)
        {
            RuleSearchPlaceholderText.Visibility = string.IsNullOrWhiteSpace(GetRuleSearchText())
                ? Visibility.Visible
                : Visibility.Collapsed;
        }

        AppRulesList.SelectedItem = AppRulesList.Items.OfType<AppRuleListItem>()
            .FirstOrDefault(item => item.ProcessName.Equals(selectedProcess, StringComparison.OrdinalIgnoreCase));
        if (RulesPage.IsVisible) RefreshRecentApps();
        RefreshRulePreview();
    }

    private IReadOnlyList<AppRule> GetAppRuleDisplayRules() =>
        _settings.AppRules
            .Where(rule => !string.IsNullOrWhiteSpace(rule.ProcessName))
            .GroupBy(rule => rule.ProcessName, StringComparer.OrdinalIgnoreCase)
            .Select(group => group.Last())
            .OrderBy(rule => rule.ProcessName, StringComparer.OrdinalIgnoreCase)
            .ToList();

    private static string NormalizeRuleProcessName(string? processName) => AppRule.NormalizeProcessName(processName) ?? "";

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
                AppRuleListItem.Label(rule.Mode).Contains(query, StringComparison.OrdinalIgnoreCase) ||
                AppRuleListItem.Status(rule.Mode).Contains(query, StringComparison.OrdinalIgnoreCase) ||
                (!string.IsNullOrWhiteSpace(rule.SoundPackId) && ResolvePackDisplayName(rule.SoundPackId).Contains(query, StringComparison.OrdinalIgnoreCase)))
            .ToList();
    }

    private string GetRuleSearchText() =>
        RuleSearchTextBox is null ? string.Empty : RuleSearchTextBox.Text.Trim();

    private string ResolvePackDisplayName(string packId) =>
        _packsById.TryGetValue(packId, out SoundPackMetadata? pack) ? pack.Name : packId;

    private static string FormatRuleCount(int count) =>
        count == 1 ? "1 rule total" : $"{count} rules total";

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
            if (importedRule is null) continue;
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

            AppRule? existing = _settings.AppRules.LastOrDefault(rule =>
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
}
