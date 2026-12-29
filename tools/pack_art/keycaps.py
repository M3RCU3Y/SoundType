"""Sculpted key clusters. Each signature key has an original raised inlay."""

from math import cos, pi, sin, tau

from geometry import box, disc, loft, paint, prism, rgba, ring, wire


# Camera angles / chassis / neighboring caps / hero / inlay / motif.
KEYCAPS = {
    "Freesound-StavClicky":    ((30, 51, 5), "153D7A", "97DFFF", "1F64ED", "ECFEFF", "click"),
    "Freesound-StavTactile":   ((-20, 43, -10), "552920", "B86E4F", "631F1B", "FFE59C", "touch"),
    "KSP-OperaGX":             ((-24, 56, -7), "290F2B", "2F1B37", "D00749", "FFEFEF", "fast"),
    "SoundType-HearthDesktop": ((24, 47, 9), "974531", "FFDBA5", "EE4A2E", "FFF5CB", "heart"),
    "SoundType-MidnightMarble":((-34, 49, 5), "233573", "DBDDF6", "152465", "FFCB67", "moon"),
    "SoundType-VioletSpark":   ((24, 46, -9), "7516B5", "A13DF9", "FB356F", "FFF5BD", "spark"),
    "SoundType-WillowAir":     ((-31, 57, -8), "235A45", "477657", "EBF6AC", "11402B", "willow"),
}


def marble(base):
    """Fine warm mineral veins, with a broader cool blue variation."""
    mat = paint(base, .22, .02, .43)
    nodes, links = mat.node_tree.nodes, mat.node_tree.links
    # World coordinates keep the veins continuous across adjacent keys.
    surface = nodes.new("ShaderNodeNewGeometry")
    noise = nodes.new("ShaderNodeTexNoise")
    noise.inputs["Scale"].default_value = 1.83
    noise.inputs["Detail"].default_value = 4
    noise.inputs["Roughness"].default_value = .52
    noise.inputs["Distortion"].default_value = .44
    links.new(surface.outputs["Position"], noise.inputs["Vector"])
    ramp = nodes.new("ShaderNodeValToRGB")
    ramp.color_ramp.elements[0].color = rgba("8C96DE")
    ramp.color_ramp.elements[1].color = rgba("EFE5DE")
    for stop, tone in [(.37, "BCC5F1"), (.459, "EEF3FF"), (.482, "AC8064"),
                       (.492, "EBDCCB"), (.59, "D7DBF6")]:
        ramp.color_ramp.elements.new(stop).color = rgba(tone)
    links.new(noise.outputs["Fac"], ramp.inputs["Fac"])
    links.new(ramp.outputs["Color"], nodes.get("Principled BSDF").inputs["Base Color"])
    return mat


