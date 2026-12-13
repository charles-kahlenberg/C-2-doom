"""Makes every placeholder asset and packs the two placeholder WADs.

    python3 tools/placeholders/make_assets.py

Writes (all of it generated, none of it final art):
  art/placeholder/sprites/...     PNGs: enemies, items, weapons, HUD faces
  art/placeholder/textures/...    PNGs: walls and flats
  art/placeholder/sounds/...      WAVs
  art/placeholder/c2-cute.wad     sprites, sounds, walls, flats for the cute world (over cute.wad)
  art/placeholder/c2-real.wad     the same sprites in the real look (over doom1.wad)

The WADs reuse Doom's lump names (POSS = student, SPOS = teacher, TROO = scientist, ...), so the
game layers them on top without code changes. Every monster frame is
single-angle (the X0 names), which makes the game draw one picture from every
side. Run from the repo root. Needs Python 3, Pillow and numpy.
"""
import os
import sys
import math
import random
import wave
import numpy as np
from PIL import Image

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
ROOT = os.path.abspath(os.path.join(HERE, "..", ".."))
OUT = os.path.join(ROOT, "art", "placeholder")

import wad as W
from draw import render, transform, sheet, poly, ell, rect, ink, dot, stroke, PAPER
import figures as F

LOOKS = ("cute", "real")


def save_png(img, rel):
    path = os.path.join(OUT, rel)
    os.makedirs(os.path.dirname(path), exist_ok=True)
    from PIL import PngImagePlugin
    meta = PngImagePlugin.PngInfo()
    meta.add_text("Comment", "PLACEHOLDER made by tools/placeholders/make_assets.py; replace with real art")
    img.save(path, pnginfo=meta)


# ---------------------------------------------------------------- monsters
def death_frames(alive_dead, n, look, size, blood_seed):
    """alive_dead = the sprite drawn with dead eyes. Tip it over in n steps;
    the last frame is the corpse lying down."""
    out = []
    for i in range(n):
        t = min(1.0, (i + 1) / (n - 1)) if n > 1 else 1
        ang = 90 * t
        sy = 1 - .15 * t
        fr = transform(alive_dead, angle=ang, sy=sy, size=size, dy=int(3 * t))
        # No blood pool here: the real world draws a separate pile (FSZSW0 in
        # art/real-art.wad) on the floor under every body.
        out.append(fr)
    return out


def people_frames(kind, look, seed, attack, nattack, deathn):
    """Frames A.. for a person-shaped monster."""
    sz = (48, 64)
    r = lambda parts, s=0: render(parts, sz, look, seed)  # same seed: scribbles and blood stay put between frames
    fr = {}
    for i, leg in enumerate((1, 0, -1, 0)):
        fr["ABCD"[i]] = r(F.person(kind, leg=leg, arms="down"), i)
    if attack == "gun":
        fr["E"] = r(F.person(kind, arms="aim", face="mad"), 5)
        fr["F"] = r(F.person(kind, arms="aim", face="mad", flash=True), 6)
    else:
        seq = ["throw0", "up", "throw1"][:nattack]
        for i, a in enumerate(seq):
            fr["EFG"[i]] = r(F.person(kind, arms=a, face="mad"), 5 + i)
    pain = "G" if nattack == 2 else "H"
    fr[pain] = transform(r(F.person(kind, arms="down", face="ow"), 9), angle=8, dx=-2)
    dead = r(F.person(kind, face="dead"), 10)
    letters = "HIJKL" if nattack == 2 else ("IJKLM" if deathn == 5 else "IJKLMNO")
    dsz = (64, 64)
    for i, f in enumerate(death_frames(dead, len(letters), look, dsz, seed + 20)):
        fr[letters[i]] = f
    return fr


def dog_frames(look, seed):
    sz = (66, 46)
    r = lambda parts, s=0: render(parts, sz, look, seed)  # same seed: scribbles and blood stay put between frames
    fr = {}
    for i, leg in enumerate((1, 0, -1, 0)):
        fr["ABCD"[i]] = r(F.dog(leg=leg, mouth="tongue"), i)
    fr["E"] = r(F.dog(leg=.5, mouth="open"), 5)
    fr["F"] = transform(r(F.dog(leg=-1, mouth="open"), 6), dx=4, dy=-3)
    fr["G"] = r(F.dog(leg=0, mouth="open"), 7)
    fr["H"] = transform(r(F.dog(face="ok", mouth="open"), 8), angle=-10)
    # a side-view dog can't tip over toward you, so it rolls onto its back
    dead = r(F.dog(face="dead"), 9)
    flipped = dead.transpose(Image.FLIP_TOP_BOTTOM)
    steps = [transform(dead, angle=-15, size=(70, 50)), transform(dead, angle=-30, size=(70, 50)),
             transform(flipped, sy=.9, size=(70, 50), dy=4), transform(flipped, sy=.8, size=(70, 50), dy=6)]
    steps += [steps[-1], steps[-1]]
    if look == "real":
        pool = render([ell(35, 46, 28, 3.2, (120, 10, 10), (110, 8, 8))], (70, 50), "real", seed + 20, outline=0)
        for i in (4, 5):
            p = pool.copy()
            p.alpha_composite(steps[i])
            steps[i] = p
    for i, f in enumerate(steps):
        fr["IJKLMN"[i]] = f
    return fr


