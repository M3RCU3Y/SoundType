# SoundType pack artwork

The Library ships a separate transparent 512 × 512 PNG for each of its 50 visible sound packs. SoundType reuses each image over the colors in its manifest. The gallery and list share a single 224-pixel decode for each cover, with separate lighting and framing. The active spotlight uses the full-size artwork. The hidden `SoundType-EnterDing` pack supplies system sounds and has no Library card.

## Artwork sources

The illustrations are original miniatures modeled procedurally in Blender. They use purpose-built geometry, generated materials and area lights. All geometry and shaders live in [tools/pack_art](../tools/pack_art). No downloaded models, textures, manufacturer logos or third-party preview images are needed. Hardware names identify the associated audio. The proportions and colors of the illustrations are stylized.

| Source | Covers | Details |
| --- | ---: | --- |
| [switches.py](../tools/pack_art/switches.py) | 15 | Housings, stems, leaf contacts, springs and pins |
| [typewriters.py](../tools/pack_art/typewriters.py) | 15 | Manual and electric machines, platen, paper, ribbon and keybeds |
| [keyboards.py](../tools/pack_art/keyboards.py) | 13 | Compact, full-size and laptop layouts |
| [keycaps.py](../tools/pack_art/keycaps.py) | 7 | Artisan key clusters with raised inlays |

The [shared modeling helpers](../tools/pack_art/geometry.py) create rounded housings, metal trim and translucent materials. The [renderer](../tools/pack_art/render.py) frames each model in an orthographic camera. A colored bounce card contributes reflections while remaining invisible to the camera. The transparent edges let SoundType change the backdrop without storing a second image.

For the audio sources and applicable recording licenses, see [Sample provenance](SAMPLE_PROVENANCE.md) and the source files inside each pack. The separate category illustrations and Studio scenes are documented in [Studio artwork](STUDIO_ARTWORK.md).

## Regeneration

Run from the repository root. The checked-in previews were rendered with Blender 5.3.1, Cycles CPU, 32 samples and denoising. Blender is only a maintainer tool. SoundType can build and run directly with the checked-in PNGs.

Use the following PowerShell setup, adjusting the Blender path for the installed version.

```powershell
$blender = 'C:\Program Files\Blender Foundation\Blender 5.3\blender.exe'
$render = @('--background', '--factory-startup', '-t', '2', '--python-exit-code', '1',
            '--python', 'tools/pack_art/render.py', '--')
```

Check model coverage and the manifest color pairs. An optional JSON export collects all swatches by pack folder.

```powershell
& $blender @render --check --palette artifacts/pack-art/palette.json
```

Render a quick proof or regenerate the complete set in the ignored `artifacts/pack-art/render` directory. The renderer accepts folder names after the options. Omitting names renders all models. Compare decoded pixels when checking repeat renders because Blender records the date and elapsed render time in the PNG metadata.

```powershell
& $blender @render --size 160 --samples 8 KSP-Alpaca SoundType-Linen
& $blender @render
```

Use `--install` to replace the selected pack files after checking the proofs. This option requires 512-pixel images with at least 32 samples.

```powershell
& $blender @render --install KSP-Alpaca SoundType-Linen
```

## Adding a model

1. Match the model dictionary key to the folder under `assets/packs`. Give each visible pack exactly one model.
2. Set `previewImage` to `preview.png` in `pack.json`. Supply `previewBackground` and `previewAccent` as six-digit hex colors, including the leading `#`. These control the bounce tint and rim light as well as the in-app palette.
3. Choose yaw, elevation and roll in degrees, then set the family-specific materials and proportions. Keep the silhouette recognizable at 48 pixels and leave room at the edges.
4. Run the catalog check, inspect a proof, install the selected image and review it in the sidebar and Library. Commit the model, manifest and PNG together.

The audio curation tools preserve the existing preview and palette fields. The older `tools/draw-pack-icons.py` draws the previous flat illustrations and skips packs with palette fields, even with `--force`.

## Historical artwork records

The following prompts and notes describe previous versions of the pack art. The current transparent renders replace those PNGs. This archive preserves the provenance of earlier releases and the link to the original October prompt file.

<details>
<summary>September and October 2026 illustration notes</summary>

Generated with the built-in image_gen tool on 2026-09-07. Images are illustrative pack icons, not official manufacturer logos or exact hardware documentation. Existing switch artwork supplied the visual direction: isolated three-quarter 3D objects, softly lit materials and a pastel circular backdrop.

All images are saved as `assets/packs/<folder>/preview.png`.

Prompt template:

> Create one square app sound-pack icon: SUBJECT. Match a premium softly lit 3D product render, three-quarter isometric view, tangible realistic materials, centered object filling 80% of image, one flat pastel circular disk behind object. Transparent background outside disk and object. Clean crisp silhouette legible at 64px. No lettering, no text, no watermark, no additional objects. Save the generated image.

