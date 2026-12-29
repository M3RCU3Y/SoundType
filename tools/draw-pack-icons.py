"""Legacy flat previews. Use tools/pack_art/render.py for the current artwork.

Requires Pillow. Run from the repo root:

    python tools/draw-pack-icons.py [--force]

Icons are shaded isometric illustrations on a pastel disk with a transparent
background, sized 512x512 like the rest of the catalog. Existing preview.png
files are kept unless --force is given. Packs with a live palette always use
the Blender renderer, even when their preview is missing.
"""
import math
import sys
from pathlib import Path

from PIL import Image, ImageDraw, ImageFilter
from pack_art.manifest import preview_fields

ROOT = Path(__file__).resolve().parents[1]
PACKS = ROOT / 'assets/packs'
SIZE = 512
SS = 4  # supersampling factor
W = SIZE * SS

# Screen directions of the model axes: x runs up-right, y runs down-right.
AX = (0.88 * SS, -0.30 * SS)
AY = (0.52 * SS, 0.72 * SS)
AZ = 0.95 * SS


def hexrgb(value):
    value = value.lstrip('#')
    return tuple(int(value[i:i + 2], 16) for i in (0, 2, 4))


def shade(rgb, factor):
    return tuple(max(0, min(255, round(c * factor))) for c in rgb) + (255,)


class Scene:
    def __init__(self, origin):
        self.ox, self.oy = origin
        self.items = []  # (depth, polygon points, fill)

    def p(self, x, y, z):
        return (self.ox + x * AX[0] + y * AY[0], self.oy + x * AX[1] + y * AY[1] - z * AZ)

    def box(self, x, y, z, w, d, h, color, inset=0.0, depth=None):
        """Axis-aligned box; inset tapers the top like a keycap."""
        c = hexrgb(color) if isinstance(color, str) else color
        b = [self.p(x, y, z), self.p(x + w, y, z), self.p(x + w, y + d, z), self.p(x, y + d, z)]
        t = [self.p(x + inset, y + inset * 1.4, z + h), self.p(x + w - inset, y + inset * 1.4, z + h),
             self.p(x + w - inset, y + d - inset * 0.6, z + h), self.p(x + inset, y + d - inset * 0.6, z + h)]
        key = depth if depth is not None else (y + d) * 10 - x + z * 0.1
        self.items.append((key, [b[3], b[2], t[2], t[3]], shade(c, 0.74)))   # front
        self.items.append((key + 1e-3, [b[0], b[3], t[3], t[0]], shade(c, 0.6)))  # left end
        self.items.append((key + 2e-3, t, shade(c, 1.0)))
        # soft top-edge highlight
        hl = [t[3], t[2], self._lerp(t[2], t[1], .18), self._lerp(t[3], t[0], .18)]
        self.items.append((key + 3e-3, hl, shade(c, 1.08)))

    def slab(self, points3d, color, factor=1.0, depth=0):
        c = hexrgb(color) if isinstance(color, str) else color
        self.items.append((depth, [self.p(*q) for q in points3d], shade(c, factor)))

    def cylinder_key(self, x, y, z, r, h, cap, rim, depth=None):
        """Round typewriter key: stem plus a rimmed disc seen from above."""
        key = depth if depth is not None else (y + r) * 10 - x + z * 0.1
        n = 40
        top = [self.p(x + r * math.cos(a), y + r * math.sin(a), z + h) for a in
               (2 * math.pi * i / n for i in range(n))]
        bottom = [self.p(x + r * math.cos(a), y + r * math.sin(a), z) for a in
                  (2 * math.pi * i / n for i in range(n))]
        side = bottom + list(reversed(top))
        self.items.append((key, side, shade(hexrgb(rim), 0.62)))
        self.items.append((key + 1e-3, top, shade(hexrgb(rim), 1.0)))
        inner = [self.p(x + r * .74 * math.cos(a), y + r * .74 * math.sin(a), z + h + .01) for a in
                 (2 * math.pi * i / n for i in range(n))]
        self.items.append((key + 2e-3, inner, shade(hexrgb(cap), 1.0)))

    @staticmethod
    def _lerp(a, b, t):
        return (a[0] + (b[0] - a[0]) * t, a[1] + (b[1] - a[1]) * t)

    def render(self, draw):
        for _, pts, fill in sorted(self.items, key=lambda i: i[0]):
            draw.polygon(pts, fill=fill)

    def bounds(self):
        xs = [pt[0] for _, pts, _ in self.items for pt in pts]
        ys = [pt[1] for _, pts, _ in self.items for pt in pts]
        return min(xs), min(ys), max(xs), max(ys)