def creature_frames(look, seed):
    sz = (64, 80)
    r = lambda parts, s=0: render(parts, sz, look, seed)  # same seed: scribbles and blood stay put between frames
    fr = {}
    for i, ph in enumerate((0, .5, 1, 1.5)):
        fr["ABCD"[i]] = r(F.creature(phase=ph), i)
    for i in range(3):
        fr["EFG"[i]] = r(F.creature(phase=i * .4, mouth="open"), 5 + i)
    fr["H"] = transform(r(F.creature(mouth="open"), 8), angle=6, sx=1.05, sy=.95)
    dead = r(F.creature(face="dead"), 9)
    # melts into a puddle instead of tipping over
    out = []
    for i in range(7):
        t = (i + 1) / 7
        f = transform(dead, sx=1 + .5 * t, sy=max(.15, 1 - .85 * t), size=(96, 80))
        out.append(f)
    for i, f in enumerate(out):
        fr["IJKLMNO"[i]] = f
    return fr


def dean_frames(look, seed):
    fr = people_frames("dean", look, seed, "throw", 3, 7)
    # the dean is taller than everyone: scale every frame up
    return {k: transform(v, sx=1.3, sy=1.3, size=(int(v.width * 1.3), int(v.height * 1.3))) for k, v in fr.items()}


def monster_sprites(look):
    sprites = {}
    for prefix, frames in (
            ("POSS", people_frames("student", look, 100, "gun", 2, 5)),
            ("SPOS", people_frames("teacher", look, 200, "gun", 2, 5)),
            ("TROO", people_frames("scientist", look, 300, "throw", 3, 5)),
            ("SARG", dog_frames(look, 400)),
            ("BOSS", creature_frames(look, 500)),
            ("DEAN", dean_frames(look, 600))):
        for letter, img in frames.items():
            sprites[prefix + letter + "0"] = img
    # projectiles: flask (BAL1), slime (BAL7), candy (BON1, also the +1 health pickup)
    fl = render(F._flask(8, 9), (16, 16), look, 700)
    sprites["BAL1A0"] = fl
    sprites["BAL1B0"] = fl.rotate(90)
    sprites["BAL7A0"] = render(F.slime(0), (20, 16), look, 710)
    sprites["BAL7B0"] = render(F.slime(1), (20, 16), look, 711)
    for i in range(4):
        sprites["BON1" + "ABCD"[i] + "0"] = render(F.candy(i), (16, 16), look, 720 + i)
    # bubble blower shot (BUBL, real look: a tracer) and super soaker drop (DROP)
    sprites["BUBLA0"] = render([ell(6, 6, 5, 5, (200, 235, 255), (255, 220, 120), ow=1)], (12, 12), look, 730)
    sprites["BUBLB0"] = render([ell(6, 6, 4.5, 5.5, (200, 235, 255), (255, 220, 120), ow=1)], (12, 12), look, 731)
    sprites["DROPA0"] = render([ell(4, 6, 3, 4, (90, 170, 255), (110, 110, 110))], (8, 10), look, 732)
    for name, f in F.ITEMS.items():
        sprites[name + "A0"] = render(f(), F.ITEM_SIZES[name], look, 800 + len(name))
    return sprites


# ---------------------------------------------------------------- weapons
# First-person views, drawn at 320x180 Doom pixels like art/sprites/slingshot.
# The game draws them centered at the bottom of the screen.
VW = (320, 180)
SK = F.SKIN


def arm(x0, y0, x1, y1, w, sleeve=((90, 160, 230), (60, 60, 64))):
    return [stroke([(x0, y0), (x1, y1)], w, sleeve[0], sleeve[1])]


def hand(x, y, r=11):
    return [ell(x, y, r, r * .85, SK[0], SK[1])]


