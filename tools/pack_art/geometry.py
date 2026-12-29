"""Small, shared Blender modelling vocabulary for the SoundType miniature set."""

from functools import lru_cache
from math import cos, radians, sin, tau

import bpy


def rgba(color):
    """Swatches are specified in sRGB. Blender shader inputs are linear."""
    def linear(value):
        s = value / 255
        return s / 12.92 if s < 0.04045 else ((s + 0.055) / 1.055) ** 2.4

    return tuple(linear(v) for v in bytes.fromhex(color)) + (1,)


@lru_cache(maxsize=None)
def paint(color, rough=.32, metal=0, coat=.18, transmission=0, glow=0):
    material = bpy.data.materials.new(color)
    shader = material.node_tree.nodes.get("Principled BSDF")
    settings = {
        "Base Color": rgba(color),
        "Roughness": rough,
        "Metallic": metal,
        "Coat Weight": coat,
        "Coat Roughness": .15,
        "Transmission Weight": transmission,
        "IOR": 1.46,
        "Emission Color": rgba(color),
        "Emission Strength": glow,
    }
    for name, value in settings.items():
        shader.inputs[name].default_value = value
    if transmission:
        # Acrylic at thumbnail scale needs clear sightlines into the spring and
        # contact assembly. Preserve Fresnel reflections on the bevels.
        tree = material.node_tree
        glass = tree.nodes.new("ShaderNodeBsdfTransparent")
        glass.inputs[0].default_value = rgba(color)
        fresnel = tree.nodes.new("ShaderNodeFresnel")
        fresnel.inputs["IOR"].default_value = 1.62
        opacity = tree.nodes.new("ShaderNodeMath")
        opacity.operation = 'MULTIPLY_ADD'
        opacity.inputs[1].default_value = .84
        opacity.inputs[2].default_value = .16
        tree.links.new(fresnel.outputs[0], opacity.inputs[0])
        mix = tree.nodes.new("ShaderNodeMixShader")
        tree.links.new(opacity.outputs[0], mix.inputs[0])
        tree.links.new(glass.outputs[0], mix.inputs[1])
        tree.links.new(shader.outputs[0], mix.inputs[2])
        output = tree.nodes.get("Material Output")
        tree.links.new(mix.outputs[0], output.inputs["Surface"])
    return material


def finish(obj, pos, mat, rot):
    bpy.context.scene.collection.objects.link(obj)
    obj.location = pos
    obj.rotation_euler = tuple(map(radians, rot))
    obj.data.materials.append(paint(mat) if isinstance(mat, str) else mat)
    return obj


def shape(pos, verts, faces, mat, bevel=0, rot=(0, 0, 0), name="part"):
    mesh = bpy.data.meshes.new(name)
    mesh.from_pydata(verts, [], faces)
    mesh.update()
    obj = bpy.data.objects.new(name, mesh)
    for p in mesh.polygons:
        p.use_smooth = True
    if bevel:
        edge = obj.modifiers.new("Fillet", "BEVEL")
        edge.width = bevel
        edge.segments = 4
        edge.limit_method = 'ANGLE'
        edge.angle_limit = radians(24)
        edge.harden_normals = True
    if bevel or name != "sheet":
        normal = obj.modifiers.new("Polished faces", "WEIGHTED_NORMAL")
        normal.keep_sharp = True
        normal.weight = 50
    return finish(obj, pos, mat, rot)


def ring(w, d, radius, z, segments=5):
    if radius == 0:
        return [(-w / 2, -d / 2, z), (w / 2, -d / 2, z),
                (w / 2, d / 2, z), (-w / 2, d / 2, z)]
    r = min(radius, w * .49, d * .49)
    result = []
    for corner, (sx, sy) in enumerate(((1, -1), (1, 1), (-1, 1), (-1, -1))):
        x, y = sx * (w / 2 - r), sy * (d / 2 - r)
        for i in range(segments + 1):
            a = (corner - 1 + i / segments) * tau / 4
            result.append((x + r * cos(a), y + r * sin(a), z))
    return result


def loft(pos, rings, mat, bevel=0, rot=(0, 0, 0), closed=False):
    """Join consistent CCW rings. A closed loop leaves a real aperture."""
    n, count = len(rings[0]), len(rings)
    faces = []
    if not closed:
        faces += [tuple(reversed(range(n))), tuple(range(n * (count - 1), n * count))]
    for i in range(count if closed else count - 1):
        lower = i * n
        upper = ((i + 1) % count) * n
        for j in range(n):
            k = (j + 1) % n
            faces.append((lower + j, lower + k, upper + k, upper + j))
    return shape(pos, [v for row in rings for v in row], faces, mat, bevel, rot)


def box(pos, size, mat, bevel=.025, radius=0, taper=0, rot=(0, 0, 0)):
    w, d, h = size
    lower = ring(w, d, radius, -h / 2)
    upper = ring(w - 2 * taper, d - 2 * taper, radius, h / 2)
    return loft(pos, [lower, upper], mat, bevel, rot)


def frame(pos, size, hole, mat, bevel=.018, radius=.06, taper=0, rot=(0, 0, 0)):
    w, d, h = size
    iw, id_ = hole
    rings = [ring(w, d, radius, -h / 2),
             ring(w - 2 * taper, d - 2 * taper, radius, h / 2),
             ring(iw, id_, radius * .6, h / 2),
             ring(iw, id_, radius * .6, -h / 2)]
    return loft(pos, rings, mat, bevel, rot, closed=True)


def disc(pos, r, h, mat, bevel=.01, axis="z", n=32):
    rot = {"x": (0, 90, 0), "y": (-90, 0, 0), "z": (0, 0, 0)}[axis]
    points = [(r * cos(i * tau / n), r * sin(i * tau / n)) for i in range(n)]
    rows = [[(x, y, z) for x, y in points] for z in (-h / 2, h / 2)]
    return loft(pos, rows, mat, bevel, rot)


def wire(points, radius, mat, smooth=False):
    data = bpy.data.curves.new("Bend", 'CURVE')
    data.dimensions = '3D'
    data.bevel_depth = radius
    data.bevel_resolution = 3
    data.resolution_u = 10
    data.use_fill_caps = True
    curve = data.splines.new("BEZIER" if smooth else "POLY")
    if smooth:
        curve.bezier_points.add(len(points) - 1)
        for point, vertex in zip(curve.bezier_points, points):
            point.co = vertex
            point.handle_left_type = point.handle_right_type = 'AUTO'
    else:
        curve.points.add(len(points) - 1)
        for point, vertex in zip(curve.points, points):
            point.co = (*vertex, 1.0)
    return finish(bpy.data.objects.new("Wire", data), (0, 0, 0), mat, (0, 0, 0))


def prism(outline, z, height, mat, bevel=.015):
    """An extruded CCW outline, such as an MX stem."""
    rows = [[(x, y, at) for x, y in outline] for at in (z, z + height)]
    return loft((0, 0, 0), rows, mat, bevel)


def switch_gear():
    return (paint("E9B655", .205, .86, .28), paint("CBD9E8", .21, .93),
            paint("141A27", .38, .1))
