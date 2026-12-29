# SoundType

**A keyboard sound studio for Windows.**

[Download for Windows x64](https://github.com/M3RCU3Y/SoundType/releases/latest/download/SoundType-win-x64-Release-portable.zip) · [What's new in 1.2.0](CHANGELOG.md) · [Check the SHA-256](https://github.com/M3RCU3Y/SoundType/releases/latest/download/SoundType-win-x64-Release-portable.sha256)

SoundType makes typing feel a little more alive. Choose from mechanical switches,
typewriters, quiet taps, and digital sound packs, then tune the sound until it
fits your desk, your mood, and the apps you use every day.

![SoundType 1.2.0 showing the six new keyboards, Night Press and its sound preview](docs/assets/soundtype-1.2-library.png)

[Explore the full Library](docs/assets/soundtype-library.png) · [Browse all 50 pack illustrations](docs/assets/soundtype-showcase.png)

## What It Does

SoundType runs quietly in the background and plays a sound when you type. You can
keep it subtle, make it satisfyingly mechanical, or switch to a warm typewriter
feel when you want a little character.

- Browse built-in sound packs for switches, typewriters, quiet keys, and digital taps.
- Preview sounds before you commit to a pack.
- Adjust volume, pitch, EQ, and mix controls.
- Set rules for specific apps, games, calls, or streaming setups.
- Keep it in the tray so it is there when you want it and out of the way when you do not.
- Import and export `.soundpack` files.

## Privacy

SoundType is built to feel local and quiet.

It reacts to key presses so it can play sound, but it does not store typed words,
typed characters, passwords, or key history. Your sound settings live on your PC,
and keystrokes are not sent to a server.

Read the short privacy note here: [docs/PRIVACY.md](docs/PRIVACY.md).

## Why SoundType Is Open Source

Keyboard-event utilities should be inspectable. SoundType is open source so
users can verify that it does not store typed text, send keystrokes to a
server, or hide telemetry behind a cute interface.

## Download

The portable Windows build is published from this repository's
[GitHub Releases](https://github.com/M3RCU3Y/SoundType/releases).

Download the latest `SoundType-win-x64-Release-portable.zip`, extract it, and run
`SoundType.exe`, the only file at the top of the extracted folder. Keep the
`App`, `Assets`, and `Documentation` folders alongside it.

To upgrade from **1.1.0**, use **Check for updates**. If the updater times out, follow the [manual upgrade steps](docs/PACKAGING.md#upgrading-from-110). For older versions, extract the latest release to a new folder first.

## Using SoundType

The **Gallery** and **List** buttons next to Sort switch between artwork and detailed rows. SoundType remembers your layout. Right-click a pack for favorites, previews and Studio comparison.

1. Open SoundType.
2. Open **Library → New** to hear the latest packs. The play button on each cover runs a short typing demo while your active pack stays selected. Press Escape to stop.
3. Click a cover or row to use that pack. Try the key buttons or adjust preview volume. Press Ctrl+F to search.
4. Fine-tune effects if you want a softer, sharper, warmer, or cleaner feel.
5. Add app rules when certain apps should be quieter, louder, or muted.

To share a sound, right-click any pack and choose **Save demo as WAV…**. SoundType renders the same short phrase with your effects, group levels and optional Enter bell. It uses a fixed master level even if you’re muted. It never records your typing, microphone or desktop audio.

The default toggle hotkey is `Ctrl+Alt+L`. SoundType keeps your existing custom shortcut. Click the keyboard icon in the sidebar to see your current shortcuts.

## Typing Lab

Open **Typing Lab** to try your current pack while you type. Follow a sample phrase or type freely. The keyboard uses your pack’s colors. **Key guide** highlights the next key and shows how accurately the current text matches the phrase. Turn it off for free typing. The arrows beside the pack name cycle through your filtered library. Click an on-screen key to audition it. Practice text clears when you switch pages or hide SoundType.

![Typing Lab and live output controls](docs/assets/soundtype-lab.png)

## Audio Effects

Use the five key group faders to balance typing against Space, Enter, Backspace and Tab. **Link volumes** moves the groups together. The master controls all sound. Double-click an EQ band to reset its gain. **Test mix** plays a phrase with the current settings.

![Audio Effects and the six channel mixer](docs/assets/soundtype-audio.png)

## Sidebar and tray

Click the pack cover to play or stop a typing demo. Click its name to reveal the active pack in the Library. The speaker button mutes and restores the master volume. Scroll over the slider for small changes. The **Listening** switch controls typing sounds independently of previews.

**Tray menu** opens the same controls as right-clicking the notification icon. Choose a pack by category or favorite, switch mixes or adjust the volume. Click the tray icon once to bring SoundType back. In **Settings**, choose separately what happens when you minimize or close the window.

## Studio

![SoundType Studio with three illustrated mixes and pack comparison](docs/assets/soundtype-studio.png)

- Try **Deep Focus** for a low mechanical sound, **After Hours** for quiet laptop taps or **Press Room** for a typewriter with a brass bell. The round play button auditions a mix. **Use mix** applies it.
- Pick two packs or choose **Shuffle pair**, adjust the tempo and press **Play A → B**. Each **Use** button changes just the pack. You can also start from a Library row’s **Compare in Studio** menu item.
- Name your current sound in **My mixes** and press Enter to save. Mixes include key levels, EQ and preamp, stereo settings, sample and pitch variation, and the Enter bell. Your master volume, app rules and shortcuts stay in place.
- **Undo switch** restores the setup from before the last Studio switch. Right-click the tray icon to reach **Studio mixes** while the window is hidden.

## Sound Packs

SoundType includes a mix of mechanical switch profiles, typewriter recordings,
and digital keyboard sounds. Some packs include press and release samples for a
more natural typing feel.

The **New** tab features six original packs. Willow Air and Hearth Desktop cover laptop and office typing. Midnight Marble and Violet Spark offer rounded and clicky mechanical sounds. Night Press and Linen Typewriter range from crisp to muted.

In **Settings → Enter Ding**, use the arrows to compare bells and turn on Return bell to hear one with each Enter press. Try Porcelain Drop for a gentle tap or Brass Plunger for a longer ring.

In **App Rules**, select a recent app or enter its process name. Give it a pack and volume, mute it, or choose **Only listed apps** to limit typing sounds to apps using that mode. Test the sound before saving. Last seen uses the current session only.

In **Keyboard Rules**, click a key to toggle its sound. Right-click or use Shift+F10 to edit the key. You can also press Ctrl+F, search for a key and press Enter to select it. Choose a sound group to map that key across packs. Auto follows the current pack, as does a group that the pack lacks. **Custom** highlights your assignments. **Undo** restores the previous key rules after an edit or reset.

![Keyboard Rules with three example sound assignments](docs/assets/soundtype-keyboard.png)

The library combines sourced recordings with edited effects generated using OpenAI Sound. See
[THIRD_PARTY_NOTICES.md](THIRD_PARTY_NOTICES.md) for details.

## License

SoundType's source code is licensed under the [MIT License](LICENSE).
Bundled audio and other third-party material may have separate terms and are
not relicensed by the source-code license. See
[THIRD_PARTY_NOTICES.md](THIRD_PARTY_NOTICES.md) for provenance and applicable
notices.

## For Developers

SoundType is a WPF desktop app built with .NET 10 LTS.

Run it locally:

```powershell
.\.tools\dotnet\dotnet.exe run --project .\src\SoundType.App\SoundType.App.csproj
```

Build and test:

```powershell
.\.tools\dotnet\dotnet.exe build .\SoundType.sln
.\.tools\dotnet\dotnet.exe test .\SoundType.sln
```

Create the portable release:

```powershell
powershell -ExecutionPolicy Bypass -File .\tools\publish-portable.ps1
```

The directly launchable app is written to:

```text
artifacts\publish\SoundType\SoundType.exe
```

The release zip and checksum are written to:

```text
artifacts\SoundType-win-x64-Release-portable.zip
artifacts\SoundType-win-x64-Release-portable.sha256
```

More project notes:

- [Repository guide](docs/REPO_GUIDE.md)
- [Development guide](docs/DEVELOPMENT.md)
- [Packaging guide](docs/PACKAGING.md)
- [Sound pack format](docs/SOUND_PACK_FORMAT.md)
- [Manual QA checklist](docs/QA_CHECKLIST.md)
- [Roadmap](docs/ROADMAP.md)