def weapon_views():
    """name → (parts_idle, parts_fire) for each look. Real names end in _real."""
    v = {}
    # hands: hug (cute) / fists (real)
    idle = arm(40, 200, 95, 140, 44) + hand(100, 134, 22) + arm(280, 200, 225, 140, 44) + hand(220, 134, 22)
    fire = arm(20, 200, 125, 105, 48) + hand(135, 98, 26) + arm(300, 200, 195, 105, 48) + hand(185, 98, 26)
    v["hands"] = (idle, fire)
    # candy cane: held on the right; fire = swung to the middle
    def cane(x, y, ang):
        c, s = math.cos(ang), math.sin(ang)
        pts = [(x, y)] + [(x + c * t, y - s * t) for t in (40, 80, 105)]
        hx, hy = pts[-1]
        hook = [(hx + 10 * math.cos(ang - a), hy - 10 * math.sin(ang - a)) for a in (.6, 1.4, 2.4)]
        parts = [stroke(pts + hook, 13, (255, 255, 255), (170, 172, 176))]
        for t in range(10, 100, 14):
            px, py = x + c * t, y - s * t
            parts.append(ink([(px - 6 * s - 3 * c, py - 6 * c + 3 * s), (px + 6 * s + 3 * c, py + 6 * c - 3 * s)],
                             4, col=(225, 30, 40)))
        return parts
    v["candycane"] = (cane(230, 190, 1.9) + hand(232, 174, 20), cane(170, 190, 2.4) + hand(172, 174, 20))
    # bubble blower: a toy gun with a big ring at the end
    def blower(dy, bubbles):
        p = [rect(130, 120 + dy, 190, 185, (250, 120, 200), (50, 52, 56)),
             ell(160, 112 + dy, 26, 22, (150, 230, 255), (40, 42, 46)),
             ell(160, 112 + dy, 16, 13, None, None)] + hand(178, 170, 20)
        for (x, y, r) in bubbles:
            p.append(ell(x, y, r, r, (210, 240, 255), (60, 60, 60), ow=1.2))
        return p
    v["bubbleblower"] = (blower(0, []), blower(4, [(150, 70, 10), (178, 50, 7), (160, 30, 5)]))
    # super soaker: wide body, tank on top
    def soaker(dy, spray):
        p = [rect(110, 128 + dy, 210, 190, (60, 200, 90), (58, 52, 46)),
             ell(160, 125 + dy, 30, 18, (255, 140, 40), (40, 38, 36)),
             rect(150, 96 + dy, 170, 128 + dy, (250, 210, 40), (36, 36, 38))] + hand(202, 174, 20)
        if spray:
            p.append(stroke([(160, 98), (162, 60), (165, 20)], 6, (120, 200, 255), (255, 210, 120)))
        return p
    v["supersoaker"] = (soaker(0, False), soaker(5, True))
    # water balloon: held up in a hand; fire = thrown (hand empty, balloon far away)
    v["waterballoon"] = (hand(190, 162, 22) + [ell(190, 132, 20, 24, (255, 90, 120), (80, 90, 60))],
                         hand(212, 170, 22) + [ell(165, 60, 8, 9, (255, 90, 120), (80, 90, 60))])
    # glow stick
    v["glowstick"] = (hand(190, 166, 20) + [stroke([(185, 165), (210, 95)], 9, (120, 255, 120), (210, 210, 200))],
                      hand(202, 172, 20) + [stroke([(175, 70), (190, 40)], 7, (120, 255, 120), (240, 240, 230))])
    # slingshot (cute exists already; this is only drawn for the real look)
    v["slingshot"] = ([rect(125, 130, 195, 145, (150, 110, 70), (60, 50, 40)),
                       rect(155, 140, 165, 190, (150, 110, 70), (60, 50, 40))] + hand(160, 172, 20),
                      [rect(120, 130, 200, 145, (150, 110, 70), (60, 50, 40)),
                       rect(155, 140, 165, 190, (150, 110, 70), (60, 50, 40))] + hand(160, 172, 20))
    return v


# What each cute weapon becomes in a slip (ROADMAP.md weapons table). The real
# drawings reuse the same shapes with the real colors, plus a few extra bits.
REAL_EXTRA = {
    "hands": lambda f: [],                      # fists: same hands, real colors
    "candycane": lambda f: [],                  # machete: the real colors turn the cane gray
    "bubbleblower": lambda f: [rect(150, 60, 170, 115, (40, 40, 44), (40, 40, 44))],          # SMG barrel
    "supersoaker": lambda f: [rect(140, 70, 180, 128, (44, 40, 36), (44, 40, 36))],           # shotgun barrels
    "waterballoon": lambda f: [],               # grenade
    "glowstick": lambda f: [],                  # flashbang
    "slingshot": lambda f: [rect(100, 120, 220, 132, (50, 44, 40), (50, 44, 40))],            # crossbow limbs
}