def keyboard(scene, spec):
    cols, rows = spec['cols'], spec['rows']
    u = 22.0
    gap = 2.4
    case_w, case_d = cols * u + 14, rows * u + 14
    scene.box(0, 0, 0, case_w, case_d, spec.get('case_h', 14), spec['case'], depth=-1e6)
    accent_cols = spec.get('accent_cols', 1)
    for r in range(rows):
        x = 7.0
        widths = spec['row_layout'](r, cols)
        for i, wu in enumerate(widths):
            w = wu * u - gap
            edge = i < accent_cols or i >= len(widths) - accent_cols
            space = wu >= 5
            color = spec['accent'] if (edge or (space and spec.get('accent_space'))) else spec['keys']
            if spec.get('highlight') and (r, i) in spec['highlight']:
                color = spec['highlight_color']
            scene.box(x, 7 + r * u, spec.get('case_h', 14) - 4, w, u - gap,
                      spec.get('key_h', 12), color, inset=spec.get('inset', 2.6))
            x += wu * u
    return case_w, case_d


def standard_rows(r, cols):
    if r == 4:
        return [1.25, 1.25, 1.25, cols - 7.5, 1.25, 1.25, 1.25]
    first = [1.0, 1.5, 1.75, 2.25][r]
    last = [2.0, 1.5, 2.25, 2.75][r]
    middle = cols - first - last
    return [first] + [1.0] * int(round(middle)) + [last]


def laptop(scene, spec):
    w, d = 300.0, 190.0
    scene.box(0, 0, 0, w, d, 6, spec['case'], depth=-1e6)
    # lid rising from the back edge
    lid_h = 190
    tilt = 26
    scene.slab([(0, 0, 6), (w, 0, 6), (w, -tilt, 6 + lid_h), (0, -tilt, 6 + lid_h)],
               spec['case'], 0.86, depth=-2e6)
    scene.slab([(10, -1, 16), (w - 10, -1, 16), (w - 10, -tilt + 2, lid_h - 4), (10, -tilt + 2, lid_h - 4)],
               '#1d2230', 1.0, depth=-1.9e6)
    scene.slab([(14, -1.5, 22), (w - 14, -1.5, 22), (w - 14, -tilt + 3, lid_h - 10), (14, -tilt + 3, lid_h - 10)],
               spec['screen'], 1.0, depth=-1.8e6)
    u, gap = 19.0, 2.6
    for r in range(5):
        x = 22.0
        widths = standard_rows(r, 14)
        for wu in widths:
            scene.box(x, 14 + r * u, 5.6, wu * u - gap, u - gap, 1.4, spec['keys'], inset=0.6)
            x += wu * u
    scene.box(w / 2 - 55, 14 + 5 * u + 8, 5.8, 110, 52, 0.4, shade(hexrgb(spec['case']), 0.94)[:3])


