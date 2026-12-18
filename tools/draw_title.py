"""Draws the title screen picture in both looks:

  art/title/title_cute.png  (crayon, the kid's drawing)
  art/title/title_real.png  (the same picture, grim)

Both are 320x200, the game's screen. The kid with the glasses from the status
bar face stands on a hill of rubble in the middle right. Behind on the left
is the school on a sunny day in cute, and the lab's dark glass tower under a
stormy sky in real. In cute, teachers, students, the lab's scientists, its dog
and a creature climb up at him; in real it's Doom's own monsters from
doom1.wad (zombiemen, shotgun guys, imps, a demon and a baron) in the same
spots. The logo sits on top. The
bottom left is kept quiet for the menu (START GAME, SETTINGS, CREDITS), which
the game draws over the picture.

Repaint either PNG freely; the game just loads them. Re-running this script
overwrites them.
    python3 tools/draw_title.py
"""
import math
import os
import random
import sys

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, os.path.join(HERE, "placeholders"))
from PIL import Image, ImageDraw, ImageFont, ImageFilter  # noqa: E402
import draw  # noqa: E402
from draw import poly, ell, rect, ink, dot, stroke, render  # noqa: E402
import figures  # noqa: E402
import wad as WAD  # noqa: E402

W, H = 320, 200
DOOM = WAD.Wad(os.path.join(HERE, "..", "doom1.wad"))
OUT = os.path.join(HERE, "..", "art", "title")


def move(parts, s, dx, dy, flip=False, box_w=48):
    """Scales a figure's parts by s and shifts them (Doom pixels)."""
    def pt(x, y):
        if flip:
            x = box_w - x
        return (x * s + dx, y * s + dy)
    out = []
    for p in parts:
        q = dict(p)
        k, g = p["kind"], p["geom"]
        if k == "ell":
            cx, cy, rx, ry = g
            q["geom"] = (*pt(cx, cy), rx * s, ry * s)
        elif k == "dot":
            x, y, r = g
            q["geom"] = (*pt(x, y), r * s)
        else:
            q["geom"] = [pt(x, y) for x, y in g]
        if "w" in p:
            q["w"] = p["w"] * s
        if "ow" in p:
            q["ow"] = p["ow"] * min(1.0, s)
        out.append(q)
    return out


def kid():
    """The player: the status bar face's kid (glasses, messy hair), arm
    raised with the slingshot, facing the crowd. 48x64 box."""
    figures.PEOPLE["kid"] = dict(
        shirt=((90, 180, 90), (70, 78, 58)), pants=((70, 100, 190), (46, 52, 66)),
        hat="hair", hatcol=((110, 70, 40), (78, 52, 34)), glasses=True,
        gun=None, w=1.0, h=1.0, blood=0)
    p = figures.person("kid", leg=-0.6, arms="up", face="mad")
    # messier hair on top: a few spikes, like the face sprite
    for x0, x1, tip in ((17, 22, (16, 1)), (21, 27, (24, -1)), (26, 31, (32, 1)), (19, 24, (12, 4))):
        p.append(poly([(x0, 8), (x1, 8), tip], ((110, 70, 40)), (78, 52, 34)))
    # a slingshot held up high
    p.append(stroke([(40, 8), (40, -2)], 1.6, (150, 90, 40), (60, 60, 64)))
    p.append(stroke([(40, -2), (37, -8)], 1.4, (150, 90, 40), (60, 60, 64)))
    p.append(stroke([(40, -2), (43, -8)], 1.4, (150, 90, 40), (60, 60, 64)))
    p.append(ink([(37, -8), (40, -5), (43, -8)], .5, col=(200, 60, 60)))
    return p


def teacher(style, leg, face):
    """A teacher from the school the lab runs: tweed or cardigan, glasses,
    holds a ruler up. The same figure is the game's teacher enemy
    (figures.PEOPLE)."""
    kind = "teacher" if style == "tweed" else "teacher_cardigan"
    return figures.person(kind, leg=leg, arms="up", face=face)


def student(style, leg, face):
    """A student: school sweater or hoodie and a backpack. The same figure is
    the game's student enemy (figures.PEOPLE)."""
    kind = "student" if style == "sweater" else "student_hoodie"
    return figures.person(kind, leg=leg, arms="up", face=face)