# Real weapons that aren't recolored cute ones: drawn from scratch so they read
# as what they are in a slip. name -> (idle parts, [fire frame parts, ...]).
def machete(x, y, ang):
    """A machete held at (x, y) (the hand), blade pointing along `ang`."""
    c, s = math.cos(ang), math.sin(ang)
    at = lambda t, off: (x + c * t + s * off, y - s * t + c * off)   # off = across the blade
    grip = [stroke([at(-14, 0), at(30, 0)], 13, (40, 30, 26)), ink([at(4, -6), at(4, 6)], 2), ink([at(16, -6), at(16, 6)], 2)]
    guard = [stroke([at(32, -10), at(32, 10)], 6, (70, 70, 74))]
    blade = poly([at(34, -7), at(34, 7), at(80, 10), at(120, 11), at(138, 2), at(132, -7)], (190, 194, 200))
    spine = [ink([at(36, -5), at(128, -5)], 1.5)]
    edge = [stroke([at(40, 8), at(80, 9), at(118, 9)], 2.5, (235, 238, 242))]
    return grip + guard + [blade] + spine + edge + hand(x, y, 20)


def crossbow(drawn):
    """A crossbow seen from behind, stock down the middle. drawn = string
    pulled back with a bolt loaded; else just shot (string forward, no bolt)."""
    wood, wood2, metal = (120, 78, 44), (92, 58, 34), (64, 64, 70)
    p = [poly([(150, 190), (170, 190), (166, 108), (154, 108)], wood),          # stock
         rect(156, 104, 164, 160, wood2),                                          # rail
         ell(160, 100, 9, 6, metal), ell(160, 100, 5, 3, None, None),             # stirrup
         poly([(160, 112), (84, 120), (80, 130), (90, 126), (160, 120),            # prod (bow limbs)
               (230, 126), (240, 130), (236, 120)], metal)]
    nock = (160, 150) if drawn else (160, 122)
    p += [ink([(82, 127), nock, (238, 127)], 2.2, col=(210, 200, 170))]               # string
    if drawn:
        p += [stroke([(160, 150), (160, 96)], 4, (150, 120, 80)),                  # bolt shaft
              poly([(156, 98), (164, 98), (160, 86)], (200, 204, 210)),            # tip
              poly([(160, 150), (152, 158), (160, 154), (168, 158)], (200, 40, 40))]  # fletching
    p += [rect(157, 165, 163, 176, metal)] + hand(160, 182, 20)                   # trigger, hand
    return p


REAL_VIEWS = {
    "candycane": (machete(234, 178, 1.95),
                  [machete(214, 170, 2.25), machete(176, 172, 2.75), machete(150, 170, 3.1)]),
    "slingshot": (crossbow(True), [crossbow(False)]),
}


def bolt_sprite():
    """The crossbow's bolt in flight, seen from behind: fletching around the shaft."""
    parts = [poly([(10, 2), (12, 10), (10, 12), (8, 10)], (200, 40, 40)),
             poly([(2, 10), (10, 8), (12, 10), (10, 12)], (230, 230, 220)),
             poly([(18, 10), (10, 12), (8, 10), (10, 8)], (230, 230, 220)),
             poly([(10, 18), (8, 10), (10, 8), (12, 10)], (200, 40, 40)),
             ell(10, 10, 2.5, 2.5, (120, 80, 50))]
    return render(parts, (20, 20), "real", 950, outline=1.2)


def real_view_sprites():
    """REAL_VIEWS drawn; main() runs this last of all the drawing, because
    PIL's noise for the real look isn't seeded and drawing these earlier would
    change every real picture after them."""
    out = {}
    for name, (idle, fires) in REAL_VIEWS.items():
        out[f"{name}_real/idle_0"] = render(idle, VW, "real", 900 + len(name), outline=2.2)
        for i, parts in enumerate(fires):
            out[f"{name}_real/fire_{i}"] = render(parts, VW, "real", 901 + len(name), outline=2.2)
    return out


def weapon_sprites():
    out = {}
    for name, (idle, fire) in weapon_views().items():
        for look in LOOKS:
            if look == "cute" and name == "slingshot":
                continue   # Charles already drew this one
            folder = name if look == "cute" else name + "_real"
            for i, (frame, parts) in enumerate((("idle", idle), ("fire", fire))):
                pp = list(parts) + (REAL_EXTRA[name](frame) if look == "real" else [])
                if look == "real" and name == "waterballoon":
                    pp = [p if p["kind"] != "ell" or p["geom"][2] < 15 else
                          ell(*p["geom"], (60, 70, 50), (60, 70, 50)) for p in pp]
                out[f"{folder}/{frame}_0"] = render(pp, VW, look, 900 + i + len(name), outline=2.2)
    return out


