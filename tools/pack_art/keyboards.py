"""Compact keyboard miniatures. Spacing is exaggerated for small Library rows."""

from math import cos, radians, sin

from geometry import box, disc, paint, wire


# Camera angles / case / alphas / modifiers / accents / layout.
KEYBOARDS = {
    "BigSoundBank-RaspberryPi":         ((-25, 48, -11), "BF1444", "FDEEE3", "FAF4F2", "DF174D", "pi"),
    "Freesound-ApplePro":               ((31, 44, 11), "BCF1FD", "F3FBFF", "CCECFF", "73ACD3", "frost"),
    "Freesound-HHKBTopre":              ((-25, 49, -2), "EBDFCC", "F6E7CF", "766874", "B39786", "hhkb"),
    "Freesound-IBMModelF":              ((26, 55, 13), "DCBA92", "FFE8C6", "A6836A", "79423B", "xt"),
    "Freesound-Ikki68WSBrown":          ((-32, 46, -8), "3F9EB7", "142E4B", "255175", "D3A35B", "aurora"),
    "Freesound-KeychronK7Pro":          ((34, 51, -9), "222534", "35384B", "748295", "FA2930", "low"),
    "Freesound-LeopoldFC660M":          ((-20, 42, -15), "151C35", "EDD9B8", "2D4166", "476DA3", "sixty"),
    "Freesound-LogitechK811":           ((22, 49, 14), "8996AF", "1F2637", "252F47", "5293E4", "slim"),
    "Freesound-MacBookPro2018":         ((-36, 34, -2), "9EABC7", "141D34", "11172A", "719AE5", "laptop"),
    "Freesound-TechnicsGatYellow":      ((36, 42, 4), "473A36", "FFE3AB", "DF9821", "FFBA06", "yellow"),
    "Freesound-UnicompBucklingSpring":  ((-35, 48, -6), "222F46", "B0BDC7", "47556E", "395877", "model_m"),
    "Freesound-WhiteFoxHakoViolet":     ((28, 38, 14), "D9DCF7", "F2E6FF", "B296DE", "7238C3", "violet"),
    "OGACherryKC1000":                  ((-31, 51, -11), "1B1923", "312E36", "44434C", "F06730", "office"),
}


def display(width, y, z, aluminum, dark):
    """Raised display with an inlaid, sweeping multicolor screen saver."""
    angle = radians(-16)
    height = width * .61

    def point(x, front, up):
        return (x, y - front * cos(angle) - up * sin(angle),
                z - front * sin(angle) + up * cos(angle))

    def slab(w, h, d, front, mat, radius):
        box(point(0, front, height / 2), (w, h, d), mat, .026, radius,
            rot=(74, 0, 0))

    slab(width, height, .122, 0, aluminum, .129)
    slab(width - .057, height - .068, .068, .055, dark, .094)
    slab(width - .272, height - .294, .04, .093, paint("16194E", .44, glow=.37), .015)
    # Separate luminous ribbons curve over one another inside the screen.
    for i, color in enumerate(["7632EC", "D363F8", "A261FF", "4D73FE", "37CAF8", "76F9E4"]):
        points = []
        for step in range(31):
            u = step / 30
            x = width * .455 * (2 * u - 1)
            curve = .23 * sin(5.85 * u - .25 + i * .23)
            up = (.36 + i * .051 + curve) * height
            points.append(point(x, .136 + i * .001, up))
        wire(points, .051, paint(color, .57, glow=.81), smooth=True)