def logo_font(size):
    """DejaVu Sans Bold: the Linux system copy, or the one matplotlib ships
    (on Windows)."""
    paths = ["/usr/share/fonts/truetype/dejavu/DejaVuSans-Bold.ttf"]
    try:
        import matplotlib
        paths.append(os.path.join(os.path.dirname(matplotlib.__file__), "mpl-data", "fonts", "ttf",
                                  "DejaVuSans-Bold.ttf"))
    except ImportError:
        pass
    for path in paths:
        if os.path.exists(path):
            return ImageFont.truetype(path, size)
    raise SystemExit("needs DejaVuSans-Bold.ttf (install the DejaVu fonts or matplotlib)")


def logo_mask(text, size, scale):
    """The logo's letters as a mask at render resolution (draw.SS)."""
    font = logo_font(size * scale)
    box = font.getbbox(text)
    m = Image.new("L", (box[2] + 8 * scale, box[3] + 8 * scale), 0)
    ImageDraw.Draw(m).text((4 * scale, 0), text, font=font, fill=255)
    return m


def draw_logo(look, seed):
    """'C² DOOM' lettering, wobbly crayon or bloody steel. Returns RGBA at
    final size."""
    ss = draw.SS
    rng = random.Random(seed)
    big = logo_mask("C", 34, ss)
    sup = logo_mask("2", 17, ss)
    doom = logo_mask("DOOM", 34, ss)
    gap = 3 * ss
    w = big.width - 5 * ss + sup.width + gap + doom.width
    h = max(big.height, doom.height)
    m = Image.new("L", (w, h), 0)
    m.paste(big, (0, 0))
    m.paste(sup, (big.width - 7 * ss, 0))
    m.paste(doom, (big.width - 5 * ss + sup.width + gap, 0))
    # tilt the letters a little, like the box art's lettering
    m = m.transform(m.size, Image.AFFINE, (1, -0.12, 0.06 * m.height, 0, 1, 0), Image.BILINEAR)
    m = m.point(lambda v: 255 if v > 120 else 0)
    if look == "cute":
        # wobble the edges: shift rows by a slow wave
        wob = Image.new("L", m.size, 0)
        for y in range(m.height):
            off = int(math.sin(y / (7 * ss)) * ss * .6 + rng.uniform(-.3, .3) * ss)
            wob.paste(m.crop((0, y, m.width, y + 1)), (off, y))
        m = wob
        fill = draw._cute_fill(m, (240, 80, 60), rng, 1.0, False)
        out = Image.new("RGBA", m.size, (0, 0, 0, 0))
        edge = m.filter(ImageFilter.MaxFilter(9))
        black = Image.new("RGBA", m.size, draw.INK + (255,))
        out.paste(black, (0, 0), edge)
        out.alpha_composite(fill)
        # highlight squiggle across the letters
        hl = Image.new("RGBA", m.size, (0, 0, 0, 0))
        d = ImageDraw.Draw(hl)
        for i in range(3):
            y = m.height * (.28 + i * .05)
            pts = [(x, y + math.sin(x / (5 * ss)) * ss) for x in range(0, m.width, ss)]
            d.line(pts, fill=(255, 220, 90, 255), width=int(.8 * ss))
        a = Image.eval(hl.getchannel("A"), lambda v: v)
        from PIL import ImageChops
        hl.putalpha(ImageChops.multiply(a, m))
        out.alpha_composite(hl)
    else:
        part = dict(real=(120, 116, 112), blood=6)
        fill = draw._real_fill(m, (130, 124, 116), rng, part)
        # steel: lighter top half
        top = Image.linear_gradient("L").resize(m.size).point(lambda v: max(0, 120 - v))
        light = Image.new("RGBA", m.size, (220, 214, 200, 255))
        light.putalpha(top)
        from PIL import ImageChops
        light.putalpha(ImageChops.multiply(light.getchannel("A"), m))
        out = Image.new("RGBA", m.size, (0, 0, 0, 0))
        edge = m.filter(ImageFilter.MaxFilter(7))
        out.paste(Image.new("RGBA", m.size, (20, 8, 6, 255)), (0, 0), edge)
        out.alpha_composite(fill)
        out.alpha_composite(light)
    return out.resize((out.width // ss, out.height // ss), Image.BOX)


def facility(look):
    """The lab: a made-up, nameless science company's tower, tall and angular
    glass and steel with lit windows and red warning lights. Left of center,
    behind the menu's top. Its windows and lights are ink strokes, so they're
    picked per look here."""
    cute = look == "cute"
    p = []
    glass = ((96, 104, 140), (26, 32, 42))
    side = ((76, 82, 118), (18, 22, 30))
    steel = ((60, 62, 80), (40, 44, 52))
    # wings, then the tall middle with its cut corners, then a roof box and mast
    p.append(poly([(0, 134), (0, 58), (10, 50), (24, 50), (24, 134)], *side))
    p.append(poly([(80, 134), (80, 46), (94, 46), (106, 56), (106, 134)], *side))
    p.append(poly([(22, 134), (22, 34), (36, 20), (66, 20), (80, 34), (80, 134)], *glass))
    p.append(poly([(36, 20), (40, 12), (62, 12), (66, 20)], *steel))
    p.append(stroke([(51, 12), (51, 0)], 1.2, (60, 62, 80), (70, 74, 82)))
    # a heavy canopy over the entrance
    p.append(rect(30, 116, 72, 121, *steel))
    p.append(rect(40, 121, 62, 134, (255, 236, 150), (190, 210, 220), ow=.8))
    # windows: rows of panes, some lit
    rng = random.Random(11)
    lit = (255, 230, 120) if cute else (170, 205, 225)
    dim = (70, 76, 108) if cute else (34, 44, 56)
    frame = (40, 40, 56) if cute else (8, 10, 14)

    def panes(x0, x1, y0, y1, chance):
        y = y0
        while y < y1:
            x = x0
            while x + 3 <= x1:
                p.append(ink([(x, y + 1.2), (x + 2.6, y + 1.2)], 2.2, col=lit if rng.random() < chance else dim))
                x += 4
            y += 4.5

    panes(26, 76, 26, 114, .45)
    panes(2.5, 22, 60, 130, .35)
    panes(83, 104, 58, 130, .35)
    # steel bands between floors on the tower and its cut corners
    for y in range(34, 116, 9):
        p.append(ink([(22, y), (80, y)], .7, col=frame))
    p.append(ink([(36, 20), (22, 34), (22, 134)], 1.0, col=frame))
    p.append(ink([(66, 20), (80, 34), (80, 134)], 1.0, col=frame))
    # red warning lights: the corners, the mast and a few red glows inside
    red = (230, 40, 40) if cute else (255, 50, 40)
    for x, y in ((51, 0), (36, 20), (66, 20), (10, 50), (94, 46), (22, 34), (80, 34)):
        p.append(dot(x, y, 1.3, col=red))
    for x, y in ((31, 60), (62, 88), (12, 98), (90, 76), (46, 44)):
        p.append(ink([(x, y), (x + 2.6, y)], 2.2, col=red))
    if not cute:
        # the lights' smeared reflections in the wet pavement
        for x in range(4, 104, 5):
            col = red if rng.random() < .2 else (60, 84, 100)
            p.append(ink([(x, 136), (x + .5, 136 + rng.uniform(6, 16))], .8, col=col))
    return p


def school():
    """The cute world's school: a friendly brick building with a bell tower,
    a flag, big windows and a red door. Left of center, behind the menu's top."""
    brick = ((220, 120, 90), (220, 120, 90))
    roof = ((150, 70, 60), (150, 70, 60))
    p = [poly([(0, 134), (0, 70), (106, 70), (106, 134)], *brick),          # main building
         poly([(-4, 72), (53, 52), (110, 72)], *roof),                      # roof
         rect(40, 30, 66, 60, *brick),                                      # bell tower
         poly([(36, 32), (53, 14), (70, 32)], *roof),
         ell(53, 44, 6, 6, (255, 250, 220), (255, 250, 220)),               # clock
         ink([(53, 44), (53, 40)], .7), ink([(53, 44), (56, 45)], .7),
         stroke([(53, 14), (53, 2)], 1, (90, 90, 100), (90, 90, 100)),      # flagpole
         poly([(53, 2), (64, 5), (53, 8)], (90, 200, 120), (90, 200, 120)),
         rect(44, 108, 62, 134, (230, 60, 60), (230, 60, 60)),              # door
         dot(59, 121, .9),
         rect(38, 102, 68, 106, (250, 230, 120), (250, 230, 120), ow=.8)]   # step sign over the door
    for x in (6, 24, 74, 92):
        for y in (78, 104):
            p.append(rect(x, y, x + 11, y + 14, (170, 220, 255), (170, 220, 255), ow=1))
            p.append(ink([(x + 5.5, y), (x + 5.5, y + 14)], .6))
            p.append(ink([(x, y + 7), (x + 11, y + 7)], .6))
    return p


# The real picture's crowd: Doom's own monsters, one per spot of the cute
# crowd (same order as in scene()). Lump name, whether to mirror it (Doom
# draws its side views facing left, so the ones left of the kid are mirrored
# to face him), and a nudge (dx, dy) off the cute figure's spot so the bigger
# ones don't hide each other.
REAL_CROWD = [
    ("POSSF2F8", True, 0, 0),      # zombieman firing, where the tweed teacher is
    ("TROOE2E8", False, 0, 0),     # imp winding up a fireball, for a scientist
    ("SPOSA2A8", True, 4, 0),      # shotgun guy, for the sweater student
    ("TROOA2A8", True, 0, 0),      # imp walking, for the cardigan teacher
    ("SPOSF2F8", False, -12, -18), # shotgun guy firing, for the other scientist
    ("POSSA2A8", False, -6, 0),    # zombieman, for the hoodie student
    ("SARGF2", True, -14, 0),      # demon lunging, for the dog
    ("BOSSF2", False, 8, 4),       # baron throwing, for the creature
]
SPRITE_SCALE = 1.1   # Doom's monsters a touch bigger, next to the big kid


def doom_sprite(name, flip):
    img, _, _ = WAD.decode_picture(DOOM.lump(name), DOOM.palette())
    if flip:
        img = img.transpose(Image.FLIP_LEFT_RIGHT)
    img = img.resize((round(img.width * SPRITE_SCALE), round(img.height * SPRITE_SCALE)), Image.NEAREST)
    # a little darker and bluer, to sit in the storm
    r, g, b, a = img.split()
    r = r.point(lambda v: int(v * .78))
    g = g.point(lambda v: int(v * .80))
    b = b.point(lambda v: int(min(255, v * .86 + 8)))
    return Image.merge("RGBA", (r, g, b, a))


def feet(parts):
    """Where a placed figure stands: (center x, bottom y)."""
    xs, ys = [], []
    for q in parts:
        g = q["geom"]
        if q["kind"] == "ell":
            xs += [g[0] - g[2], g[0] + g[2]]
            ys += [g[1] + g[3]]
        elif q["kind"] == "dot":
            xs.append(g[0]); ys.append(g[1])
        else:
            xs += [x for x, _ in g]; ys += [y for _, y in g]
    return (min(xs) + max(xs)) / 2, max(ys)


def scene(look):
    """Everything but the logo, back to front, as three lists: what's behind
    the crowd, the crowd's figures (each a list of parts), and the kid and
    what's in front of him."""
    p = []
    if look == "cute":
        # a sunny day: blue sky, puffy clouds and a sun
        for i, c in enumerate([(110, 170, 240), (140, 190, 245), (170, 210, 250), (200, 225, 250)]):
            p.append(rect(-4, -4 + i * 30, W + 4, 36 + i * 30, c, ow=0))
        rng = random.Random(21)
        for _ in range(6):
            x, y = rng.uniform(0, W), rng.uniform(6, 60)
            p.append(ell(x, y, rng.uniform(16, 26), rng.uniform(6, 9), (255, 255, 255), ow=1))
        p.append(ell(272, 66, 20, 20, (255, 230, 90), ow=1.2))
    else:
        # stormy sky: dark bands with heavy clouds and a lightning bolt
        for i, r in enumerate([(14, 16, 24), (22, 24, 34), (32, 34, 46), (44, 44, 56)]):
            p.append(rect(-4, -4 + i * 30, W + 4, 36 + i * 30, r, r, ow=0))
        rng = random.Random(21)
        for _ in range(9):
            x, y = rng.uniform(0, W), rng.uniform(4, 70)
            p.append(ell(x, y, rng.uniform(22, 40), rng.uniform(7, 12), (52, 54, 66), ow=.8))
        p.append(poly([(276, 30), (266, 62), (274, 62), (262, 96), (284, 56), (276, 56), (286, 30)],
                      (200, 210, 230), solid=True, ow=1))
    # mountains behind the hill
    p.append(poly([(100, 140), (150, 86), (180, 108), (215, 72), (262, 116), (300, 90), (330, 120), (330, 150), (100, 150)],
                  (120, 104, 160), (30, 28, 34)))
    p += facility(look) if look == "real" else school()
    # ground (wet black pavement in real)
    p.append(rect(-4, 132, W + 4, H + 4, (110, 180, 100), (34, 34, 40), ow=0))
    # the hill the kid stands on, rubble in real
    p.append(poly([(120, 204), (150, 150), (182, 120), (205, 108), (230, 112), (258, 130), (290, 160), (325, 204)],
                  (170, 130, 80), (84, 64, 48)))
    rng = random.Random(4)
    for _ in range(26):
        x = rng.uniform(140, 300)
        top = 108 + abs(x - 212) * .55
        y = rng.uniform(top + 8, 196)
        r = rng.uniform(2.5, 5)
        p.append(ell(x, y, r * 1.3, r, (200, 160, 110), (60, 54, 50), ow=.8))
    # the crowd climbing up (drawn before the kid)
    G = figures.person
    crowd = [
        (teacher("tweed", .5, "mad"), .95, 142, 118, False),
        (G("scientist", leg=-.4, arms="up", face="mad"), .9, 240, 112, True),
        (student("sweater", -.3, "ow"), .85, 120, 156, False),
        (teacher("cardigan", .2, "mad"), 1.05, 160, 142, False),
        (G("scientist", leg=.4, arms="up", face="ow"), .95, 266, 138, True),
        (student("hoodie", -.6, "mad"), .9, 230, 152, True),
    ]
    figs = [move(parts, s, x, y, flip) for parts, s, x, y, flip in crowd]
    figs.append(move(figures.dog(leg=.6, mouth="open", face="mad"), .9, 100, 164))
    figs.append(move(figures.creature(phase=.3, mouth="open", face="mad"), .95, 262, 126, True, 64))
    back, p = p, []
    # the hero on top
    p += move(kid(), 1.25, 182, 34)
    # a few grass tufts (cute) / embers (real) in the corners
    for x in (10, 30, 70, 100, 300, 312):
        p.append(stroke([(x, 198), (x + 2, 190)], 1, (60, 150, 60), (200, 90, 30)))
    return back, figs, p


def rain(img, look):
    """Rain on the real picture: thin pale streaks."""
    rng = random.Random(5)
    layer = Image.new("RGBA", img.size, (0, 0, 0, 0))
    d = ImageDraw.Draw(layer)
    for _ in range(260 if look == "real" else 70):
        x, y = rng.uniform(-20, W), rng.uniform(-10, H)
        n = rng.uniform(5, 10) if look == "real" else 3
        if look == "real":
            d.line((x, y, x + n * .3, y + n), fill=(170, 180, 200, rng.randint(40, 90)), width=1)
        else:
            d.line((x, y, x + 1, y + n), fill=(80, 120, 220, 200), width=1)
    img.alpha_composite(layer)


def main():
    os.makedirs(OUT, exist_ok=True)
    for look in ("cute", "real"):
        back, figs, front = scene(look)
        if look == "cute":
            img = render(back + [q for f in figs for q in f] + front, (W, H), look, seed=7)
        else:
            # the drawn background, then Doom's monsters standing where the
            # cute crowd stands (farthest up the hill first), then the kid
            img = render(back, (W, H), look, seed=7)
            spots = []
            for f, (lump, flip, dx, dy) in zip(figs, REAL_CROWD):
                fx, fy = feet(f)
                spots.append(((fx + dx, fy + dy), lump, flip))
            for (fx, fy), lump, flip in sorted(spots, key=lambda t: t[0][1]):
                spr = doom_sprite(lump, flip)
                img.alpha_composite(spr, (int(fx - spr.width / 2), int(fy - spr.height)))
            img.alpha_composite(render(front, (W, H), look, seed=8))
        bg = Image.new("RGBA", (W, H), (0, 0, 0, 255))
        bg.alpha_composite(img)
        img = bg
        logo = draw_logo(look, seed=3)
        img.alpha_composite(logo, ((W - logo.width) // 2 + 10, 4))
        if look == "real":
            rain(img, look)
            # darken the bottom left corner, where the menu goes
            shade = Image.new("L", (W, H), 0)
            d = ImageDraw.Draw(shade)
            for y in range(120, H):
                for x in range(0, 140, 2):
                    d.line((x, y, x + 1, y), fill=int(max(0, min(120, (y - 120) * 2.5 - x * .8))))
            img.paste((0, 0, 0, 255), (0, 0), shade)
        path = os.path.join(OUT, f"title_{look}.png")
        img.convert("RGB").save(path)
        print(path)


if __name__ == "__main__":
    main()