# ---------------------------------------------------------------- HUD faces
def face_parts(health_tier, mood):
    """32x32 portrait of the player kid. health_tier 0 (fine) .. 4 (nearly dead)."""
    p = [ell(16, 17, 12, 13, SK[0], SK[1], blood=health_tier),
         ell(16, 6, 12, 5, (120, 80, 40), (60, 44, 34)),
         ell(6, 9, 3, 5, (120, 80, 40), (60, 44, 34)), ell(26, 9, 3, 5, (120, 80, 40), (60, 44, 34))]
    if mood == "dead":
        for ex in (11, 21):
            p += [ink([(ex - 2, 14), (ex + 2, 18)], .8), ink([(ex - 2, 18), (ex + 2, 14)], .8)]
        p.append(ink([(12, 24), (20, 24)], .8))
        return p
    p += [dot(11, 16, 1.2), dot(21, 16, 1.2)]
    if mood == "hurt":
        p += [ink([(8, 12), (13, 14)], .7), ink([(24, 12), (19, 14)], .7),
              ell(16, 24, 3, 2.5, (140, 40, 40), (80, 20, 20))]
    else:
        smile = 3 - health_tier * 1.5
        p.append(ink([(11, 23), (16, 23 + smile), (21, 23)], .8))
    if health_tier >= 2:
        p.append(ink([(5, 20), (8, 21)], .6, col=(200, 60, 60)))
    if health_tier >= 3:
        p.append(ell(22, 10, 2.5, 2, (230, 120, 120), (140, 20, 20)))
    return p


def hud_faces():
    out = {}
    for look in LOOKS:
        folder = "hud/face" if look == "cute" else "hud/face_real"
        for t in range(5):
            out[f"{folder}/health{t}"] = render(face_parts(t, "ok"), (32, 32), look, 1000 + t)
        out[f"{folder}/hurt"] = render(face_parts(1, "hurt"), (32, 32), look, 1010)
        out[f"{folder}/dead"] = render(face_parts(4, "dead"), (32, 32), look, 1011)
    return out


# ---------------------------------------------------------------- walls and flats
def tile(img, size):
    out = Image.new("RGBA", size)
    for x in range(0, size[0], img.width):
        for y in range(0, size[1], img.height):
            out.alpha_composite(img, (x, y))
    return out


def paper(size, look, seed, lines=True):
    """A sheet of paper (cute) or a stained panel (real) as a full rectangle."""
    w, h = size
    parts = [rect(-2, -2, w + 2, h + 2, (240, 236, 222), (120, 116, 104), ow=0)]
    img = render(parts, size, look, seed, outline=0)
    return img


def wall_texture(kind, look, seed):
    """64x128 or 128x128 wall pictures. They wrap, so keep shapes off the edges
    or make them repeat."""
    rng = random.Random(seed)
    w = 128 if kind in ("wall1", "wall2") else 64
    size = (w, 128)
    base = (235, 232, 220) if kind != "door" else (205, 160, 110)
    real_base = (118, 112, 98) if kind != "door" else (84, 74, 62)
    parts = [rect(-3, -3, w + 3, 131, base, real_base, ow=0)]
    if kind == "wall1":        # school hallway: blue stripe and a crayon drawing taped up
        parts += [rect(-3, 80, w + 3, 92, (90, 150, 230), (60, 70, 80)),
                  rect(30, 20, 90, 64, (255, 255, 250), (160, 156, 140)),
                  ell(48, 40, 8, 8, (255, 210, 40), (120, 110, 70)),
                  poly([(62, 60), (75, 36), (88, 60)], (90, 200, 90), (70, 80, 60)),
                  rect(30, 18, 40, 22, (240, 240, 200), (150, 150, 130), ow=.5)]
    elif kind == "wall2":      # lab wall: tiles
        for x in range(0, w, 32):
            for y in range(0, 128, 32):
                parts.append(rect(x + 2, y + 2, x + 30, y + 30, (200, 235, 230), (98, 110, 100), ow=1))
        parts.append(rect(-3, 100, w + 3, 108, (240, 90, 90), (90, 40, 34)))
    elif kind == "door":       # wooden door with a window
        parts += [rect(4, 4, 60, 124, base, real_base),
                  rect(14, 14, 50, 50, (170, 220, 250), (60, 70, 72)),
                  ell(52, 70, 3, 3, (250, 210, 40), (120, 110, 70))]
    elif kind == "switch":
        parts += [rect(16, 40, 48, 88, (220, 220, 230), (90, 90, 90)),
                  rect(26, 50, 38, 66, (240, 60, 60), (110, 40, 34))]
    return render(parts, size, look, seed, outline=1.8)


