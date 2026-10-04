# Polish and update QA — 2026-09-07

Implemented:
- Stable button/card geometry, keyboard-focus and disabled feedback, immediate library scrolling.
- Scoped audio and keyboard reset actions; working EQ preset menu replaces inert Save Preset.
- Fixed sidebar update action with check/download/verify/error states and download cancellation.
- Official Windows x64 release selection, checksum and archive validation before shutdown.
- Staged file replacement, preserved unlisted custom files, backups, journal and rollback.
- Hover auditions are limited to the Settings Enter Ding dropdown: 160 ms dwell, individual bell auditions, 20 ms cancellation fade. Sound-library rows do not play on hover.
- Hover does not activate a pack or select a bell; cancelled/missing-pack previews cannot fall back to the active sound.
- Apple Pro and Leopold FC660M: 16 distinct extracted keys each, matching generated artwork.
- Velvet Handbell, Glass Glockenspiel and Quiet Singing Bowl (19 named bells total).

Validation:
- 196 automated tests passed, including audio decode/decay, cancellation/voice cleanup,
  malformed archives/checksums and installer success/collision/forced-copy-failure rollback.
- Installer tests use disposable temporary installations and suppress restart; no live remote update installed.
- Debug build: zero warnings/errors. Native UI checked for library artwork/count, Settings,
  update placement and bell choices. Dropdown height was corrected after that visual check.
- Source pages identify the five recordings as CC0. Source URLs, hashes, excerpt times,
  transformations and artwork prompts are retained in the provenance docs.

Updater recovery files remain under `%TEMP%/SoundTypeUpdate/<id>` (install.log,
journal.jsonl and backup) for diagnosis. This is a portable, per-file rollback installer;
it is not a transactional filesystem update and does not claim recovery from sudden power loss.
