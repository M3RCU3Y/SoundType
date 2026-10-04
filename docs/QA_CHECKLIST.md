# Manual QA Checklist

Use this checklist for release candidates or UI changes that cannot be fully covered by unit tests.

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
- If status says Needs attention, its text and dot share the warning color and
  hovering either shows the actual startup issue. Fixing a global-hotkey conflict
  and registering a working shortcut clears that warning.
- Built-in packs are listed in Sound Library.
- Selecting each built-in pack updates the active-pack status.
- Switch to an uncached pack and immediately click Preview: wait for that pack to load,
  then hear its sound. Rapid switches must not preview the previous pack or let an
  older background load replace the final selection. Failed packs must report an error.
- Compare Raspberry Pi's short rounded taps with Orbit's bright, longer press/release
  sound using explicit previews and typing; test the other recent packs too.
- Typing in a normal text field plays the selected pack without noticeable lag.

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
- Double-clicking the tray icon opens the app.
- Tray menu shows Open SoundType, Hide to tray, Enabled, active pack, and Exit.
- Hide to tray hides the window and removes it from the taskbar.
- Open SoundType restores the window and taskbar entry.
- With "Keep SoundType running in the tray when closed" enabled, window close hides instead of exits.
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
- Warm, Thock, Crisp, and Soft Night presets update all three vertical sliders.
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
