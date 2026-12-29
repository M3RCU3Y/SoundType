"""Render original miniatures with Blender 5.3. See docs/PACK_ARTWORK.md."""

import argparse
import json
import re
import sys
from math import cos, radians, sin
from pathlib import Path

import bpy
from mathutils import Quaternion, Vector

HERE = Path(__file__).resolve().parent
ROOT = HERE.parents[1]
PACKS = ROOT / "assets" / "packs"
sys.path.insert(0, str(HERE))

from geometry import paint, rgba
from keyboards import KEYBOARDS, make_keyboard
from keycaps import KEYCAPS, make_keycaps
from switches import SWITCHES, make_switch
from typewriters import TYPEWRITERS, make_typewriter


def catalog():
    """Do not silently replace an illustration when adding a second model."""
    models = {}
    for build, group in [(make_switch, SWITCHES), (make_keyboard, KEYBOARDS),
                         (make_typewriter, TYPEWRITERS), (make_keycaps, KEYCAPS)]:
        for name, spec in group.items():
            if name in models:
                raise ValueError(f"Multiple models for {name}")
            models[name] = (build, spec)
    return models


def load_palette(models):
    """Share the color pair that SoundType uses in the UI."""
    palette = {}
    for path in sorted(PACKS.glob("*/pack.json")):
        pack = json.loads(path.read_text(encoding="utf-8-sig"))
        if "hidden" in pack.get("tags", []):
            continue
        if pack.get("previewImage") != "preview.png":
            raise ValueError(f"Expected preview.png in {path}")
        colors = {}
        for name, key in [("base", "previewBackground"), ("rim", "previewAccent")]:
            value = pack.get(key)
            if not isinstance(value, str) or not re.fullmatch(r"#[0-9a-fA-F]{6}", value):
                raise ValueError(f"Missing or invalid {key} in {path}")
            colors[name] = value
        palette[path.parent.name] = colors
    missing = palette.keys() - models.keys()
    extra = models.keys() - palette.keys()
    if missing or extra:
        raise ValueError(f"Missing illustrations: {sorted(missing)}. Unused models: {sorted(extra)}")
    return palette


def configure_device(backend):
    if backend != 'CPU':
        prefs = bpy.context.preferences.addons['cycles'].preferences
        prefs.compute_device_type = backend
        prefs.refresh_devices()
        for device in prefs.devices:
            device.use = device.type == backend
        if not any(d.use for d in prefs.devices):
            raise RuntimeError(f"{backend} device not found, try --device CPU")


def configure_render(scene, args):
    scene.render.engine = 'CYCLES'
    scene.cycles.device = 'CPU' if args.device == 'CPU' else 'GPU'
    scene.cycles.samples = args.samples
    scene.cycles.max_bounces = 8
    scene.cycles.diffuse_bounces = 2
    scene.cycles.glossy_bounces = 3
    scene.cycles.transmission_bounces = 6
    scene.cycles.use_denoising = True
    scene.cycles.use_adaptive_sampling = True
    scene.cycles.adaptive_threshold = .03
    scene.cycles.caustics_reflective = False
    scene.cycles.caustics_refractive = False
    scene.cycles.sample_clamp_indirect = 3
    scene.render.resolution_x = scene.render.resolution_y = args.size
    scene.render.resolution_percentage = 100
    scene.render.image_settings.file_format = 'PNG'
    scene.render.image_settings.color_mode = 'RGBA'
    scene.render.image_settings.compression = 80
    scene.render.film_transparent = True
    scene.view_settings.view_transform = 'Khronos PBR Neutral'
    scene.view_settings.exposure = -.1
    scene.world = bpy.data.worlds.new("Midnight")
    scene.world.color = (.11, .14, .20)


def bounce_card(tint):
    """Colored undersides without a baked-in background or shadow."""
    bpy.ops.mesh.primitive_plane_add(size=120, location=(0, 0, -.04))
    floor = bpy.context.object
    floor.data.materials.append(paint(tint, .94, 0, 0))
    floor.visible_camera = False


def lamp(name, location, energy, size, color, ratio=1):
    data = bpy.data.lights.new(name, 'AREA')
    data.shape = 'RECTANGLE'
    data.energy = energy
    data.color = rgba(color)[:3]
    data.size = size
    data.size_y = size * ratio
    obj = bpy.data.objects.new(name, data)
    obj.location = location
    obj.rotation_euler = (Vector((0, 0, 1)) - obj.location).to_track_quat('-Z', 'Y').to_euler()
    bpy.context.scene.collection.objects.link(obj)