def inset(motif, z, color):
    mat = paint(color, .29, .29 if motif in {"touch", "moon"} else .03,
                .33, glow=.56 if motif in {"click", "fast", "spark"} else .03)
    if motif == "willow":
        # A matte leaf keeps its dark silhouette under the pale green light.
        mat = paint(color, .52, 0, 0)
        mat.node_tree.nodes.get("Principled BSDF").inputs["Specular IOR Level"].default_value = .035

    def stroke(points, r=.038, smooth=True):
        wire([(x, y, z + r * .31) for x, y in points], r, mat, smooth)

    def badge(points):
        area = sum(x * yy - y * xx for (x, y), (xx, yy) in
                   zip(points, points[1:] + points[:1]))
        prism(points if area > 0 else list(reversed(points)), z - .021, .077, mat, .014)

    if motif == "heart":
        points = []
        for i in range(60):
            t = tau * i / 60
            points.append((.582 * sin(t) ** 3, .034 * (13 * cos(t) - 5 * cos(2 * t)
                          - 2 * cos(3 * t) - cos(4 * t)) + .068))
        badge(points)
    elif motif == "spark":
        badge([(.029, .657), (-.453, -.096), (-.068, -.096), (-.217, -.709),
               (.508, .198), (.103, .198), (.404, .657)])
    elif motif == "willow":
        # Tapered leaf with a separate, shallow raised vein.
        badge([(-.398, -.303), (-.479, -.137), (-.437, .138), (-.262, .348),
               (-.026, .44), (.313, .481), (.553, .614), (.514, .213),
               (.399, -.185), (.187, -.35), (-.081, -.419), (-.351, -.359)])
        stroke([(-.543, -.589), (-.409, -.359), (-.267, -.204)], .049)
        wire([(-.378, -.414, z + .052), (-.081, -.081, z + .068),
              (.309, .348, z + .052)], .038, "DBEB96", True)
    elif motif == "moon":
        outer = [(.576 * cos(t), .576 * sin(t)) for t in
                 (.454 * pi + i * 1.54 * pi / 52 for i in range(53))]
        inner = []
        for i in range(1, 35):
            t = i / 35
            x = (1 - t) ** 2 * outer[-1][0] - .709 * t * (1 - t) + t ** 2 * outer[0][0]
            y = (1 - t) ** 2 * outer[-1][1] - .691 * t * (1 - t) + t ** 2 * outer[0][1]
            inner.append((x, y))
        badge(outer + inner)
        badge([(.355, .523), (.408, .387), (.552, .326), (.408, .283),
               (.355, .138), (.305, .283), (.154, .326), (.305, .387)])
    elif motif == "fast":
        for x in [-.325, .183]:
            badge([(x - .24, -.47), (x + .009, -.47), (x + .421, 0),
                   (x + .009, .47), (x - .24, .47), (x + .148, 0)])
    elif motif == "touch":
        for i in range(3):
            y = .352 - .313 * i
            stroke([(-.561, y - .069), (-.316, y + .073), (-.018, y + .103),
                    (.318, y - .038), (.55, y - .067)], .068)
    elif motif == "click":
        disc((0, -.097, z + .026), .238, .069, mat, .019)
        for i in range(5):
            a = i * pi / 4
            stroke([(.394 * cos(a), -.097 + .394 * sin(a)),
                    (.648 * cos(a), -.097 + .648 * sin(a))], .056, False)


def key(x, y, z, width, depth, height, color, thin):
    tilt = .054 if thin else .109
    r = .145
    profile = [ring(width, depth, r, 0),
               ring(width - tilt, depth - tilt, r, height * .76),
               ring(width - tilt * 1.68, depth - tilt * 1.68, r, height)]
    loft((x, y, z), profile, color, .048)


def make_keycaps(shell, other, hero, inlay, motif):
    thin = motif in {"willow", "fast"}
    glow = motif in {"fast", "spark"}
    metal = paint(shell, .26, .27, .25)
    dark = paint("181824", .39, .14)
    line = paint(inlay if not glow else hero, .29, .24, glow=.75 if glow else 0)
    crown = paint(hero, .31, .054, .114, glow=.19 if glow else 0)
    crown.node_tree.nodes.get("Principled BSDF").inputs["Specular IOR Level"].default_value = .16
    neighbor = (marble(other) if motif == "moon"
                else paint(other, .293, .014, .234, .55 if motif == "spark" else 0))
    seat = .26 if thin else .46
    regular = .216 if thin else .56
    lift = .388 if thin else .75
    radius = .374 if motif in {"willow", "heart", "touch"} else .197
    box((0, 0, seat / 2), (4, 4, seat), metal, .067, radius)
    box((0, 0, seat * .68), (4.021, 4.021, .058), line, .023, radius)
    box((0, 0, seat + .012), (3.877, 3.877, .065), dark, .023, radius * .65)
    for row in [-1, 0, 1]:
        for col in [-1, 0, 1]:
            if row == col == 0:
                continue
            w = .87 if col else 1.809
            d = .87 if row else 1.809
            x, y = col * 1.417, row * 1.417
            if glow:
                box((x, y, seat + .067), (w, d, .073), line, .028, .12)
            key(x, y, seat + .078, w, d, regular, neighbor, thin)
    box((0, 0, seat + .112), (1.853, 1.853, .244), line, .064, .215)
    key(0, 0, seat + .156, 1.864, 1.864, lift, crown, thin)
    inset(motif, seat + .156 + lift, inlay)
