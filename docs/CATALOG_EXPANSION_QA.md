# September 2026 catalog and audio cleanup

## Delivered

- Four new CC0 recording packs: Royal Quiet De Luxe, Smith Corona, HHKB Topre
  45g and IBM Model F XT; 16 unique key samples each.
- Four Enter overlays: Reception Bell, Silver Cycle Bell, Felt Desk Bell and
  Soft Cycle Chime. The latter two are softer versions of the two new sources.
- Ten generated preview images: six previously missing typewriter images and
  four images for the new packs. All 26 visible packs now have artwork.
- Removed unused three-band EQ, the unused enqueue alias, demo pack metadata,
  artificial sort order and fabricated release dates.
- Fixed failed-output initialization cleanup, repeat disposal, variation-pool
  changes, cached random-selection state and EQ/pitch bypass for overlays.
- Settings binding no longer overwrites saved volume, pitch or start-hidden
  preferences. Startup status, active pack and sidebar hotkey reflect settings.
  Replaced inert pitch/latency toggles with a working Audio Effects link and
  accurate buffer information; removed the invented cache size.

## Verification

- Solution build: zero warnings, zero errors.
- Test suite: 173 passed, zero failed.
- Every built-in pack validates and decodes through SoundPackLoader.
- Bell decay tests pass, including the four new overlays.
- All 64 new key files have unique hashes, with no exact duplicates among
  existing catalog WAV files. Mono PCM16 at 44.1 kHz, 77–180 ms long,
  peak headroom, and zero-valued faded endpoints were checked.
- Desktop smoke check: catalog discovery, search, generated artwork, real
  author/sample counts, HHKB preview/waveform, active-pack settings and the
  16-bell picker were exercised in the packaged app.
- Portable executable, zip and SHA256 are produced by publish-portable.ps1.

Physical speaker quality, end-to-end hardware latency, device unplug/replug,
and every tray/startup combination have not been manually verified. Source
recordings are HQ MP3 previews, not lossless originals. Special keys in the new
packs use normal-group fallback because the source recordings do not label
individual keys. See SAMPLE_PROVENANCE.md and PACK_ARTWORK.md for sources and
image prompts.
