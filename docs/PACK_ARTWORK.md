# Pack artwork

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


## Second keyboard pair

Generated separately with the built-in image_gen tool on 2026-09-07.

Prompt:
> One square SoundType pack icon: SUBJECT. Premium photorealistic softly lit 3D product illustration, three-quarter isometric view, centered with generous 12 percent margins; circular pastel disk behind keyboard, transparent background outside disk. Match the existing SoundType pack icon collection. Crisp clean silhouette at 64px, no letters, logos, watermark or decoration.

- Freesound-ApplePro: translucent clear acrylic Apple Pro style keyboard with white rounded keycaps, pale ice-blue circular backdrop.
- Freesound-LeopoldFC660M: compact Leopold FC660M style mechanical keyboard, navy case and cream PBT keycaps with warm gray modifiers, muted slate-blue circular backdrop.

Illustrations are representative pack artwork, not official logos or exact hardware diagrams.

## October 2026 collection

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

## Distinct-switch collection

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