def flat(kind, look, seed):
    size = (64, 64)
    if kind == "floor":    # checkered tile floor
        parts = []
        for x in range(0, 64, 16):
            for y in range(0, 64, 16):
                c = ((230, 226, 214), (100, 96, 86)) if (x + y) // 16 % 2 else ((120, 170, 230), (58, 62, 64))
                parts.append(rect(x, y, x + 16, y + 16, c[0], c[1], ow=.6))
    else:                  # ceiling tiles with a light
        parts = [rect(-2, -2, 66, 66, (240, 240, 235), (104, 104, 98), ow=0),
                 rect(0, 0, 64, 64, None, None, ow=1), rect(20, 20, 44, 44, (255, 250, 200), (170, 160, 120))]
    return render(parts, size, look, seed, outline=1.2).convert("RGB")


# Our textures, and the Doom E1 textures they stand in for, so the shareware
# maps already look like the new game while the six floors are being built.
WALLS = {"CWALL1": "wall1", "CWALL2": "wall2", "CDOOR1": "door", "CSWITCH": "switch"}
STAND_IN = {"STARTAN3": "CWALL1", "STARTAN2": "CWALL1", "STARG3": "CWALL2", "BROWN1": "CWALL2",
            "DOOR3": "CDOOR1", "BIGDOOR2": "CDOOR1", "SW1STRTN": "CSWITCH"}
FLATS = {"CFLOOR1": "floor", "CCEIL1": "ceil"}
FLAT_STAND_IN = {"FLOOR4_8": "CFLOOR1", "FLOOR5_1": "CFLOOR1", "CEIL3_5": "CCEIL1", "TLITE6_4": "CCEIL1"}


# ---------------------------------------------------------------- sounds
SR = 11025


def tone(freq0, freq1, dur, vol=.6, wave="sine", decay=3.0):
    n = int(SR * dur)
    t = np.arange(n) / SR
    f = np.linspace(freq0, freq1, n)
    ph = 2 * np.pi * np.cumsum(f) / SR
    if wave == "sine":
        s = np.sin(ph)
    elif wave == "square":
        s = np.sign(np.sin(ph)) * .6
    else:
        s = 2 * (ph / (2 * np.pi) % 1) - 1
    env = np.exp(-decay * t / dur) * np.minimum(1, t * 200)
    return s * env * vol


def noise(dur, vol=.5, decay=4.0, lowpass=0.0, seed=1):
    n = int(SR * dur)
    rng = np.random.default_rng(seed)
    s = rng.uniform(-1, 1, n)
    if lowpass:
        k = max(1, int(lowpass))
        s = np.convolve(s, np.ones(k) / k, "same") * math.sqrt(k)
    t = np.arange(n) / SR
    return s * np.exp(-decay * t / dur) * np.minimum(1, t * 400) * vol


def cat(*parts):
    return np.concatenate(parts)


def mix(*parts):
    n = max(len(p) for p in parts)
    out = np.zeros(n)
    for p in parts:
        out[:len(p)] += p
    return out