| Folder | Subject |
| --- | --- |
| Chosic-TypewriterDesk | warm cream desktop manual typewriter, terracotta circle |
| Freesound-CloseVintage | close vintage burgundy manual typewriter, dusty rose circle |
| Freesound-Gate13Actions | charcoal manual typewriter with chrome carriage lever, muted blue circle |
| Freesound-OlivettiCollege | compact orange Olivetti College style portable typewriter, warm peach circle |
| Freesound-WW2Typewriter | 1940s black metal typewriter with round ivory keys, olive circle |
| Freesound-RoyalQuietDeLuxe | 1950s mint green Royal Quiet De Luxe style typewriter, sage circle |
| Freesound-SmithCorona | cream and turquoise Smith Corona portable typewriter, aqua circle |
| Freesound-HHKBTopre | ivory compact 60 percent HHKB style keyboard with dark gray modifiers, muted lilac circle |
| Freesound-IBMModelF | 1980s beige IBM Model F XT style keyboard with tall stepped keys, warm sand circle |


### Second keyboard pair

Generated separately with the built-in image_gen tool on 2026-09-07.

Prompt:
> One square SoundType pack icon: SUBJECT. Premium photorealistic softly lit 3D product illustration, three-quarter isometric view, centered with generous 12 percent margins; circular pastel disk behind keyboard, transparent background outside disk. Match the existing SoundType pack icon collection. Crisp clean silhouette at 64px, no letters, logos, watermark or decoration.

- Freesound-ApplePro: translucent clear acrylic Apple Pro style keyboard with white rounded keycaps, pale ice-blue circular backdrop.
- Freesound-LeopoldFC660M: compact Leopold FC660M style mechanical keyboard, navy case and cream PBT keycaps with warm gray modifiers, muted slate-blue circular backdrop.

Illustrations are representative pack artwork, not official logos or exact hardware diagrams.

### October 2026 collection

The four new icons were refined with the built-in `image_gen` tool on 2026-10-02.
The first procedural illustrations supplied subject and palette references;
`Freesound-RoyalQuietDeLuxe/preview.png` supplied the typewriter style and
`Freesound-HHKBTopre/preview.png` supplied the keyboard style. Final icons use
detailed softly lit 3D objects, pastel disks, tangible materials, soft shadows
and transparent backgrounds. They are representative illustrations, not exact
hardware diagrams. Each final image is saved at its pack's `preview.png`.

The complete prompt set and reference paths are recorded in
[OCTOBER_ARTWORK_PROMPTS.json](OCTOBER_ARTWORK_PROMPTS.json). The audio-curation
script preserves these committed images when regenerating samples.

- BigSoundBank-HermesPrecisa305: sage typewriter and pale green disk.
- OpenGameArt-OrbitTypewriter: terracotta typewriter and warm rose disk.
- Freesound-AppleALPSOrange: ivory keyboard and sand disk.
- BigSoundBank-RaspberryPi: white keyboard with raspberry-red lower case and pale mauve disk.

### Distinct-switch collection

The eight icons for the 2026-10-02 packs are procedural isometric drawings made
by `tools/draw-pack-icons.py` (Pillow), not image_gen renders. Each uses its own
body, keycap and disk colours so no two packs share an icon. To replace one with
a photoreal render, reuse the second-keyboard-pair prompt above with:

- Freesound-StavClicky: navy 65 percent keyboard, white keycaps, blue modifiers, pale sky disk.
- Freesound-StavTactile: walnut-brown keyboard, cream keycaps, brown modifiers, peach disk.
- Freesound-UnicompBucklingSpring: black full-size Model M style keyboard, gray tall keycaps, sage-gray disk.
- Freesound-WhiteFoxHakoViolet: white compact keyboard, lavender keycaps, purple modifiers, pink disk.
- Freesound-MacBookPro2018: silver laptop, black butterfly keys, open blue screen, blue-gray disk.
- Freesound-BrotherTypewriter: pale blue-gray portable typewriter, white round keys, light blue disk.
- Freesound-LeipzigTypewriter: dark green office typewriter, ivory keys with brass rims, mint disk.
- Freesound-OfficeTypewriter: black manual typewriter, ivory keys with gold rims, wheat disk.
- Freesound-KailhBoxJade: black keyboard, white keycaps, jade modifiers, mint disk.
- Freesound-GateronBabyKangaroo: graphite low-profile board, cream keycaps, orange modifiers, peach disk.
- Freesound-LogitechK811: thin silver board, black flat keys, pale grey disk.
- Freesound-TechnicsGatYellow: tall beige vintage board, cream keycaps, grey modifiers, butter-yellow disk.
- Freesound-IBMElectric85: red electric typewriter, ivory keys with slate rims, blush disk.
- Freesound-KeychronK7Pro: low-profile dark board, red modifiers, cool grey disk.
- Freesound-Ikki68WSBrown: white case, dark keycaps, steel-blue modifiers and spacebar, pale aqua disk.
- Freesound-GloriousPanda: black case, white keycaps, black modifiers, rose disk.

</details>