def typewriter(scene, spec):
    w, d = 250.0, 210.0
    body, trim = spec['body'], spec['trim']
    # base and stepped deck
    scene.box(0, 40, 0, w, d - 40, 30, body, depth=-1e6)
    scene.box(-8, 0, 30, w + 16, 52, 40, body, depth=-0.9e6)          # carriage housing
    scene.box(-22, 6, 70, w + 44, 30, 26, trim, depth=-0.8e6)          # platen
    scene.box(-34, 12, 80, 12, 18, 16, '#c9ccd2', depth=-0.79e6)       # knob left
    scene.box(w + 22, 12, 80, 12, 18, 16, '#c9ccd2', depth=-0.79e6)    # knob right
    scene.slab([(14, 22, 96), (w - 14, 22, 96), (w - 22, 12, 210), (22, 12, 210)],
               '#fbfaf5', 1.0, depth=-0.7e6)                                  # paper
    scene.slab([(w + 26, 4, 96), (w + 60, -10, 120), (w + 64, -6, 126), (w + 30, 8, 100)],
               '#d7dae0', 1.0, depth=-0.69e6)                                 # return lever
    scene.box(20, 52, 30, w - 40, 18, 18, shade(hexrgb(body), 0.82)[:3], depth=-0.6e6)  # type basket
    rows = [11, 11, 10, 9]
    for r, count in enumerate(rows):
        y = 80 + r * 30
        z = 30 + (3 - r) * 7
        x0 = (w - count * 21) / 2 + 10.5 + r * 4
        for i in range(count):
            scene.cylinder_key(x0 + i * 21, y, z, 8.2, 12, spec['key'], spec['rim'])
    scene.box(w / 2 - 70, 80 + 4 * 30 - 4, 30, 140, 12, 9, spec['rim'])  # space bar


def render(folder, spec):
    img = Image.new('RGBA', (W, W), (0, 0, 0, 0))
    draw = ImageDraw.Draw(img)
    r = W * 0.43
    draw.ellipse([W / 2 - r, W / 2 - r, W / 2 + r, W / 2 + r], fill=hexrgb(spec['disk']) + (255,))

    scene = Scene((0, 0))
    spec['draw'](scene, spec)
    x0, y0, x1, y1 = scene.bounds()
    scale_room = 0.78 * W / max(x1 - x0, y1 - y0)
    # Re-render at a scale that fills ~78% of the icon, centred.
    global AX, AY, AZ
    saved = AX, AY, AZ
    AX = (AX[0] * scale_room, AX[1] * scale_room)
    AY = (AY[0] * scale_room, AY[1] * scale_room)
    AZ = AZ * scale_room
    scene = Scene((0, 0))
    spec['draw'](scene, spec)
    x0, y0, x1, y1 = scene.bounds()
    scene = Scene((W / 2 - (x0 + x1) / 2, W / 2 - (y0 + y1) / 2 + W * 0.01))
    spec['draw'](scene, spec)
    AX, AY, AZ = saved

    # soft contact shadow
    shadow = Image.new('L', (W, W), 0)
    sx0, sy0, sx1, sy1 = scene.bounds()
    ImageDraw.Draw(shadow).ellipse([sx0 + W * .04, sy1 - W * .16, sx1 - W * .02, sy1 + W * .02], fill=90)
    shadow = shadow.filter(ImageFilter.GaussianBlur(W * 0.025))
    disk_mask = Image.new('L', (W, W), 0)
    ImageDraw.Draw(disk_mask).ellipse([W / 2 - r, W / 2 - r, W / 2 + r, W / 2 + r], fill=255)
    shadow = Image.composite(shadow, Image.new('L', (W, W), 0), disk_mask)
    img = Image.composite(Image.new('RGBA', (W, W), (40, 30, 50, 255)), img,
                          shadow.point(lambda v: v * 0.55))
    draw = ImageDraw.Draw(img)
    scene.render(draw)
    img = img.resize((SIZE, SIZE), Image.LANCZOS)
    img.save(PACKS / folder / 'preview.png', optimize=True)
    print('drew', folder)