def SOUNDS():
    return {
        # slingshot: a rubber band twang
        "DSPISTOL": mix(tone(520, 180, .18, .7, "saw", 4), noise(.05, .3, 6, 2)),
        "DSSHOTGN": mix(noise(.25, .8, 5, 3, 2), tone(200, 80, .2, .5)),         # heavy guard's cork gun pop
        "DSPUNCH": mix(noise(.12, .6, 6, 12, 3), tone(160, 90, .12, .5)),          # hug: soft squish
        "DSITEMUP": cat(tone(880, 880, .07, .5), tone(1320, 1320, .1, .5)),
        "DSWPNUP": cat(tone(660, 660, .07, .5), tone(880, 880, .07, .5), tone(1320, 1320, .14, .5)),
        "DSGETPOW": cat(*[tone(440 * 2 ** (i / 4), 440 * 2 ** (i / 4), .06, .5, "square") for i in range(8)]),
        "DSPLPAIN": tone(500, 300, .25, .6, "square", 2),
        "DSPLDETH": cat(tone(500, 420, .25, .6, "square", .5), tone(420, 340, .25, .6, "square", .5),
                        tone(340, 160, .6, .6, "square", 1.5)),
        "DSOOF": tone(140, 100, .12, .6, "sine", 3),
        "DSNOWAY": cat(tone(200, 200, .08, .5, "square"), tone(150, 150, .12, .5, "square")),
        "DSFIRSHT": noise(.3, .5, 1.5, 6, 4),                                      # whoosh of a thrown flask
        "DSFIRXPL": mix(noise(.3, .7, 6, 0, 5), tone(3200, 2800, .3, .3, "sine", 5), tone(4100, 3900, .25, .2)),  # glass breaks
        "DSCLAW": noise(.15, .6, 3, 2, 6),
        "DSPOSIT1": cat(tone(700, 1100, .12, .6), tone(1100, 900, .15, .6)),        # guard: "hey!" whistle
        "DSPOSIT2": cat(tone(500, 800, .14, .6, "square"), tone(800, 600, .15, .6, "square")),
        "DSPOSIT3": cat(tone(600, 1000, .12, .6), tone(1000, 800, .15, .6)),
        "DSPOPAIN": tone(900, 600, .15, .6, "square", 2),
        "DSPODTH1": tone(1000, 200, .6, .6, "sine", 1),                            # slide whistle down
        "DSPODTH2": tone(800, 150, .7, .6, "square", 1),
        "DSPODTH3": tone(900, 180, .6, .6, "sine", 1),
        "DSPOSACT": tone(300, 320, .2, .3, "square"),
        "DSBGSIT1": cat(*[tone(f, f, .05, .5, "square") for f in (1200, 900, 1500, 1100)]),  # scientist beeps
        "DSBGSIT2": cat(*[tone(f, f, .05, .5, "square") for f in (1000, 1400, 800)]),
        "DSBGDTH1": cat(*[tone(f, f * .9, .08, .5, "square") for f in (900, 700, 500, 300)]),
        "DSBGDTH2": cat(*[tone(f, f * .9, .08, .5, "square") for f in (1000, 750, 500, 250)]),
        "DSBGACT": tone(700, 750, .15, .3, "square"),
        "DSSGTSIT": cat(mix(noise(.07, .6, 4, 3), tone(700, 500, .07, .5)), np.zeros(800),
                        mix(noise(.07, .6, 4, 3), tone(750, 520, .07, .5))),       # dog: yip yip
        "DSSGTATK": mix(noise(.3, .6, 2, 8, 7), tone(110, 90, .3, .5, "saw", 1)),  # growl
        "DSSGTDTH": tone(900, 300, .5, .5, "sine", 1.5),                           # whimper
        "DSDMPAIN": mix(noise(.08, .5, 4, 3), tone(800, 600, .08, .5)),
        "DSDMACT": mix(noise(.2, .3, 2, 8, 8), tone(100, 95, .2, .3, "saw")),
        "DSBRSSIT": mix(tone(90, 60, .8, .7, "saw", 1), tone(93, 63, .8, .5, "saw", 1)),  # creature roar
        "DSBRSDTH": mix(tone(120, 30, 1.2, .7, "saw", 1), noise(1.2, .3, 2, 10, 9)),
        "DSDOROPN": tone(220, 330, .35, .4, "saw", 1),
        "DSDORCLS": tone(330, 200, .3, .4, "saw", 1),
        "DSBDOPN": tone(200, 300, .4, .4, "saw", 1),
        "DSBDCLS": tone(300, 180, .35, .4, "saw", 1),
        "DSSTNMOV": tone(150, 150, .2, .3, "saw", 0),
        "DSPSTART": tone(200, 260, .2, .4, "saw", 1),
        "DSPSTOP": tone(260, 200, .2, .4, "saw", 2),
        "DSSWTCHN": cat(noise(.02, .6, 3), tone(1500, 1500, .03, .4)),
        "DSSWTCHX": cat(noise(.02, .6, 3), tone(1200, 1200, .03, .4)),
        "DSTELEPT": cat(*[tone(300 * 2 ** (i / 3), 300 * 2 ** (i / 3), .05, .4) for i in range(10)]),
        # new sounds for the new weapons and the dean
        "DSBUBBLE": cat(*[tone(f, f * 1.5, .04, .4) for f in (600, 900, 700)]),
        "DSSQUIRT": mix(noise(.3, .5, 1, 3, 10), tone(1800, 1400, .3, .15)),
        "DSBALPOP": mix(noise(.15, .8, 5, 0, 11), tone(300, 120, .15, .4)),
        "DSGLOW": tone(1500, 2500, .4, .3, "sine", 1),
        "DSCANE": noise(.18, .5, 2, 4, 12),
        "DSDNSIT": cat(tone(300, 320, .15, .6, "square"), tone(260, 240, .25, .6, "square")),   # dean: "ahem"
        "DSDNDTH": tone(400, 80, 1.0, .6, "square", 1),
    }


def to_u8(s):
    s = np.clip(s, -1, 1)
    return (s * 127 + 128).astype(np.uint8)


def save_wav(samples, rel):
    path = os.path.join(OUT, rel)
    os.makedirs(os.path.dirname(path), exist_ok=True)
    with wave.open(path, "wb") as f:
        f.setnchannels(1)
        f.setsampwidth(1)
        f.setframerate(SR)
        f.writeframes(to_u8(samples).tobytes())


