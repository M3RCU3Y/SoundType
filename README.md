# SoundType

**A keyboard sound studio for Windows.**

SoundType makes typing feel a little more alive. Choose from mechanical switches,
typewriters, quiet taps, and digital sound packs, then tune the sound until it
fits your desk, your mood, and the apps you use every day.

![SoundType app showcase](docs/assets/soundtype-showcase.png)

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

Version 1.1.0 adds more sound packs and an in-app updater. If you are moving
from v1.0, download and extract the new ZIP once; subsequent releases can be
installed with **Check for updates**. See [the changelog](CHANGELOG.md).

## Using SoundType

1. Open SoundType.
2. Pick a sound pack from the Library.
3. Preview the pack and adjust the volume.
4. Fine-tune effects if you want a softer, sharper, warmer, or cleaner feel.
5. Add app rules when certain apps should be quieter, louder, or muted.

The default toggle hotkey is `Ctrl+Alt+L`; an existing custom shortcut is kept.

## Sound Packs

SoundType includes a mix of mechanical switch profiles, typewriter recordings,
and digital keyboard sounds. Some packs include press and release samples for a
more natural typing feel.

The bundled audio uses sourced material and attribution where required. See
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
