# Changelog

## 1.2.0 — 2026-12-28

SoundType 1.2.0 adds Studio, Typing Lab and a gallery of 50 keyboards. Open **Library → New** to hear the six additions without changing your active pack.

If the 1.1.0 updater times out, exit SoundType from the tray and extract the entire new ZIP into a fresh folder. Copy your custom packs into `Assets\packs` before starting the new copy. Your settings stay in `%APPDATA%\SoundType`.

### Navigation, typing and Windows controls

- Reworked navigation around seven illustrated sections and a compact player. Click the cover to hear a demo, the name to find the active pack or the speaker to mute and restore the previous volume.
- Replaced the Windows icon with a keycap and waveform in 11 sizes. New vector controls and a separate 3D illustration for each of the 50 visible packs carry through the Library, Studio, settings and notification area.
- Added Typing Lab with practice phrases, pack-colored keycaps, a next-key guide, live accuracy, speed and pack switching.
- Added a Custom filter, direct assignment buttons, keyboard search and one-step Undo to Keyboard Rules. Fixed the Windows Page Down alias so its assigned sound and exclusions take effect.
- Separated minimize and close preferences. Preserved the existing close behavior for users upgrading from previous versions.
- Added single-click restore and a shared tray menu for volume, favorite packs, categories and saved mixes. Hidden windows now stop preview playback and meter redraws.

### Studio

- Audition Deep Focus, After Hours and Press Room, save your own mixes, switch from the tray and undo the last Studio switch.
- Compare packs back to back with a shared typing phrase, adjustable tempo, shuffle and a live waveform.
- Connected EQ preamp and stereo balance to playback. Raise a fader to increase gain. Double-click an EQ band to reset it.
- Added color-coded mixer channels and stereo meters that catch short keystrokes between screen redraws.
- Isolated mix previews from live audio settings and made shutdown wait for settings writes already in progress.

### Library and playback

- Added Willow Air and Hearth Desktop for everyday typing, Midnight Marble and Violet Spark for mechanical switches, and Linen Typewriter and Night Press for typewriter sounds.
- Added four Enter bells. Choose Brass Plunger, Porcelain Drop, Crystal Tick or Amber Bell in Settings.
- Switch between a responsive cover gallery and detailed rows. The Library keeps your layout, and right-clicking a pack opens its actions.
- Save a stereo WAV of any pack playing the demo phrase with your current effects, group levels and optional Enter bell.
- Rebuilt both cycle bells to remove background speech, tightened the Felt Desk Bell attack and added a brass ring to Warm Carriage Bell. Smoothed sharp line bells and reduced volume jumps in Random mode.
- Compare packs with a cancellable typing demo, adjust preview volume, and audition each key group with its own waveform. Browse Enter bells using previous and next controls.
- Added channel mutes, linked faders, master mix testing, app rule previews and persistent per-key sound group choices. Pitch variation and sample duration now report what the engine uses.
- Corrected the Cherry MX Brown Enter release, removed six duplicate sounds from Opera GX and Cherry KC 1000, and refreshed all pack covers.
- Each file is decoded and normalized once per pack. A file listed in several groups now contributes once to the normalization median.

### Reliability

- Keep the current app’s assigned pack available across demos. Refresh its audio after imports and keep file loading out of the keyboard hook.
- Apply app rules to the focused process while remembering the previous external app separately in the rule editor.
- Show real session activity and rule previews, add one-click volume levels and stop the editor deleting a different app’s rule after changing the process name.
- Speed up the updater’s preflight checks by avoiding repeated reads of the same folders. Check newly created links at handoff and show progress during rollback.
- Audio now starts even when no output device is available at launch (for
  example a Bluetooth headset that connects after sign-in) and recovers once
  one appears. Failed device reopen attempts are rate limited instead of
  retried on every keystroke, keeping the keyboard hook responsive.
- A failing key handler can no longer crash SoundType or swallow the keystroke
  from the low-level keyboard hook.
- Exiting now waits for the final settings save. A slow or locked settings file no longer blocks hiding to the tray.
- A corrupt `settings.json` is kept as a `.corrupt-*.bak` copy instead of being
  overwritten with defaults. Null app rules or process names no longer crash
  startup, and excluded keys stay case-insensitive after loading.
- An "Enabled only" app rule with a blank app name no longer mutes every app.
- Unexpected UI errors are logged to `%AppData%\SoundType\error.log` and no
  longer close the app.

### Accessibility

