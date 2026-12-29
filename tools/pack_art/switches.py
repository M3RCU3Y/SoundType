"""Mechanical switch studies with variant-specific housings, stems and contacts."""

from math import cos, sin, tau

from geometry import box, disc, frame, paint, prism, switch_gear, wire


# Camera yaw, elevation, roll / foot / hood / stem / style / stem height.
SWITCHES = {
    "KSP-Alpaca":                  ((-31, 37, -7), "553C59", "B3889D", "FF80A6", "saddle", .68),
    "KSP-GateronBlackInk":         ((34, 33, 4), "243041", "B7C3D2", "1B202A", "ink", .76),
    "KSP-GateronRedInk":           ((-41, 32, 8), "60162D", "FC6579", "FA1534", "ink", .78),
    "KSP-HolyPanda":               ((26, 38, -9), "E2DDD2", "FFEFDC", "FA6937", "panda", .69),
    "KSP-LogitechG915Brown":       ((-22, 48, 10), "262833", "F0F4F9", "BE6F37", "choc", .33),
    "KSP-MXBlack":                 ((-33, 39, 4), "21212E", "2B2C3B", "141621", "cherry", .69),
    "KSP-MXBlue":                  ((30, 34, -4), "182034", "DBE9FA", "045AF5", "clear", .76),
    "KSP-MXBrown":                 ((36, 45, 9), "3B2930", "352F36", "BE682D", "cherry", .73),
    "KSP-NKCream":                 ((-42, 31, -6), "E8C7A0", "FFEFCA", "FFF0CE", "solid", .82),
    "Mechvibes-CreamFullTravel":   ((22, 38, -10), "FFF1DB", "F8DFB6", "FFF5E1", "travel", .87),
    "Mechvibes-TurquoiseFullTravel": ((-35, 37, 7), "119F9D", "BEFFF6", "15E6CF", "travel", .72),
    "Freesound-KailhBoxJade":      ((-29, 43, -4), "CAE2D6", "DEFFF6", "16D16E", "box", .59),
    "Freesound-AppleALPSOrange":   ((23, 40, -4), "262836", "32313A", "FF7928", "alps", .68),
    "Freesound-GloriousPanda":     ((-33, 33, -9), "22222F", "FFFEFB", "FF8E19", "panda", .63),
    "Freesound-GateronBabyKangaroo": ((35, 31, 7), "20BEA9", "D9F7EF", "13937D", "double", .67),
}


def spring(r, h, base, mat):
    wire([(r * cos(t * tau * 6.5), r * sin(t * tau * 6.5), base + h * t)
          for t in (i / 195 for i in range(196))], .068, mat)


def make_stem(style, color, height, z):
    top = z + height
    stem = paint(color, .26, .02)
    box((0, 0, z - .18), (1.39, 1.39, .38), stem, .07, .095)
    if style == "alps":
        box((0, 0, z + height / 2), (1.34, .83, height), stem, .048, .08)
        for y in [-.3, .3]:
            box((0, y, top), (1.14, .105, .065), stem, .02)
        return
    if style == "choc":
        frame((0, 0, z + height / 2), (1.72, 1.22, height), (1.21, .72), stem, .035)
        box((0, 0, top - .14), (.55, 1.01, .28), stem)
        return
    width = .184 if style == "box" else .205
    span = .55 if style == "box" else .705
    shape = [(-width, -span), (width, -span), (width, -width), (span, -width),
             (span, width), (width, width), (width, span), (-width, span),
             (-width, width), (-span, width), (-span, -width), (-width, -width)]
    prism(shape, z - .016, height + .016, stem, .038)
    if style == "box":
        frame((0, 0, top - height / 2), (1.4, 1.4, height),
              (1.11, 1.11), stem, .025, .24)
    if style in {"travel", "double", "ink"}:
        for y in (-.585, .585):
            box((0, y, z + .08), (1.13, .14, .15), stem, .035)