def stage(scene, yaw, pitch, roll, backdrop_color, rim, coverage=.895):
    """Frame just the artwork, excluding the ground and light cards."""
    a, e = radians(yaw), radians(pitch)
    direction = Vector((sin(a) * cos(e), -cos(a) * cos(e), sin(e)))
    q = (-direction).to_track_quat('-Z', 'Y') @ Quaternion((0, 0, 1), radians(roll))
    bpy.context.view_layer.update()
    points = []
    for obj in scene.objects:
        matrix = q.inverted().to_matrix().to_4x4() @ obj.matrix_world
        if obj.type == 'MESH':
            points.extend(matrix @ vert.co for vert in obj.data.vertices)
        else:
            points.extend(matrix @ Vector(corner) for corner in obj.bound_box)
    xs, ys = [p.x for p in points], [p.y for p in points]
    center = Vector(((min(xs) + max(xs)) / 2, (min(ys) + max(ys)) / 2, 24))
    data = bpy.data.cameras.new("Pack")
    data.type = 'ORTHO'
    data.ortho_scale = max(max(xs) - min(xs), max(ys) - min(ys)) / coverage
    cam = bpy.data.objects.new("Pack", data)
    scene.collection.objects.link(cam)
    cam.rotation_euler = q.to_euler()
    cam.location = q @ center
    scene.camera = cam
    bounce_card(backdrop_color)
    lamp("Silk", (-3.3, -4.5, 7.6), 820, 4.7, "FFF6EA", .82)
    lamp("Fill", (4, -3.4, 4.2), 240, 3, "DDEAFF", .75)
    lamp("Crown", (.9, 4, 5.6), 1050, 4.8, rim, .34)
    lamp("Strip", (-5, .4, 3.5), 350, 2.9, "A4CDFF", .19)


def render_one(name, model, colors, args):
    build, spec = model
    view, *parts = spec
    paint.cache_clear()
    scene = bpy.context.scene
    bpy.data.batch_remove(ids=list(scene.objects))
    bpy.data.orphans_purge(do_recursive=True)
    configure_render(scene, args)
    build(*parts)
    stage(scene, *view, colors["base"][1:], colors["rim"][1:])
    path = (PACKS / name / "preview.png"
            if args.install else args.out / f"{name}.png")
    scene.render.filepath = str(path.resolve())
    bpy.ops.render.render(write_still=True)


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--out", type=Path, default=ROOT / "artifacts/pack-art/render")
    parser.add_argument("--device", choices=["CPU", "OPTIX", "CUDA", "METAL"], default="CPU")
    parser.add_argument("--size", type=int, default=512)
    parser.add_argument("--samples", type=int, default=32)
    parser.add_argument("--palette", type=Path, help="Write all manifest swatches as a JSON object.")
    parser.add_argument("--check", action="store_true", help="Validate the catalog without rendering.")
    parser.add_argument("--install", action="store_true", help="Replace the selected pack previews.")
    parser.add_argument("packs", nargs="*", help="Pack folder names. Default: all models.")
    args = parser.parse_args(sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else [])
    if not bpy.app.background:
        parser.error("Run this script from Blender's --background mode.")
    if args.install and (args.size != 512 or args.samples < 32):
        parser.error("--install requires --size 512 and at least 32 samples")
    if args.size < 4 or args.samples < 1:
        parser.error("Use a positive sample count and a size of at least 4 pixels.")
    models = catalog()
    palette = load_palette(models)
    names = args.packs or sorted(models)
    for name in names:
        if name not in models:
            parser.error(f"unknown model {name}")
    if args.palette:
        args.palette.parent.mkdir(exist_ok=True, parents=True)
        args.palette.write_text(json.dumps(palette, indent=2) + "\n", encoding="utf-8")
    if args.check:
        print(f"Checked {len(models)} models and matching manifest colors.")
        return
    if not args.install:
        args.out.mkdir(exist_ok=True, parents=True)
    bpy.ops.wm.read_factory_settings(use_empty=True)
    configure_device(args.device)
    for index, name in enumerate(names, 1):
        print(f"Rendering {index}/{len(names)}: {name}", flush=True)
        render_one(name, models[name], palette[name], args)


if __name__ == "__main__":
    main()
