"""Miniature manual, portable and electric typewriters for SoundType."""

from math import cos, pi, sin

from geometry import box, disc, frame, paint, shape, switch_gear, wire


# Camera angles / enamel / trim / keys / chassis family / paper height.
TYPEWRITERS = {
    "BigSoundBank-HermesPrecisa305": ((25, 34, 3), "89D5A3", "467E6A", "FFF1D4", "portable", .83),
    "Chosic-TypewriterDesk":        ((-31, 30, -8), "F3DAC0", "943022", "302022", "round", 1.17),
    "Freesound-BrotherTypewriter":  ((-29, 31, 4), "69ABEA", "273B63", "F3FDFF", "portable", .38),
    "Freesound-CloseVintage":       ((32, 43, 7), "971C39", "441124", "FFE9BF", "round", .56),
    "Freesound-Gate13Actions":       ((-43, 33, -8), "425064", "E2C7AB", "20232F", "classic", 1.3),
    "Freesound-IBMElectric85":       ((28, 38, -4), "D6323C", "551A25", "F4E2BD", "electric", .83),
    "Freesound-LeipzigTypewriter":   ((18, 28, 5), "144C3B", "0D231C", "FCEACB", "open", .85),
    "Freesound-OfficeTypewriter":    ((-24, 34, 8), "37232C", "723428", "EED09F", "classic", .88),
    "Freesound-OlivettiCollege":     ((35, 31, -4), "FF5118", "762410", "FFF2E4", "portable", 1.07),
    "Freesound-RoyalQuietDeLuxe":    ((-23, 39, -4), "60D0B6", "185C5C", "13303E", "round", .84),
    "Freesound-SmithCorona":         ((29, 32, 8), "FFDEAB", "218592", "17474E", "two-tone", .76),
    "Freesound-WW2Typewriter":       ((-29, 24, -5), "161C27", "242D22", "FFF3D2", "open", 1.2),
    "OpenGameArt-OrbitTypewriter":   ((-35, 37, 6), "CA5744", "76373D", "FCE4C7", "two-tone", .5),
    "SoundType-Linen":               ((-25, 32, -9), "F9E7C8", "189A9C", "236069", "electric", 1.04),
    "SoundType-NightPress":          ((21, 31, -5), "1D2871", "101839", "FFDC91", "classic", 1.18),
}


def paper(z, amount, sheet):
    # A single curved blank sheet wraps forward over the platen.
    edge = [(.66, z - .09), (.65, z), (.68, z + .12), (.79, z + .22),
            (1, z + .28), (1.092, z + .49), (1.16, z + .42 + amount * .58),
            (1.22, z + .32 + amount)]
    verts = [(x, y, h) for y, h in edge for x in (-1.13, 1.13)]
    faces = [(i, i + 1, i + 3, i + 2) for i in range(0, len(verts) - 2, 2)]
    page = shape((0, 0, 0), verts, faces, sheet, name="sheet")
    solid = page.modifiers.new("Stationery", "SOLIDIFY")
    solid.thickness = .029


def carriage(z, amount, case, trim, metal, ink, electric):
    roll_z = z + .33
    box((0, .91, z + .055), (3.87, .81, .2), case, .054, .12)
    box((0, 1.2, z + .29), (3.46, .165, .55), trim, .04, .08, rot=(-8, 0, 0))
    disc((0, .88, roll_z), .222, 3.84, ink, .025, "x", 48)
    paper(roll_z, amount, "FFF3DD")
    disc((0, .622, roll_z + .05), .04, 3.46, metal, .008, "x")
    for side in (-1, 1):
        x = side * 1.67
        box((x, .91, z + .29), (.24, .72, .54), case, .063, .085)
        disc((x, .6, roll_z + .05), .075, .061, metal, .012, "y")
        # Carriage end knobs, hardware and paper tension rollers.
        disc((side * 1.84, .88, roll_z), .18, .34, metal, .02, "x")
        disc((side * 2, .88, roll_z), .265, .19, ink, .033, "x", 48)
        disc((side * 2.104, .88, roll_z), .175, .04, metal, .011, "x")
        disc((side * .83, .622, roll_z + .05), .082, .21, ink, .012, "x")
    if not electric:
        wire([(-1.64, .74, roll_z + .03), (-1.94, .44, roll_z + .24),
              (-2.06, -.24, roll_z + .21), (-1.94, -.52, roll_z + .13)], .049, metal, True)
        box((-1.93, -.53, roll_z + .135), (.37, .14, .115), metal, .044, .056,
            rot=(0, -6, -8))


