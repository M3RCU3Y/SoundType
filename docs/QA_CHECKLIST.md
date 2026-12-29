# Manual QA Checklist

Use this checklist for release candidates or UI changes that cannot be fully covered by unit tests.

## Typing Lab

- Type a phrase in the practice field, including space and Enter. Verify live key feedback, Enter bell, character count and speed. The preview hotkey must not double-play spaces.
- Toggle Key guide. Type a wrong letter and then correct positions. Later matches should still turn green. Check that Enter, an emoji and a combined accent each count as one character.
- Click keycaps, cycle packs, start over and choose another phrase. Leave the page and return to check that practice text has cleared.
- In Typing Lab, press Enter once and check that the count advances by one. Open the sidebar tray menu, choose Next pack, then type immediately without clicking the field. Repeat with Previous pack, a specific pack from a category submenu, a saved mix and a volume preset. Type a letter followed by a space after each selection. Neither key should reopen the menu.
- In Typing Lab, type a letter and click the speaker. Type a second letter and a space immediately. The practice field should contain three characters and volume should remain muted. Click the speaker again to restore the original level. With keyboard navigation, check that Space still operates a focused button.
- Check the sidebar at 1280 × 720 and at native scale. Verify each nav highlight, listening toggle, live output ribbon, shortcut menu and update action.

## Keyboard Rules

- Search for Page Down with Ctrl+F, press Enter and assign it the Space sound. Verify that the physical Page Down key plays that sound. Check both Enter keys share the same rule.
- Assign two other keys. The Custom filter should highlight just the mapped keys. Select a different key without changing the filter. Check the labels on the assigned keys and select an assignment from the list.
- With a key focused, use Shift+F10 to select it without muting. Toggle an excluded key and use Undo. Restore Defaults, undo the reset and verify both assignments and exclusions return.
- Pick a group missing from the current pack and verify that the inspector explains the fallback.

## App Rules

- Create a rule from Recent apps. Switch between another app and SoundType, then check Last seen. An app absent from the session history should show a dash.
- Choose a specific pack, set a volume shortcut and test the sound. Verify that changing the Library selection preserves the override. Switch to Use active pack and confirm the preview updates.
- Select a rule and type a different process name. Delete should be unavailable. Remove a saved rule and save its draft to restore it.
- Save an Only listed apps rule. Verify the preview explains why other apps are silent. Remove that rule and confirm normal playback returns.

## Studio

- Preview each illustrated mix. Test Escape and changing focus to another editor. Both should cancel the demo. Type in the editor to check that the active sound and its app rules are unchanged.
- Compare from a Library row. Play A and B separately and in sequence at 0.5× and 2×. Change a selector or leave Studio during the transition and check that playback stops.
- Use Press Room, then undo. Check the pack, Enter bell, levels, EQ and pan. Check that master volume and rules stayed unchanged.
- Save a named mix, quit immediately, reopen and try it from the tray. Test the replacement and deletion confirmations, including Cancel or No.
- Adjust preamp and stereo balance. Listen on headphones, bypass and re-enable the effects, then restart to check persistence.

## App Launch

- Extract the portable zip: the only top-level file is `SoundType.exe`, alongside
  `App`, `Assets`, and `Documentation` folders. Launch from a folder with spaces
  and a different working directory; check pack discovery and the tray icon.
- Verify the bundled runtime loads from `App` without requiring installed .NET.
- Test organized package updates and flat-to-organized migration: old loose
  runtime files move out of the root, custom files/packs survive, and a failed
  copy restores the previous installation.
- App opens on Windows 10/11 without console errors.
- Launch SoundType again while it is running (also while hidden in the tray):
  the existing window opens, the second process exits, and only one audio engine
  and keyboard hook remain. Retest a quick second launch during startup.
- The sidebar player has a pack cover and name with no global header or status lamp. A warning icon appears only when the listening engine reports an issue. Hover for details. Verify that resolving a hotkey conflict clears the warning.
- Click the sidebar cover twice to start and stop the demo. Use the speaker to mute and restore a non-default volume. Test the slider with the wheel, arrow keys and mouse.
- Filter the active pack out of the Library and click the name in the sidebar to reveal it. Verify that the large artwork matches its thumbnail.
- Built-in packs are listed in Sound Library.
- Selecting each built-in pack updates the active-pack status.
- Switch to an uncached pack and immediately click Preview: wait for that pack to load,
  then hear its sound. Rapid switches must not preview the previous pack or let an
  older background load replace the final selection. Failed packs must report an error.
- Compare Raspberry Pi's short rounded taps with Orbit's bright, longer press/release
  sound using explicit previews and typing; test the other recent packs too.
- Typing in a normal text field plays the selected pack without noticeable lag.
- Save a specific pack for another app, audition several other packs and return to that app. Its assigned sound should still play. Check that Typing Lab follows SoundType’s own rules and the editor still shows the last external app.
- Re-import a replacement pack with the same ID. Confirm the new samples and cover load without a restart.

## Studio controls