def make_switch(foot_color, hood_color, stem_color, style, height):
    gold, chrome, ink = switch_gear()
    low = style == "choc"
    alps = style == "alps"
    deep = style == "travel"
    transparent = style in {"ink", "clear", "box", "double", "choc", "travel"}
    foot = paint(foot_color, .25, .04)
    hood = paint(hood_color, .135 if transparent else .245, .02, .37,
                 .81 if transparent else 0)
    stem = paint(stem_color, .25)
    width = 3.38 if low or alps else 3.1
    depth = 2.62 if low else 3.04
    base = .67 if transparent and not low else .47
    bottom = .36 if low else .65
    seam = base + bottom
    lid_height = .46 if low else (1.27 if deep else .98)
    lid = seam + lid_height
    hole = 1.87 if low else 1.65
    taper = .09 if alps or low else .31
    # Gull-wing terminals and central post.
    for x, y in [(-1.01, -1.14), (1.11, -1.16)]:
        box((x, y, base / 2), (.23, .115, base + .04), gold)
    disc((0, 0, .37), .37, .61, foot)
    for x in (-1.07, 1.07):
        disc((x, .58, .315), .118, .36, foot, .037)
    box((0, 0, base + bottom / 2), (width - .21, depth - .17, bottom),
        foot, .076, .14, -.08)
    box((0, 0, seam - .023), (width + .12, depth + .12, .16), foot, .04, .09)
    box((0, 0, seam + .065), (width, depth, .073), ink, .017, .07)
    # Contact leaf, spring, and actuator remain visible through the acrylic parts.
    spring(.635, lid_height * .79, seam + .14, gold)
    box((0, .8, seam + .33), (1.26, .11, .59), gold, .02)
    for x in (-.84, .84):
        box((x, -.28, seam + .38), (.09, .79, .52), gold, .028)
    if style == "double":
        spring(.44, lid_height * .68, seam + .16, chrome)
    # Broaden the saddle and contrast the short Cherry tooling.
    if style == 'saddle':
        taper = .17
    shell = (width - .04, depth - .04, lid_height - .09)
    frame((0, 0, seam + .09 + shell[2] / 2), shell, (hole, 1.65), hood,
          .046, .105, taper)
    if style in {'panda', 'solid', 'double'}:
        for x in (-1, 1):
            for y in (-1, 1):
                box((x * .952, y * .96, lid + .03), (.44, .42, .18), foot, .038, .08)
    frame((0, 0, lid + .025), (hole + .31, 1.96, .134), (hole, 1.65),
          hood if style != "saddle" else foot, .033, .09)
    # Locking ears, reinforcing ribs and snap-fit catches.
    for sign in (-1, 1):
        edge = sign * depth / 2
        for side in (-1, 1):
            x = side * (width * .5 - .42)
            box((x, edge - sign * .115, seam + lid_height * .36),
                (.163, .235, lid_height * .52), hood, .025, .029)
            box((x, edge - sign * .033, seam - .16),
                (.29, .19, .25), foot, .035)
        # Inset front LED slot and a tiny switch rail.
        accent = stem if style in {"saddle", "double", "clear", "panda"} else ink
        box((0, edge - sign * .035, seam + .22), (1.14, .133, .247), accent, .04)
        box((0, edge - sign * .082, seam - .25), (.78, .20, .24), foot, .034)
        x = sign * (width / 2 - .04)
        box((x, 0, seam - .047), (.21, 1.23, .4), foot, .045)
        box((x + sign * .056, 0, seam + .188), (.16, 1.07, .27), hood, .035)
        if style in {'travel', 'ink', 'double', 'saddle'}:
            bar = foot if style == 'saddle' else hood
            for dx in (-1.16, 1.16):
                box((dx, sign * (depth / 2 - .18), seam + lid_height / 2),
                    (.17, .22, lid_height * .78), bar, .033, .055, rot=(sign * 13, 0, 0))
        if style in {'panda', 'cherry'}:
            box((x - .11 * sign, .11, seam + .37), (.32, 1.39, .15),
                foot if style == 'panda' else ink, .018)
        if not low:
            for y in (-.86, .86):
                box((x - sign * .14, y, seam + .42), (.23, .22, .61), hood, .035)
        # Long inspection windows on top of Cherry, Alps and ink housings.
        if style in {"ink", "cherry", "clear", "alps", "solid"}:
            y = sign * (depth * .5 - taper - .18)
            box((0, y, lid + .002), (1.24, .127, .038), ink, .014, .038)
        if alps:
            for y in (-.62, .62):
                box((sign * 1.26, y, lid), (.33, .42, .06), ink)
        if low:
            box((sign * 1.4, 0, lid - .045), (.22, 1.76, .143), chrome)
    make_stem(style, stem_color, height, lid + .025)