def basket(z, metal, ink, vintage):
    # Type bars fan out from the ink ribbon towards the semicircular segment.
    disc((0, .36, z + .044), .7, .12, ink, .022, n=48)
    for i in range(-9, 10):
        angle = i * .155
        x, y = sin(angle), cos(angle)
        wire([(.09 * x, .47 - .09 * y, z + .14),
              (.52 * x, .4 - .6 * y, z + .085),
              (.65 * x, .39 - .705 * y, z + .15)], .019, metal)
    wire([(.765 * sin(a), .43 - .865 * cos(a), z + .15)
          for a in (i * pi / 56 for i in range(-26, 27))], .052, ink)
    box((0, .468, z + .223), (1.29, .06, .122), "B21D35", .014)
    for side in (-1, 1):
        box((side * .11, .46, z + .257), (.066, .12, .3), metal, .018)
        if vintage:
            x = side * 1.174
            disc((x, .218, z + .07), .36, .113, ink, .025)
            disc((x, .218, z + .15), .32, .061, metal, .023)
            disc((x, .218, z + .19), .232, .04, ink, .015)
            disc((x, .218, z + .226), .074, .061, metal)


def keys(rows, key_face, trim, metal, black, square, electric):
    box((0, -1.11, .477), (3.24, 1.32, .08), black, .024, .1, rot=(15, 0, 0))
    for row in range(rows):
        count = (9 if square else 8) + (row % 2)
        pitch = .30 if square else .348
        y, z = -1.556 + row * .342, .563 + row * .128
        for column in range(count):
            x = (column - (count - 1) * .5) * pitch
            surface = trim if electric and column in {0, count - 1} else key_face
            if square:
                box((x, y, z), (.284, .291, .347), surface, .026, .056, .026)
            else:
                disc((x, y, z - .081), .047, .33, metal, .012, n=12)
                disc((x, y, z + .072), .155, .111, metal, .019, n=24)
                disc((x, y, z + .136), .13, .037, surface, .013, n=24)
    box((0, -1.864, .419), (2.2, .208, .195), black, .053, .08)
    box((0, -1.877, .5), (2.14, .195, .09), key_face, .031, .071)


def make_typewriter(enamel, stripe, caps, family, sheet_height):
    gold, silver, ink = switch_gear()
    metal = gold if family in {"open", "round", "classic"} else silver
    body = paint(enamel, .24, .08, .32)
    trim = paint(stripe, .275, .15)
    face = paint(caps, .235)
    electric = family == "electric"
    vintage = family in {"classic", "open"}
    portable = family == "portable"
    round_body = family in {"round", "two-tone"}
    square = electric or portable
    radius = .383 if round_body else (.128 if electric or vintage else .223)
    roof = 1.49 if vintage else (1.18 if portable else 1.3)
    base_color = trim if family in {"two-tone", "electric"} else body
    box((0, -.32, .112), (3.36, 3.14, .205), ink, .063, .23)
    box((0, -.32, .289), (3.75, 3.49, .35), base_color, .086, radius)
    box((0, -.36, .336), (3.67, 3.411, .08), metal, .022, radius * .9)
    box((0, .636, .85), (3.7, 1.568, .828), body, .112, radius)
    for side in (-1, 1):
        x = side * 1.68
        box((x, -1.028, .59), (.334, 1.76, .481), base_color, .075, .123, rot=(14, 0, 0))
        if vintage:
            box((x, -.127, .774), (.307, .55, 1.246), body, .068, .091)
            box((x, -.413, .955), (.157, .051, .38), metal, .02)
        if not electric:
            disc((x, -.83, .921), .077, .093, metal)
    keys(4 if electric or vintage else 3, face, trim, metal, ink, square, electric)
    if electric:
        box((0, .408, roof - .021), (3.733, 1.447, .33), body, .078, radius)
        box((0, -.055, roof + .165), (2.811, .25, .074), ink, .03, .067)
        box((0, -.065, roof + .211), (1.35, .105, .033), paint("3EDBD0", glow=.33), .012)
        for x in (-1.56, 1.56):
            box((x, -.011, roof + .225), (.2, .19, .226), trim, .035)
        box((0, -.312, roof - .042), (3.24, .043, .069), trim, .012)
    else:
        box((0, .363, roof - .182), (3.631, 1.691, .37), body, .093, radius)
        frame((0, .218, roof + .033), (3.532, 1.439, .18),
              (3.118 if vintage else 1.786, 1.216), body, .051, radius)
        basket(roof + .004, metal, ink, vintage)
        if not vintage:
            for side in (-1, 1):
                box((side * 1.26, .151, roof + .105), (.889, 1.215, .184), body, .08, .167)
                if round_body:
                    box((side * 1.03, .156, roof + .202), (.044, .829, .029), metal, .009)
        box((0, -.492, roof - .115), (1.12, .061, .113), metal, .021, .028)
        disc((0, -.54, roof - .115), .088, .037, trim, .008, "y")
    carriage(roof + .1, sheet_height, body, trim, metal, ink, electric)
