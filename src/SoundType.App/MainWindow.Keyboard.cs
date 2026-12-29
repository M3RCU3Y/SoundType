using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using SoundType.App.Controls;
using SoundType.Audio;
using SoundType.Core.Models;
using SoundType.Input;
using Button = System.Windows.Controls.Button;

namespace SoundType.App;

public partial class MainWindow
{
    private bool _updatingKeyboardInspector;
    private string _selectedKeyboardCode = "Space";
    private KeyboardKeyFilter _keyboardFilter;
    private (HashSet<string> Excluded, Dictionary<string, string> Assignments)? _previousKeyRules;

    private void ConfigureKeyboardRuleEditors() =>
        SelectedKeyGroupComboBox.ItemsSource = new[] { "Auto", "Normal", "Enter", "Space", "Backspace", "Tab" };

    private void BuildKeyRules()
    {
        VisualKeyboard.SetExcludedKeys(_settings.ExcludedKeys);
        RefreshKeyAssignments();
        VisualKeyboard.SelectKey(_selectedKeyboardCode);
        ApplyKeyboardFilter();
        UndoKeyRuleButton.IsEnabled = _previousKeyRules.HasValue;
    }

    private void SavePreviousKeyRules()
    {
        _previousKeyRules = (new(_settings.ExcludedKeys, StringComparer.OrdinalIgnoreCase),
            new(_settings.KeySoundGroups, StringComparer.OrdinalIgnoreCase));
        UndoKeyRuleButton.IsEnabled = true;
    }

    private void UndoKeyRule_Click(object sender, RoutedEventArgs e)
    {
        if (_previousKeyRules is not { } previous) return;
        _settings.ExcludedKeys = previous.Excluded;
        _settings.KeySoundGroups = previous.Assignments;
        _previousKeyRules = null;
        _ = SaveSettingsAsync();
        BuildKeyRules();
        ShowNotice("Restored previous key rules.");
    }