def make_keyboard(shell, alpha, mods, accent, layout):
    laptop = layout == "laptop"
    slim = layout in {"slim", "office", "pi", "low", "laptop"}
    full = layout in {"xt", "office", "model_m", "frost"}
    high = layout in {"xt", "model_m", "yellow"}
    acrylic = layout in {"aurora", "frost"}
    case = paint(shell, .18 if acrylic else .291, .11 if not high else 0,
                 .22, .53 if acrylic else 0)
    dark = paint("131C2D", .38, .08)
    light = paint("DBE5F7", .24, .69)
    crown = paint(alpha, .43, .02, .052)
    modifier = paint(mods, .405, .02, .052)
    flash = paint(accent, .27, .27 if layout == "aurora" else .03)
    pitch = .327 if full else .405
    rows = 4 if layout == "hhkb" else 5
    pad = 3.32 if full else 0
    left = 2.32 if layout == "xt" else 0
    arrows = 1.25 if layout in {"sixty", "aurora", "low", "violet"} else 0
    side = .21 if high or acrylic else .152
    top = .436 if high else .19
    extra = .96 if laptop else 0
    width = (10 + pad + left + arrows) * pitch + side * 2
    depth = rows * pitch + top + side + extra
    deck = .195 if slim else (.526 if high else .401)
    key_height = .147 if slim else (.414 if high else .358)
    radius = .118 if layout in {"pi", "slim", "laptop"} else .083
    seat = .057 if slim else .115
    # Underbody, sculpted edge and recessed switch plate.
    bottom = flash if layout == "pi" else (light if acrylic or laptop else dark)
    box((0, 0, seat / 2), (width - .11, depth - .11, seat), bottom, .032, radius, -.021)
    box((0, 0, (deck + seat) / 2), (width, depth, deck - seat), case, .045, radius)
    x0 = -width / 2 + side
    y0 = -depth / 2 + side + extra
    bed = flash if layout == "pi" else dark
    plate = deck + .014
    for start, span in [(0, 2 if left else 0), (left, 10), (left + 10.25, arrows - .25),
                        (left + 10.32, pad - .32)]:
        if span > 0:
            xx = x0 + (start + span / 2) * pitch
            box((xx, y0 + rows * pitch / 2, plate), (span * pitch + .03, rows * pitch + .03, .044),
                bed, .012, .042)

    def key(x, row, color, units=1, tall=1):
        w = pitch * units - .048
        d = pitch * tall - .049
        pos = (x0 + pitch * (x + units / 2), y0 + pitch * (row + tall / 2), plate + key_height / 2)
        box(pos, (w, d, key_height), color, .023 if slim else .032,
            .069 if slim else .041, .009 if slim else .042)

    # Each row spans exactly ten units. The modifiers give the silhouette a
    # recognizable Enter, shift pair, and centered space bar at thumbnail size.
    for row, edges in enumerate([(1.65, 1.65), (1.25, 2.75), (1.55, 1.45),
                                 (1, 2), (1, 1)]):
        if row >= rows:
            break
        if row == 0:
            for x in [0, 1, 2, 7, 8, 9]:
                if layout != "hhkb" or x not in {0, 9}:
                    key(left + x, 0, modifier)
            key(left + 3, 0, flash if layout in {"yellow", "violet"} else crown, 4)
            continue
        leading, trailing = edges
        tinted = layout in {"low", "pi", "yellow", "aurora", "office", "violet"}
        key(left, row, flash if row == rows - 1 else modifier, leading)
        side_tint = flash if tinted and row == 2 else modifier
        key(left + 10 - trailing, row, side_tint, trailing)
        for i in range(round(10 - leading - trailing)):
            key(left + leading + i, row, modifier if row == 4 and full else crown)

    if full:
        for row in range(rows):
            for col in range(3):
                key(left + 10.32 + col, row, modifier if row in {0, rows - 1} else crown)
            if left:
                for col in [0, 1]:
                    key(col, row, modifier if row % 2 == 0 else crown)
    if arrows:
        for row in range(rows):
            if layout == "aurora" and row == rows - 1:
                x = x0 + 10.75 * pitch
                y = y0 + pitch * (row + .5)
                box((x, y, plate + .137), (.343, .343, .235), flash, .036, .06)
                disc((x, y, plate + .263), .087, .022, dark)
            elif layout != "sixty" or row != 2:
                key(10.25, row, flash if row < 2 else modifier)

    if high or layout == "slim":
        yy = depth / 2 - top * .45
        box((-.44, yy, deck + .013), (width - 1.52, .085, .036), dark, .012)
        for i in range(3):
            disc((width / 2 - .637 + i * .148, yy, deck + .028), .036, .033,
                 paint("6AFFAC", glow=.62) if i == 0 else dark)
    if laptop:
        yy = -depth / 2 + extra * .52
        box((0, yy, deck + .006), (1.73, .84, .036), dark, .014, .096)
        box((0, yy, deck + .026), (1.675, .785, .034), case, .014, .075)
        display(width, depth / 2 - .044, deck, case, dark)