- Switch between Gallery and List with a selected pack, a search query and a running preview. Check selection and search, then restart to confirm the layout is remembered. Right-click a different tile and verify the active pack stays unchanged.
- Right-click an inactive pack and choose **Save demo as WAV…**. Check that the file plays the selected pack with its key releases at 44.1 kHz, 16-bit stereo and the active pack stays the same. Mute master and try again with an Enter bell. Try Cancel, then zero the five key groups and disable the bell. A failed export must leave an existing file untouched.
- Try each New pack’s play button. Verify that the active keyboard stays selected. Repeat, stop with Escape and switch packs mid-demo.
- Search with Ctrl+F. Clear with Escape, check empty favorites, then verify that removing a favorite does not activate a different pack.
- Raise an EQ band. Its thumb should rise above the 0 dB line. Double-click the thumb to reset that band. Check that the meter starts dark and responds to a single brief key tap.
- Compare preview and master levels. Mute and restore each channel, link the five faders, and confirm Test mix follows the mixer.
- Right-click a key to select it, choose another sound, restart and check the assignment. Try a pack without that group and verify fallback to its default sound. Reset the key.
- Compare all four new bells with the arrows and the dropdown. Check Return bell on and off while typing.
- At 1280 × 720 and at high display scaling, verify window controls, mixer and all five key pads remain accessible.

## Automatic Updates

- Check against the live GitHub latest stable release. An equal/older numeric
  version shows up to date; a newer version with a ZIP/checksum pair offers Install
  update; drafts, prereleases, missing assets and network errors are handled clearly.
- Test download progress, cancellation during transfer, damaged checksums,
  mismatched app/release versions and unsafe archives. None may close or alter the app.
- Test a non-writable folder and parent-file collision: the installer must fail
  before handoff, keeping the original app open.
- Test the explicit ready/handoff protocol, updating while the app is running,
  restart, outcome message, and cleanup of successful temporary downloads.
- Force a copy/backup failure: existing files, custom packs and settings remain
  intact, the previous app restarts, and the error is reported. Keep the failed
  update backup/journal available for recovery.
- A release tag must match the app assembly version; use `publish-portable.ps1
  -Version X.Y.Z` when packaging a new release, and attach both generated assets.

## Tray Behavior

- Tray icon appears after launch.
- Click the notification icon once to restore the window, then right-click it to check the menu. Open the same menu from the sidebar.
- Toggle Minimize to tray independently from Hide to tray on close. Confirm the two settings survive a restart.
- Check that hiding stops any running demo while normal typing continues in another editor.
- Verify the active pack submenu, Studio mixes, Next and Previous pack, Listening, Volume, Open SoundType, Hide to tray and Exit. Verify that custom shortcuts appear.
- Try a favorite and a pack from each tray category. Switch with a Library filter active and verify that the filter is preserved. Mute and restore volume from the tray and compare it with the sidebar and master mixer.
- Hide to tray hides the window and removes it from the taskbar.
- Open SoundType restores the window and taskbar entry.
- With "Hide to tray on close" enabled, window close hides instead of exits.
- With that setting disabled, window close exits and removes the tray icon.
- Exit from the tray always shuts down the app.

## Windows Startup

- Enabling "Start SoundType when I sign in to Windows" creates the current-user Run entry.
- Disabling it removes the Run entry.
- If registry write fails, the settings panel displays an error and restores the actual checkbox state.

Registry location:

```text
HKCU\Software\Microsoft\Windows\CurrentVersion\Run\SoundType
```

## Mixer And Equalizer

- Pitch & Character's icon is readable against the dark card background.
- Master volume changes overall sound level.
- Normal, Enter, Space, and Backspace sliders affect only their groups.
- Pitch variation makes repeated keys sound less robotic without extreme detune.
- EQ On toggles tone shaping.
- Flat disables EQ trim.
- Warm, Thock, Crisp and Soft Night presets update the ten EQ bands.
- Moving any EQ slider marks the preset as Custom.

## Pack Workflow

- Find Hermes Precisa 305, Orbit Typewriter, Apple ALPS Orange and Raspberry Pi Keyboard in the library; select and preview each.
- Hovering sound-library rows is silent; pack auditions use the explicit preview controls.
- Hermes Space plays its recorded spacebar; Enter plays its recorded margin bell.
- In Settings, open Ding sound and hover each option to preview without changing the saved choice, including when Enter ding is disabled.
- Moving to another option, scrolling, closing the dropdown or leaving the app cancels the previous hover preview.
- Hermes Margin Bell is available as a separate Enter ding option. Ding volume and master volume apply to hover previews.
- Set keyboard sample variation to Consistent at zero, then choose Random for Enter ding: bells still vary across the full bell collection.

- Importing a valid `.soundpack` adds it to the library.
- Importing an invalid archive reports validation errors and does not partially install.
- Export active creates a `.soundpack` archive.
- Pack validator returns success for built-in packs.
- `python tools/audit-pack-duplicates.py` reports 0 cross-pack duplicates and `python tools/audit-pack-quality.py` shows only the accepted items listed in `docs/SAMPLE_PROVENANCE.md`.

## Privacy Check

- Settings file contains preferences only.
- No typed words, text fields, passwords, or key history are written to disk.
- No network calls are required for typing sounds.