# ---------------------------------------------------------------- main
def main():
    base = W.Wad(os.path.join(ROOT, "doom1.wad"))
    q = W.Quantizer(base.palette())
    os.makedirs(OUT, exist_ok=True)
    sheets = {}

    sprites = {look: monster_sprites(look) for look in LOOKS}
    groups = {"POSS": "student", "SPOS": "teacher", "TROO": "scientist", "SARG": "dog", "BOSS": "creature",
              "DEAN": "dean", "BAL1": "flask", "BAL7": "slime", "BON1": "candy",
              "BUBL": "bubble", "DROP": "drop"}
    for look in LOOKS:
        for name, img in sprites[look].items():
            folder = groups.get(name[:4], "items")
            sub = folder if look == "cute" else folder + "_real"
            fname = name[4] if folder != "items" else name[:4]
            anim = "frame" if folder != "items" else "item"
            save_png(img, f"sprites/{sub}/{anim}_{fname}.png")
    weapons = weapon_sprites()
    for name, img in weapons.items():
        save_png(img, f"sprites/{name}.png")

    faces = hud_faces()
    for name, img in faces.items():
        save_png(img, f"{name}.png")

    walls = {look: {n: wall_texture(k, look, 1200 + i) for i, (n, k) in enumerate(WALLS.items())} for look in LOOKS}
    flats = {look: {n: flat(k, look, 1300 + i) for i, (n, k) in enumerate(FLATS.items())} for look in LOOKS}
    for look in LOOKS:
        suf = "" if look == "cute" else "_real"
        for n, img in walls[look].items():
            save_png(img, f"textures{suf}/{n}.png")
        for n, img in flats[look].items():
            save_png(img, f"textures{suf}/{n}.png")

    # Drawn last (see real_view_sprites): the real machete and crossbow replace
    # the recolored cane and the T shape, and the crossbow's bolt goes to
    # art/things_real/, packed into the committed art/real-art.wad by
    # tools/make_art_wad.py.
    for name, img in real_view_sprites().items():
        save_png(img, f"sprites/{name}.png")
    things_real = os.path.join(ROOT, "art", "things_real")
    os.makedirs(things_real, exist_ok=True)
    bolt_sprite().save(os.path.join(things_real, "BOLTA0.png"))
    # The student (POSS) and teacher (SPOS) also go to art/things/ and
    # art/things_real/, packed by tools/make_art_wad.py into the committed
    # art/cute-art.wad and art/real-art.wad. So they show without running this
    # script, and in the real world they replace Doom's own zombiemen.
    things = os.path.join(ROOT, "art", "things")
    for look, folder in (("cute", things), ("real", things_real)):
        for name, img in sprites[look].items():
            if name[:4] in ("POSS", "SPOS"):
                img.save(os.path.join(folder, name + ".png"))

    sounds = SOUNDS()
    for name, s in sounds.items():
        save_wav(s, f"sounds/{name}.wav")

    for look in LOOKS:
        lumps = []
        lumps.append(("S_START", b""))
        for name, img in sorted(sprites[look].items()):
            lumps.append((name, W.encode_picture(img, q)))
        lumps.append(("S_END", b""))
        textures = []
        lumps.append(("P_START", b""))
        for n, img in walls[look].items():
            lumps.append((n, W.encode_picture(img, q, left=0, top=0)))
        lumps.append(("P_END", b""))
        for n, img in walls[look].items():
            textures.append((n, img.width, img.height, [(n, 0, 0)]))
        for doom_name, ours in STAND_IN.items():
            img = walls[look][ours]
            textures.append((doom_name, img.width, img.height, [(ours, 0, 0)]))
        pnames, tex1 = W.texture_lumps(textures)
        lumps += [("PNAMES", pnames), ("TEXTURE1", tex1)]
        lumps.append(("F_START", b""))
        for n, img in flats[look].items():
            lumps.append((n, W.encode_flat(img, q)))
        for doom_name, ours in FLAT_STAND_IN.items():
            lumps.append((doom_name, W.encode_flat(flats[look][ours], q)))
        lumps.append(("F_END", b""))
        if look == "cute":
            for name, s in sounds.items():
                lumps.append((name, W.encode_sound(to_u8(s))))
        W.write_wad(os.path.join(OUT, f"c2-{look}.wad"), lumps)
        sheets[look] = sprites[look]
    print("sprites", len(sprites["cute"]), "weapons", len(weapons), "faces", len(faces),
          "sounds", len(sounds))
    return sprites, weapons, faces, walls, flats


if __name__ == "__main__":
    main()