    private void SelectedKeyGroupChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_loading || _updatingKeyboardInspector || SelectedKeyGroupComboBox.SelectedItem is not string selection) return;
        SavePreviousKeyRules();
        if (selection == "Auto") _settings.KeySoundGroups.Remove(_selectedKeyboardCode);
        else _settings.KeySoundGroups[_selectedKeyboardCode] = selection.ToLowerInvariant();
        _ = SaveSettingsAsync();
        RefreshKeyAssignments();
        RefreshSelectedKeyInspector();
    }

    private void RefreshKeyAssignments()
    {
        VisualKeyboard.SetAssignments(_settings.KeySoundGroups);
        KeyboardCustomCountText.Text = _settings.KeySoundGroups.Count.ToString();
        KeyAssignmentsEmpty.Visibility = _settings.KeySoundGroups.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
        KeyAssignments.Children.Clear();
        foreach (var (code, group) in _settings.KeySoundGroups.OrderBy(pair => KeyIdentityMapper.GetDisplayName(pair.Key)))
        {
            var key = KeyIdentityMapper.GetDisplayName(code);
            var button = new Button
            {
                Content = $"{key}  →  {ToTitleCase(group)}", ToolTip = $"Edit the sound for {key}",
                Padding = new Thickness(14, 0, 14, 0), Height = 39, Margin = new Thickness(0, 0, 9, 8),
                Style = (Style)FindResource("AssignmentButtonStyle")
            };
            button.Click += (_, _) =>
            {
                KeyboardSearchTextBox.Clear();
                SetKeyboardFilter(KeyboardKeyFilter.All);
                VisualKeyboard.SelectKey(code);
                SelectedKeyGroupComboBox.Focus();
            };
            KeyAssignments.Children.Add(button);
        }
    }

    private void VisualKeyboard_KeyToggled(object sender, KeyboardKeyToggledEventArgs e)
    {
        if (_loading) return;
        SavePreviousKeyRules();
        SetExcluded(e.Code, e.IsExcluded);
        _ = SaveSettingsAsync();
        // KeySelected follows the toggle and refreshes the inspector with the new rule.
    }

    private void SetExcluded(string code, bool excluded)
    {
        if (excluded) _settings.ExcludedKeys.Add(code);
        else _settings.ExcludedKeys.Remove(code);
    }

    private void VisualKeyboard_KeySelected(object sender, KeyboardKeySelectedEventArgs e)
    {
        _selectedKeyboardCode = e.Code;
        RefreshSelectedKeyInspector();
    }

    private void EnableAllKeys_Click(object sender, RoutedEventArgs e)
    {
        if (_loading || _settings.ExcludedKeys.Count == 0) return;
        SavePreviousKeyRules();
        _settings.ExcludedKeys.Clear();
        _ = SaveSettingsAsync();
        BuildKeyRules();
    }

    private void RestoreDefaultKeyRules_Click(object sender, RoutedEventArgs e)
    {
        var defaults = AppSettings.DefaultExcludedKeys();
        if (_loading || (_settings.ExcludedKeys.SetEquals(defaults) && _settings.KeySoundGroups.Count == 0)) return;
        SavePreviousKeyRules();
        _settings.ExcludedKeys = defaults;
        _settings.KeySoundGroups.Clear();
        _ = SaveSettingsAsync();
        BuildKeyRules();
    }

    private void KeyboardSearchTextBox_TextChanged(object sender, TextChangedEventArgs e)
    {
        if (KeyboardSearchPlaceholder is null) return;
        bool isEmpty = string.IsNullOrWhiteSpace(KeyboardSearchTextBox.Text);
        KeyboardSearchPlaceholder.Visibility = isEmpty ? Visibility.Visible : Visibility.Collapsed;
        KeyboardSearchClearButton.Visibility = isEmpty ? Visibility.Collapsed : Visibility.Visible;
        ApplyKeyboardFilter();
    }

    private void KeyboardSearchClear_Click(object sender, RoutedEventArgs e)
    {
        KeyboardSearchTextBox.Clear();
        KeyboardSearchTextBox.Focus();
    }

    private void KeyboardSearch_KeyDown(object sender, System.Windows.Input.KeyEventArgs e)
    {
        if (e.Key == Key.Escape) KeyboardSearchTextBox.Clear();
        else if (e.Key == Key.Enter)
        {
            if (VisualKeyboard.SelectSearchResult()) SelectedKeyGroupComboBox.Focus();
            else ShowNotice("No matching key in this filter.");
        }
        else return;
        e.Handled = true;
    }

    private void KeyboardFilter_Click(object sender, RoutedEventArgs e)
    {
        if (sender is Button { Tag: string value } && Enum.TryParse(value, out KeyboardKeyFilter filter))
            SetKeyboardFilter(filter);
    }

    private void SetKeyboardFilter(KeyboardKeyFilter filter)
    {
        _keyboardFilter = filter;
        foreach (var button in new[] { KeyboardShowAllButton, KeyboardShowEnabledButton, KeyboardShowExcludedButton, KeyboardShowCustomButton })
        {
            bool active = Equals(button.Tag, filter.ToString());
            button.Style = (Style)FindResource(active ? "KeyboardSelectedToolbarButtonStyle" : "KeyboardToolbarButtonStyle");
            System.Windows.Automation.AutomationProperties.SetItemStatus(button, active ? "Selected" : "");
        }
        ApplyKeyboardFilter();
    }

    private void ApplyKeyboardFilter() => VisualKeyboard?.ApplyFilter(KeyboardSearchTextBox.Text, _keyboardFilter);

    private void SelectedKeyEnabledChanged(object sender, RoutedEventArgs e)
    {
        if (_loading || _updatingKeyboardInspector) return;
        SavePreviousKeyRules();
        bool isExcluded = SelectedKeyEnabledCheck.IsChecked != true;
        SetExcluded(_selectedKeyboardCode, isExcluded);
        VisualKeyboard.SetKeyExcluded(_selectedKeyboardCode, isExcluded);
        _ = SaveSettingsAsync();
        RefreshSelectedKeyInspector();
    }

    private void PreviewSelectedKey_Click(object sender, RoutedEventArgs e) =>
        PreviewPackGroup(ResolveSoundGroupForKey(_selectedKeyboardCode));

    private void ResetSelectedKey_Click(object sender, RoutedEventArgs e)
    {
        bool isExcluded = AppSettings.DefaultExcludedKeys().Contains(_selectedKeyboardCode);
        if (isExcluded == _settings.ExcludedKeys.Contains(_selectedKeyboardCode) &&
            !_settings.KeySoundGroups.ContainsKey(_selectedKeyboardCode)) return;
        SavePreviousKeyRules();
        _settings.KeySoundGroups.Remove(_selectedKeyboardCode);
        SetExcluded(_selectedKeyboardCode, isExcluded);
        VisualKeyboard.SetKeyExcluded(_selectedKeyboardCode, isExcluded);
        _ = SaveSettingsAsync();
        RefreshKeyAssignments();
        RefreshSelectedKeyInspector();
    }

    private void RefreshKeyboardStats()
    {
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
        ImageSource? packImage = _activePack is null ? null : GetLibraryRow(_activePack).PreviewImage;
        KeyboardActivePackImage.ImageSource = packImage;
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
            SelectedKeyToken.Content = _selectedKeyboardCode switch
            {
                "Space" => Symbol.Spacebar, "Enter" => Symbol.Return, "Backspace" => Symbol.Backspace,
                "Tab" => Symbol.Tab, "CapsLock" => Symbol.CapsLock, "LeftShift" or "RightShift" => Symbol.Shift,
                "LeftWindows" or "RightWindows" => Symbol.Windows,
                "Up" => Symbol.ArrowUp, "Down" => Symbol.ArrowDown, "Left" => Symbol.ArrowLeft, "Right" => Symbol.ArrowRight,
                _ => displayName
            };
            SelectedKeyNameText.Text = displayName;
            SelectedKeyEnabledCheck.IsChecked = !isExcluded;
            SelectedKeyGroupComboBox.SelectedItem = _settings.KeySoundGroups.TryGetValue(_selectedKeyboardCode, out string? mapping)
                ? ToTitleCase(mapping) : "Auto";
            SelectedKeyHint.Text = isExcluded
                ? "This key is muted. Preview still plays its assigned sound."
                : mapping is null ? "Auto follows the sound assigned by the active pack."
                : mapping.Equals(soundGroup, StringComparison.OrdinalIgnoreCase)
                    ? $"Plays the {ToTitleCase(mapping)} sound in packs that include it."
                    : $"This pack has no {ToTitleCase(mapping)} sound. Using {ToTitleCase(soundGroup)} instead.";
            SelectedKeyVolumeSlider.Value = _settings.GroupVolumes.GetVolumeForGroup(soundGroup);
            SelectedKeyVolumeText.Text = $"{Math.Round(_settings.GroupVolumes.GetVolumeForGroup(soundGroup) * 100)}%";
            KeyboardPreviewSelectedButton.Content = $"Preview {displayName}";
            SelectedKeyWaveformTitleText.Text = $"Waveform · {ToTitleCase(soundGroup)}";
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

        LoadedSoundSample? sample = FindWaveformSample(loadedPack, soundGroup);
        SelectedKeyWaveformPreview.Peaks = sample is null
            ? []
            : _waveformPeakCache.GetPeaks(sample);
    }

    private string ResolveSoundGroupForKey(string code) =>
        _playbackProfile.ResolveGroup(new KeyIdentity(code, code, KeyCategory.Special), _activePack);

    private void SelectedKeyVolumeSlider_ValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
    {
        if (_loading || _updatingKeyboardInspector) return;
        Slider groupSlider = ResolveSoundGroupForKey(_selectedKeyboardCode).ToLowerInvariant() switch
        {
            "enter" => EnterVolumeSlider,
            "space" => SpaceVolumeSlider,
            "backspace" => BackspaceVolumeSlider,
            "tab" => TabVolumeSlider,
            _ => NormalVolumeSlider
        };
        groupSlider.Value = e.NewValue;
    }
}