- Added screen-reader names to icon-only buttons (window controls, "More
  actions", favorites), sliders, search boxes and selectors.

## 1.1.0 — 2026-10-03

Changes since the published v1.0 release.

### Sound packs and artwork

- Expanded the library from 22 to 44 selectable packs, plus the hidden Enter
  Ding collection. Added 26 packs from independent CC0 recordings:
  Apple ALPS Orange, Apple Pro, Brother Typewriter, Gateron Baby Kangaroo,
  Glorious Panda, HHKB Topre 45g, Hermes Precisa 305, IBM Electric 85,
  IBM Model F XT, Kailh Box Jade, Keychron K7 Pro, Leipzig Typewriter,
  Leopold FC660M, Logitech K811, MacBook Pro 2018, Old Office Typewriter,
  Orbit Typewriter, Raspberry Pi Keyboard, Royal Quiet De Luxe, Smith Corona,
  StavSounds Clicky, StavSounds Tactile, Technics Gat Yellow,
  Unicomp Buckling Spring, WhiteFox Hako Violet and ikki68 Aurora.
- Added matching pack illustrations, including missing artwork for existing
  typewriter packs. Source URLs, authors, licenses, hashes and excerpt details
  are retained in the pack folders and provenance guides.
- Raspberry Pi retains its short, rounded keyboard taps; Orbit retains its
  bright typewriter strokes. Removed duplicated Mechvibes MX Black, Blue and
  Brown packs and BMacZero Typewriter Tap; saved selections, favorites and app
  rules move to their replacements.
- Removed repeated, overlapping, late and noisy clips; balanced outlying key
  levels, filtered sharp noise in NovelKeys Cream Tab and corrected DC offset.
  Added reproducible waveform and quality audits.

### Enter ding and playback

- Expanded Enter ding from 12 to 20 choices: Reception Bell, Silver Cycle Bell,
  Felt Desk Bell, Soft Cycle Chime, Velvet Handbell, Glass Glockenspiel,
  Quiet Singing Bowl and Hermes Margin Bell join the existing options.
- Hovering a sound in Settings' Enter Ding dropdown auditions it without changing
  the selection, even when the overlay is disabled. Auditions respect volume and
  stop when leaving an option, scrolling, closing the menu or leaving the app.
  Library rows remain silent on hover.
- Fixed immediate previews and rapid pack switching playing a previously active
  pack. Explicit previews wait for the requested pack and never substitute another.
- Consistent and Natural modes give each key a stable sample; Natural adds small
  variations without a repeating loop. Random mode avoids consecutive repeats.
  Random bells use the full collection independently of keyboard variation.
- Added shared-mode WASAPI output with a WaveOut fallback and default-device
  change handling. Improved silence trimming, edge fades and normalization
  headroom, and corrected overlay EQ/pitch bypass and output cleanup.
- Recovered keyboard repeat tracking after missed key-up events; app rules resolve
  special-key groups using the pack that will actually play.

### Interface and reliability

- Smoother scrolling, delayed search filtering and cached artwork, sizes and
  waveform loading make the larger library easier to browse. Added useful
  library sorting and working audio preset menus.
- Removed the Local Mode footer and redundant sidebar divider. Improved icon
  contrast, aligned Report an issue with Open Pack Folder, and polished button,
  card, keyboard-focus and disabled states.
- Needs attention now uses consistent warning colors and explains the actual
  startup issue in its tooltip. Successful hotkey registration clears the warning.
- Fixed saved playback settings being overwritten during UI initialization;
  replaced inactive controls and placeholder counts with working actions and data.
- Added single-instance startup: opening the executable again restores the
  existing window, including from the tray, with one audio engine and keyboard hook.

### Portable releases and updates

- SoundType.exe is the only file at the extracted folder's top level. Runtime,
  packs/artwork and guides are grouped into App, Assets and Documentation.
- Added Check for updates with newer stable GitHub release discovery, Install
  update, download progress, cancellation, retry and clear failure messages.
- Verify the ZIP checksum, app version and archive paths before closing the app.
  Installation performs a writable-folder check, saves preferences, installs a
  complete new runtime before switching the executable, and restarts SoundType.
- Preserve settings and unlisted custom files/packs. Backups, a journal and rollback
  restore replaced or retired files on installation failure; restart reports the
  result, and successful updates clean up temporary downloads. Reading the recovery
  journal while installation runs does not interrupt the update.
- Merged the .NET 10 migration and MIT source license from GitHub. Releases include
  the runtime, so users do not need to install .NET. Bundled audio retains its own
  license notices. Refreshed development, packaging, provenance and QA guides.

### Upgrading from v1.0

The published v1.0 predates the in-app updater. Download the new portable ZIP,
extract it into a fresh folder and open SoundType.exe once. Existing preferences
are loaded from the same Windows settings folder. If you imported custom packs,
copy those pack folders into the new Assets/packs folder. Keep App, Assets and
Documentation alongside the executable. Future releases can be installed using
Check for updates in this version.

### Verification

- .NET 10 Release build completes with no warnings or errors; all 256 automated
  tests pass, including update validation, cancellation, rollback, concurrent
  journal reading, preview routing, settings and real bundled-pack decoding.
- All 45 bundled pack folders validate. Waveform checks cover 721 samples with
  no cross-pack duplicated recordings. All 26 newly added keyboard/typewriter
  packs have no quality-audit flags.
- The separate quality audit retains advisories for intentionally short digital
  and release sounds, ringing tails and quiet variants, plus a few legacy attacks
  and bright bell transients. See the provenance guide for their scope. Hardware
  listening and device latency are not certified by these automated checks.

[Full comparison](https://github.com/M3RCU3Y/SoundType/compare/v1.0...v1.1.0)