ICONS = {
    'Freesound-StavClicky': dict(draw=keyboard, disk='#bfe0f2', case='#2b3550', keys='#f2f4f7',
                                 accent='#3d7fd9', cols=15, rows=5, row_layout=standard_rows),
    'Freesound-StavTactile': dict(draw=keyboard, disk='#f6d2b8', case='#6b4a36', keys='#f1e6d2',
                                  accent='#9a6a48', cols=15, rows=5, row_layout=standard_rows),
    'Freesound-UnicompBucklingSpring': dict(draw=keyboard, disk='#cfd8cf', case='#24262b', keys='#b9bcc2',
                                            accent='#6e737c', cols=18, rows=5, row_layout=standard_rows,
                                            case_h=20, key_h=17, inset=3.4),
    'Freesound-WhiteFoxHakoViolet': dict(draw=keyboard, disk='#f4c9da', case='#f4f2f6', keys='#cdb9ea',
                                         accent='#7c5bb8', cols=15, rows=5, row_layout=standard_rows,
                                         case_h=12, key_h=10, accent_space=True),
    'Freesound-MacBookPro2018': dict(draw=laptop, disk='#c8d3e6', case='#c7cbd2', keys='#22252b',
                                     screen='#4f6fa8'),
    'Freesound-BrotherTypewriter': dict(draw=typewriter, disk='#bcd6f0', body='#9fb7cc', trim='#2f3640',
                                        key='#f4f4f0', rim='#3b4048'),
    'Freesound-LeipzigTypewriter': dict(draw=typewriter, disk='#cdebd9', body='#2f5a46', trim='#1d1f22',
                                        key='#efe9da', rim='#b8a26a'),
    'Freesound-OfficeTypewriter': dict(draw=typewriter, disk='#f1e2b3', body='#1f1d1c', trim='#3a3633',
                                       key='#f3ecd8', rim='#c9a24e'),
    'Freesound-KailhBoxJade': dict(draw=keyboard, disk='#c4ecdf', case='#1f2a2a', keys='#e8efe9',
                                   accent='#2aa189', cols=15, rows=5, row_layout=standard_rows),
    'Freesound-GateronBabyKangaroo': dict(draw=keyboard, disk='#ffe2c2', case='#3a3f47', keys='#f4f1ea',
                                          accent='#e2763c', cols=16, rows=5, row_layout=standard_rows,
                                          case_h=10, key_h=8, inset=2.2),
    'Freesound-LogitechK811': dict(draw=keyboard, disk='#d9dde3', case='#a9afb8', keys='#2a2d33',
                                   accent='#2a2d33', cols=15, rows=5, row_layout=standard_rows,
                                   case_h=6, key_h=3.5, inset=1.2),
    'Freesound-TechnicsGatYellow': dict(draw=keyboard, disk='#f6e8a6', case='#d9cfb4', keys='#ece5d2',
                                        accent='#9f9784', cols=18, rows=5, row_layout=standard_rows,
                                        case_h=20, key_h=16, inset=3.2),
    'Freesound-IBMElectric85': dict(draw=typewriter, disk='#f6cfc9', body='#a33a32', trim='#20242c',
                                    key='#ece9df', rim='#5a6474'),
    'Freesound-KeychronK7Pro': dict(draw=keyboard, disk='#dfe6ee', case='#2b2e33', keys='#3b3f46',
                                    accent='#e05b4f', cols=15, rows=5, row_layout=standard_rows,
                                    case_h=8, key_h=5, inset=1.6),
    'Freesound-Ikki68WSBrown': dict(draw=keyboard, disk='#d4e9f7', case='#f1f1f4', keys='#2f3542',
                                    accent='#7aa6c2', cols=15, rows=5, row_layout=standard_rows,
                                    accent_space=True),
    'Freesound-GloriousPanda': dict(draw=keyboard, disk='#f6dfe7', case='#101114', keys='#f4f4f4',
                                    accent='#1c1d21', cols=15, rows=5, row_layout=standard_rows),
}


if __name__ == '__main__':
    force = '--force' in sys.argv
    for folder, spec in ICONS.items():
        fields = preview_fields(PACKS / folder)
        if 'previewBackground' in fields or 'previewAccent' in fields:
            print('skipped', folder, '(managed by tools/pack_art/render.py)')
            continue
        if force or not (PACKS / folder / 'preview.png').exists():
            render(folder, spec)
