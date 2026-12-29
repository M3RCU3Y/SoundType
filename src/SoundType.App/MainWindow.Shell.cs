using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using SoundType.App.Controls;
using SoundType.Core.Models;
using SoundType.Core.Rules;
using SoundType.Input;
using Forms = System.Windows.Forms;

namespace SoundType.App;

public partial class MainWindow
{
    private void ShowLab_Click(object sender, RoutedEventArgs e) => ShowPage(LabPage);

    // Return mouse users to their phrase after adjusting playback. Keyboard navigation
    // stays on the control, so Space and the arrow keys are still usable there.
    private void OutputCard_PreviewMouseLeftButtonUp(object sender, MouseButtonEventArgs e)
    {
        if (LabPage.IsVisible) ResumePracticeAfterClick(OutputCard);
    }

    private void ResumePracticeAfterClick(FrameworkElement source)
    {
        Dispatcher.InvokeAsync(() =>
        {
            if (IsActive && !_exitRequested && LabPage.IsVisible && source.IsKeyboardFocusWithin)
                LabPage.FocusInput();
        }, System.Windows.Threading.DispatcherPriority.Input);
    }

    private void LabReset_Click(object sender, RoutedEventArgs e)
    {
        LabPage.ClearSession();
        LabPage.FocusInput();
    }

    private void LabNext_Click(object sender, RoutedEventArgs e) => LabPage.NextPhrase();

    private async void AuditionKey(Key key)
    {
        if (_activePack is not { } pack) return;
        var identity = KeyIdentityMapper.FromKey(key);
        var group = _playbackProfile.ResolveGroup(identity, pack);
        var mix = SoundMix.Capture("Keycap", _settings);
        if (!PlayPreview(pack, group, identity, CancellationToken.None, mix)) return;
        if (key == Key.Return && mix.BellEnabled) TryPlayEnterDing(identity, _foreground.ProcessName, 1);
        if (RuleEngine.ResolveReleaseGroup(pack, group) is { } release)
        {
            await Task.Delay(66);
            if (!_shutdownCleanupStarted && LabPage.IsVisible && _activePack == pack)
                PlayPreview(pack, release, identity, CancellationToken.None, mix);
        }
    }

    private void Shortcuts_Click(object sender, RoutedEventArgs e)
    {
        var menu = new System.Windows.Controls.ContextMenu { PlacementTarget = (UIElement)sender };
        void Shortcut(string name, TextBlock binding, Symbol glyph, Action action)
        {
            var item = CreateMenuItem(name, (_, _) => action(), glyph);
            item.InputGestureText = binding.Text;
            menu.Items.Add(item);
        }

        Shortcut("Toggle listening", ToggleListeningHotkeyText, Symbol.Power, ToggleEnabledFromHotkey);
        Shortcut("Preview key", PreviewNormalHotkeyText, Symbol.Play, () => PreviewPackGroup("normal"));
        Shortcut("Next pack", NextPackHotkeyText, Symbol.Next, () => _ = ActivateAdjacentPackAsync(1));
        Shortcut("Previous pack", PreviousPackHotkeyText, Symbol.Previous, () => _ = ActivateAdjacentPackAsync(-1));
        menu.Items.Add(new System.Windows.Controls.Separator());
        menu.Items.Add(CreateMenuItem("Edit shortcuts", (_, _) => ShowPage(SettingsPage), Symbol.Keyboard));
        if (LabPage.IsVisible) LabPage.FocusInput();
        OpenContextMenu(menu, sender as FrameworkElement);
    }

    private void TrayMenu_Click(object sender, RoutedEventArgs e)
    {
        if (_trayIcon.ContextMenuStrip is not { } menu) return;
        // WinForms remembers the control focused when the menu opens. A nested
        // choice can close its parent with a different reason than a direct one.
        // Set the restore target before giving WinForms keyboard focus.
        if (LabPage.IsVisible)
        {
            LabPage.FocusInput();
            menu.Closed += ReturnToPractice;
        }

        void ReturnToPractice(object? origin, Forms.ToolStripDropDownClosedEventArgs args)
        {
            menu.Closed -= ReturnToPractice;
            if (args.CloseReason == Forms.ToolStripDropDownCloseReason.AppFocusChange) return;
            Dispatcher.InvokeAsync(() =>
            {
                if (!IsActive || _exitRequested || !LabPage.IsVisible || WindowState == WindowState.Minimized) return;
                if (TrayMenuButton.IsKeyboardFocusWithin || Keyboard.FocusedElement is null ||
                    args.CloseReason is Forms.ToolStripDropDownCloseReason.ItemClicked or Forms.ToolStripDropDownCloseReason.Keyboard)
                    LabPage.FocusInput();
            }, System.Windows.Threading.DispatcherPriority.Input);
        }
        var anchor = TrayMenuButton.PointToScreen(new System.Windows.Point(0, 0));
        menu.Show(new System.Drawing.Point((int)anchor.X, (int)anchor.Y), Forms.ToolStripDropDownDirection.AboveRight);
    }

    private void WindowStateChanged(object? sender, EventArgs e)
    {
        if (_loading || _exitRequested || _shutdownCleanupStarted) return;
        bool maximized = WindowState == WindowState.Maximized;
        WindowSizeButton.Content = maximized ? Symbol.Restore : Symbol.Maximize;
        System.Windows.Automation.AutomationProperties.SetName(WindowSizeButton, maximized ? "Restore" : "Maximize");
        UpdateWindowActivity();
        if (WindowState == WindowState.Minimized && _settings.HideWhenMinimized)
            HideToTray(showBalloon: false);
    }

    private void UpdateWindowActivity()
    {
        if (IsVisible && WindowState != WindowState.Minimized)
        {
            if (!_loading && !_shutdownCleanupStarted && !_outputMeterTimer.IsEnabled)
            {
                _audio?.TakeOutputPeak(); // Discard peaks collected while the window was hidden.
                _outputMeterTimer.Start();
            }
            return;
        }
        StopDemo();
        CancelHoverPreview();
        LabPage.ClearSession();
        _outputMeterTimer.Stop();
    }
}
