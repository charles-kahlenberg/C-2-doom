"""Placeholder characters, items and weapons, drawn as lists of parts for
draw.render(). Every colour pair is (cute, real): the cute colour is the
colored pencil, the real one is the grimy version shown during slips.

None of this is meant to stay. It's here so the game can be played and tested
with things that look like our game instead of Doom's, until real art exists.
"""
from draw import poly, ell, rect, ink, dot, stroke

SKIN = ((236, 196, 160), (176, 132, 104))
BLACK = ((45, 45, 50), (24, 22, 22))


def _c(pair):
    return dict(cute=pair[0], real=pair[1])


def P(kind, *a, col, **kw):
    f = {"poly": poly, "ell": ell, "rect": rect}[kind]
    return f(*a, col[0], col[1], **kw)


# ---------------------------------------------------------------- people
# A person is drawn in a 48x64 box with feet at y=62, facing the player.
# pose: leg = -1..1 (stride), arms = 'down' | 'aim' | 'throw0' | 'throw1' |
# 'up', face = 'ok' | 'mad' | 'ow' | 'dead', flash = muzzle flash.
PEOPLE = {
    # student (POSS, the common enemy): school sweater and a backpack; cute
    # holds a toy water pistol, real a pistol. Same look as on the title.
    "student": dict(shirt=((200, 50, 50), (70, 30, 30)), pants=((200, 180, 130), (60, 56, 46)),
                    hat="hair", hatcol=((60, 40, 30), (40, 30, 24)), straps=True,
                    gun=((90, 210, 120), (30, 30, 32)), w=.9, h=1.0, blood=3),
    "student_hoodie": dict(shirt=((90, 160, 220), (48, 54, 64)), pants=((60, 70, 120), (32, 34, 42)),
                           hat="hair", hatcol=((230, 190, 90), (110, 90, 50)), straps=True,
                           gun=((90, 210, 120), (30, 30, 32)), w=.9, h=1.0, blood=3),
    # teacher (SPOS, the tougher one): tweed jacket, tie, glasses, graying
    # hair, carries a ruler; cute a big cork gun, real a shotgun-dark gun.
    "teacher": dict(shirt=((170, 120, 80), (70, 58, 46)), pants=((110, 90, 70), (40, 36, 32)),
                    hat="hair", hatcol=((150, 150, 150), (96, 92, 88)), tie=((60, 80, 170), (60, 20, 20)),
                    glasses=True, ruler=True, gun=((220, 60, 60), (28, 28, 30)), w=1.05, h=1.0, blood=2),
    "teacher_cardigan": dict(shirt=((200, 90, 130), (74, 50, 56)), pants=((70, 70, 90), (34, 32, 36)),
                             hat="hair", hatcol=((120, 70, 40), (60, 44, 34)), bun=True,
                             glasses=True, ruler=True, gun=((220, 60, 60), (28, 28, 30)), w=1.05, h=1.0, blood=2),
    # scientist: lab coat, goggles, throws flasks
    "scientist": dict(shirt=((205, 235, 250), (170, 172, 160)), pants=((120, 110, 100), (60, 56, 50)),
                      hat="hair", hatcol=((150, 100, 60), (70, 56, 46)), goggles=True, coat=True,
                      gun=None, w=1.0, h=1.0, blood=4),
    # dean: the final boss stand-in. A made-up cartoon dean in a suit and a
    # graduation cap. On purpose this is nobody in particular.
    "dean": dict(shirt=((170, 50, 60), (40, 36, 44)), pants=((120, 40, 40), (30, 28, 34)),
                 hat="mortarboard", hatcol=((30, 30, 30), (14, 14, 14)), tie=((250, 210, 40), (110, 20, 24)),
                 glasses=True, gun=None, scroll=True, w=1.25, h=1.0, blood=5),
}


def person(kind, leg=0.0, arms="down", face="ok", flash=False):
    s = PEOPLE[kind]
    W = s["w"]
    cx = 24
    p = []

    def X(x):          # widen around the middle for bigger people
        return cx + (x - cx) * W
    pants, shirt = s["pants"], s["shirt"]
    shoe = ((50, 40, 40), (22, 18, 16))
    # legs (stride: one leg forward = lower and wider)
    for side, ph in ((-1, leg), (1, -leg)):
        x = X(cx + side * 4.5)
        lift = max(0, ph) * 3
        p.append(P("poly", [(x - 3 * W + ph * 2, 42), (x + 3 * W + ph * 2, 42),
                            (x + 3 * W + ph * 3, 61 - lift), (x - 3 * W + ph * 3, 61 - lift)], col=pants))
        p.append(P("ell", x + ph * 3 + side, 61 - lift, 4.5 * W, 2.2, col=shoe))
    # coat tails behind the body
    if s.get("coat"):
        p.append(P("poly", [(X(13), 24), (X(35), 24), (X(37), 50), (X(11), 50)], col=shirt))
    # body
    p.append(P("poly", [(X(14), 23), (X(34), 23), (X(33), 44), (X(15), 44)], col=shirt, blood=s["blood"]))
    if s.get("vest"):
        p.append(P("poly", [(X(16), 25), (X(32), 25), (X(31), 41), (X(17), 41)], col=s["vest"]))
    if s.get("tie"):
        p.append(P("poly", [(23, 24), (25, 24), (26, 36), (24, 39), (22, 36)], col=s["tie"]))
    if s.get("badge"):
        p.append(P("rect", X(27), 27, X(30), 30, col=((250, 210, 40), (130, 116, 60))))
    if s.get("coat"):
        p.append(ink([(24, 24), (24, 44)], .6))
        p.append(P("rect", X(27), 28, X(31), 31, col=((240, 120, 160), (120, 110, 100))))  # pocket pen
    if s.get("straps"):      # backpack straps over the shoulders
        for x in (18, 30):
            p.append(stroke([(x, 23), (x, 36)], 1.4, (50, 50, 60), (24, 24, 26)))
    # arms
    arm = shirt
    hand = SKIN
    L, R = X(10), X(38)
    if arms == "down":
        p += [P("poly", [(X(14), 24), (X(10), 26), (X(10), 40), (X(14), 40)], col=arm),
              P("poly", [(X(34), 24), (X(38), 26), (X(38), 40), (X(34), 40)], col=arm),
              P("ell", L + 2, 41, 2.6, 2.6, col=hand), P("ell", R - 2, 41, 2.6, 2.6, col=hand)]
        if s.get("ruler"):    # held down by the side
            p.append(P("rect", R - 3.2, 35, R - 0.7, 52, col=((240, 210, 90), (120, 100, 60)), ow=.8))
    elif arms == "aim":
        # both arms forward holding the gun at chest height (seen from the front)
        p += [P("poly", [(X(14), 24), (X(11), 27), (X(20), 34), (X(22), 31)], col=arm),
              P("poly", [(X(34), 24), (X(37), 27), (X(28), 34), (X(26), 31)], col=arm),
              P("ell", 24, 32, 3.5, 2.8, col=hand)]
        if s.get("gun"):
            p.append(P("rect", 21.5, 27, 26.5, 34, col=s["gun"]))
            p.append(P("ell", 24, 29, 1.8, 1.8, col=BLACK))
        if flash:
            p.append(P("poly", [(24, 18), (27, 24), (33, 22), (28, 27), (31, 31), (24, 28), (17, 31), (20, 27),
                                (15, 22), (21, 24)], col=((255, 230, 70), (255, 200, 80)), solid=True, ow=1))
    elif arms in ("throw0", "throw1", "up"):
        hi = arms != "throw1"
        p += [P("poly", [(X(14), 24), (X(10), 26), (X(10), 40), (X(14), 40)], col=arm),
              P("ell", L + 2, 41, 2.6, 2.6, col=hand)]
        if hi:
            p += [P("poly", [(X(34), 26), (X(37), 23), (X(41), 8), (X(38), 7)], col=arm),
                  P("ell", X(40), 6, 2.8, 2.8, col=hand)]
            if s.get("ruler"):
                p.append(P("rect", 40, -6, 42.5, 8, col=((240, 210, 90), (120, 100, 60)), ow=.8))
            elif s.get("scroll"):
                p.append(P("rect", X(38), -3 + 6, X(42), 6, col=((250, 240, 200), (200, 190, 160))))
            elif kind == "scientist":
                p += _flask(X(40), 1, small=True)
        else:
            p += [P("poly", [(X(34), 24), (X(37), 26), (X(31), 34), (X(28), 32)], col=arm),
                  P("ell", X(29), 34, 2.8, 2.8, col=hand)]
    # head
    hy = 13
    p.append(P("ell", cx, hy, 7.5, 8, col=SKIN))
    hat, hc = s["hat"], s["hatcol"]
    if hat == "cap":
        p += [P("poly", [(cx - 7, hy - 3), (cx + 7, hy - 3), (cx + 6, hy - 9), (cx - 6, hy - 9)], col=hc),
              P("rect", cx - 8.5, hy - 4, cx + 9, hy - 2, col=BLACK)]
    elif hat == "helmet":
        p.append(P("poly", [(cx - 9, hy - 1), (cx + 9, hy - 1), (cx + 7, hy - 9), (cx, hy - 11), (cx - 7, hy - 9)], col=hc))
    elif hat == "hair":
        p += [P("ell", cx - 6, hy - 4, 3.5, 4, col=hc), P("ell", cx + 6, hy - 4, 3.5, 4, col=hc),
              P("ell", cx, hy - 7, 6, 3, col=hc)]
        if s.get("bun"):
            p.append(P("ell", cx, hy - 11, 4, 3.5, col=hc))
    elif hat == "mortarboard":
        p += [P("rect", cx - 6, hy - 9, cx + 6, hy - 4, col=hc),
              P("poly", [(cx - 12, hy - 9), (cx, hy - 13), (cx + 12, hy - 9), (cx, hy - 6)], col=hc),
              ink([(cx + 9, hy - 9), (cx + 11, hy - 1)], .8, col=(220, 180, 40))]
    # face
    ey = hy + 1
    if face == "dead":
        for ex in (cx - 3, cx + 3):
            p += [ink([(ex - 1.3, ey - 1.3), (ex + 1.3, ey + 1.3)], .6), ink([(ex - 1.3, ey + 1.3), (ex + 1.3, ey - 1.3)], .6)]
        p.append(ink([(cx - 2, hy + 5), (cx + 2, hy + 5)], .6))
    else:
        if s.get("goggles"):
            p += [P("ell", cx - 3, ey, 2.4, 2.2, col=((150, 220, 140), (90, 110, 80))),
                  P("ell", cx + 3, ey, 2.4, 2.2, col=((150, 220, 140), (90, 110, 80)))]
        if s.get("glasses"):
            p += [P("ell", cx - 3, ey, 2.4, 2.0, col=((235, 235, 245), (150, 150, 140)), ow=.8),
                  P("ell", cx + 3, ey, 2.4, 2.0, col=((235, 235, 245), (150, 150, 140)), ow=.8)]
        p += [dot(cx - 3, ey, .8), dot(cx + 3, ey, .8)]
        if face in ("mad", "ow"):
            p += [ink([(cx - 5, ey - 3), (cx - 1.5, ey - 2)], .6), ink([(cx + 5, ey - 3), (cx + 1.5, ey - 2)], .6)]
        if face == "ow":
            p.append(P("ell", cx, hy + 5, 1.8, 1.6, col=((120, 30, 30), (70, 14, 12))))
        elif face == "mad":
            p.append(ink([(cx - 2.5, hy + 5), (cx + 2.5, hy + 5)], .7))
        else:
            p.append(ink([(cx - 2.5, hy + 4), (cx, hy + 5.2), (cx + 2.5, hy + 4)], .6))
    if s.get("tie") is None and kind == "dean":
        pass
    return p


# ---------------------------------------------------------------- animals
def dog(leg=0.0, mouth="shut", face="ok"):
    """The lab's experiment dog: a happy puppy (cute) / a stitched-up hound
    (real). 64x44 box, feet at y=42, side view."""
    fur = ((200, 150, 90), (120, 96, 80))
    spot = ((120, 80, 40), (150, 40, 40))
    p = []
    for i, (x, ph) in enumerate(((16, leg), (22, -leg), (42, -leg), (48, leg))):
        p.append(P("poly", [(x - 2.5, 28), (x + 2.5, 28), (x + 2.5 + ph * 3, 41), (x - 2.5 + ph * 3, 41)], col=fur))
        p.append(P("ell", x + ph * 3 + 1, 41.5, 3.5, 1.6, col=BLACK))
    p.append(P("ell", 32, 25, 20, 9, col=fur, blood=4))
    p.append(P("ell", 28, 22, 6, 4, col=spot))
    p.append(stroke([(12, 22), (7, 15), (5, 10)], 2.4, fur[0], fur[1]))      # tail
    if True:
        p.append(ink([(30, 19), (31, 31)], .5, col=None))    # stitches line (shows in both looks)
    # head
    hx, hy = 52, 17
    p.append(P("ell", hx, hy, 8, 7, col=fur))
    p.append(P("ell", hx + 7, hy + 2, 4.5, 3.2, col=fur))            # snout
    p.append(P("ell", hx - 4, hy - 1, 3, 6.5, col=spot))             # floppy ear
    p.append(dot(hx + 11, hy + 1, 1.1))
    if face == "dead":
        p += [ink([(hx, hy - 3), (hx + 3, hy)], .6), ink([(hx, hy), (hx + 3, hy - 3)], .6)]
    else:
        p.append(dot(hx + 2, hy - 2, .9))
    if mouth == "open":
        p.append(P("poly", [(hx + 3, hy + 4), (hx + 12, hy + 4), (hx + 9, hy + 9), (hx + 4, hy + 8)],
                   col=((200, 60, 70), (100, 10, 14))))
        p += [P("poly", [(hx + 5, hy + 4), (hx + 6, hy + 6), (hx + 7, hy + 4)], col=((255, 255, 255), (220, 210, 170)), ow=.5),
              P("poly", [(hx + 8, hy + 4), (hx + 9, hy + 6), (hx + 10, hy + 4)], col=((255, 255, 255), (220, 210, 170)), ow=.5)]
    elif mouth == "tongue":
        p.append(P("ell", hx + 8, hy + 6, 1.8, 2.6, col=((240, 120, 140), (140, 40, 50))))
    return p


def creature(phase=0.0, mouth="shut", face="ok"):
    """Floor 3's mini-boss: the lab's big experiment. A jelly blob with too
    many eyes and two tentacle arms. 64x80 box, bottom at y=78."""
    body = ((110, 200, 90), (160, 100, 96))   # Doom's palette has few purples, so green
    p = []
    import math
    sway = math.sin(phase * 3.14) * 3
    for side in (-1, 1):
        x0 = 32 + side * 18
        pts = [(x0, 40), (x0 + side * 8, 46 + sway * side), (x0 + side * 12, 58), (x0 + side * 9, 70 - sway)]
        p.append(stroke(pts, 4.5, body[0], body[1]))
    p.append(P("poly", [(10, 78), (54, 78), (58, 55), (52, 26), (40, 12), (24, 12), (12, 26), (6, 55)],
               col=body, blood=6))
    p.append(P("ell", 32, 72, 26, 6, col=((70, 150, 60), (110, 60, 60))))
    eyes = [(22, 26, 5), (40, 24, 6), (31, 37, 4), (17, 42, 3), (46, 40, 3.5)]
    for x, y, r in eyes:
        p.append(P("ell", x, y, r, r, col=((255, 255, 240), (220, 210, 150))))
        if face == "dead":
            p += [ink([(x - r * .5, y - r * .5), (x + r * .5, y + r * .5)], .6), ink([(x - r * .5, y + r * .5), (x + r * .5, y - r * .5)], .6)]
        else:
            p.append(dot(x + r * .2, y + r * .2, r * .4))
    if mouth == "open":
        p.append(P("ell", 32, 55, 12, 7, col=((90, 20, 50), (60, 6, 10))))
        for tx in range(23, 42, 4):
            p.append(P("poly", [(tx, 49), (tx + 2, 53), (tx + 4, 49)], col=((255, 255, 255), (210, 200, 160)), ow=.5))
    else:
        p.append(ink([(22, 54), (27, 57), (32, 54), (37, 57), (42, 54)], .9))
    return p


# ---------------------------------------------------------------- items
def _flask(x, y, small=False):
    s = .55 if small else 1
    glass = ((210, 240, 250), (150, 170, 150))
    goo = ((120, 230, 90), (120, 200, 40))
    return [P("poly", [(x - 1.5 * s, y - 6 * s), (x + 1.5 * s, y - 6 * s), (x + 1.5 * s, y - 2 * s), (x + 5 * s, y + 5 * s),
                       (x - 5 * s, y + 5 * s), (x - 1.5 * s, y - 2 * s)], col=glass),
            P("poly", [(x - 3.8 * s, y + 3 * s), (x + 3.8 * s, y + 3 * s), (x + 5 * s, y + 5 * s), (x - 5 * s, y + 5 * s)], col=goo),
            P("rect", x - 2 * s, y - 8 * s, x + 2 * s, y - 6 * s, col=((200, 120, 60), (100, 70, 50)))]


def flask(frame):
    import math
    # tumbling: shift the drawing so it reads as spinning
    p = _flask(8, 9)
    return p if frame == 0 else [dict(q) for q in p]


def slime(frame):
    c = ((140, 230, 90), (110, 160, 50))
    if frame == 0:
        return [P("ell", 10, 8, 8, 6, col=c), P("ell", 6, 6, 2, 1.5, col=((220, 255, 200), (190, 220, 150)))]
    return [P("ell", 10, 9, 9, 5, col=c), P("ell", 3, 4, 2, 2, col=c), P("ell", 17, 4, 1.6, 1.6, col=c)]


def candy(frame):
    """Wrapped candy, the slingshot ammo and the +1 health pickup."""
    import math
    a = frame * math.pi / 4
    cx, cy = 8, 8
    dx, dy = math.cos(a), math.sin(a)
    wrap = ((250, 80, 110), (150, 40, 50))
    end = ((255, 200, 60), (160, 130, 60))
    def at(t, n):
        return (cx + dx * t - dy * n, cy + dy * t + dx * n)
    return [P("poly", [at(4, 0), at(8, -3.5), at(8, 3.5)], col=end),
            P("poly", [at(-4, 0), at(-8, -3.5), at(-8, 3.5)], col=end),
            P("ell", cx, cy, 4.5, 4.5, col=wrap),
            ink([at(-2, -2), at(2, 2)], .6, col=(255, 255, 255))]


ITEMS = {}


def item(name):
    def deco(f):
        ITEMS[name] = f
        return f
    return deco


@item("STIM")       # juice box (+10 health)
def juicebox():
    return [P("rect", 3, 4, 13, 17, col=((250, 150, 40), (150, 110, 60))),
            P("ell", 8, 11, 3, 3, col=((240, 60, 60), (110, 40, 30))),
            stroke([(10, 4), (11, 0)], 1.2, (240, 240, 255), (180, 180, 180))]


@item("MEDI")       # lunchbox (+25 health)
def lunchbox():
    return [P("rect", 2, 6, 28, 22, col=((80, 170, 230), (90, 96, 100))),
            stroke([(10, 6), (10, 2), (20, 2), (20, 6)], 1.4, (60, 60, 60), (40, 40, 40)),
            P("rect", 12, 11, 18, 17, col=((240, 60, 60), (130, 30, 30)))]


@item("CLIP")       # small candy bag
def candybag():
    return [P("poly", [(2, 5), (10, 5), (11, 14), (1, 14)], col=((240, 120, 200), (140, 110, 90))),
            ink([(3, 5), (6, 3), (9, 5)], .6), P("ell", 6, 10, 1.6, 1.6, col=((255, 230, 60), (180, 150, 60)))]


@item("AMMO")       # candy jar
def candyjar():
    p = [P("rect", 4, 4, 26, 18, col=((220, 240, 255), (150, 160, 150))),
         P("rect", 3, 2, 27, 5, col=((240, 80, 80), (100, 50, 40)))]
    for i, (x, y) in enumerate([(8, 13), (14, 14), (20, 13), (11, 9), (17, 9), (23, 10)]):
        c = [((250, 80, 110), (140, 50, 50)), ((90, 200, 90), (80, 110, 60)), ((255, 210, 50), (170, 140, 60))][i % 3]
        p.append(P("ell", x, y, 2.5, 2.5, col=c))
    return p


@item("SHEL")       # bubble soap bottle (bubble blower ammo)
def soap():
    return [P("rect", 4, 5, 12, 16, col=((150, 210, 255), (110, 130, 140))),
            P("rect", 6, 2, 10, 5, col=((250, 120, 200), (90, 80, 80))),
            P("ell", 13, 4, 2, 2, col=((220, 240, 255), (170, 180, 180)), ow=.6)]


@item("SBOX")       # big soap jug
def soapjug():
    return [P("rect", 3, 4, 29, 15, col=((150, 210, 255), (110, 130, 140))),
            P("rect", 20, 1, 26, 4, col=((250, 120, 200), (90, 80, 80))),
            P("ell", 10, 9, 3, 3, col=((255, 255, 255), (170, 180, 180)), ow=.6)]


@item("CELL")       # water bottle (super soaker ammo)
def bottle():
    return [P("rect", 5, 6, 15, 18, col=((120, 190, 255), (80, 110, 130))),
            P("rect", 7, 2, 13, 6, col=((40, 90, 200), (40, 50, 60)))]


@item("CELP")       # water jug
def jug():
    return [P("rect", 3, 6, 29, 22, col=((120, 190, 255), (80, 110, 130))),
            P("rect", 12, 2, 20, 6, col=((40, 90, 200), (40, 50, 60))),
            stroke([(24, 9), (29, 9), (29, 16)], 1.6, (40, 90, 200), (40, 50, 60))]


@item("ROCK")       # one water balloon
def balloon():
    return [P("ell", 6, 9, 5, 6, col=((255, 90, 120), (90, 100, 70))),
            P("poly", [(5, 15), (7, 15), (6, 17)], col=((255, 90, 120), (90, 100, 70)))]


@item("BROK")       # bag of water balloons
def balloonbag():
    return [P("ell", 8, 12, 6, 6, col=((255, 90, 120), (90, 100, 70))),
            P("ell", 17, 11, 6, 6, col=((90, 200, 255), (80, 90, 70))),
            P("ell", 25, 12, 5, 6, col=((255, 220, 60), (100, 100, 70)))]


@item("BPAK")       # school backpack (more max ammo)
def backpack():
    return [P("rect", 3, 4, 21, 24, col=((240, 90, 60), (80, 70, 50))),
            P("rect", 6, 14, 18, 22, col=((250, 180, 60), (70, 60, 44))),
            stroke([(8, 4), (8, 1), (16, 1), (16, 4)], 1.5, (60, 60, 60), (40, 40, 40))]


@item("SHOT")       # super soaker pickup (Doom's shotgun spot)
def soaker_pickup():
    return [P("rect", 4, 6, 50, 12, col=((60, 200, 90), (60, 60, 60))),
            P("ell", 26, 5, 7, 5, col=((255, 140, 40), (70, 60, 50))),
            P("rect", 12, 12, 17, 19, col=((250, 210, 40), (50, 40, 30)))]


@item("MGUN")       # bubble blower pickup (chaingun spot)
def blower_pickup():
    return [P("rect", 6, 8, 36, 16, col=((250, 120, 200), (50, 50, 54))),
            P("ell", 44, 11, 6, 6, col=((150, 230, 255), (70, 70, 74)), ow=1),
            P("rect", 14, 16, 19, 23, col=((90, 200, 255), (40, 40, 40)))]


@item("LAUN")       # bucket of water balloons (launcher spot)
def bucket():
    return [P("poly", [(4, 8), (28, 8), (25, 26), (7, 26)], col=((80, 150, 240), (80, 84, 80))),
            P("ell", 11, 7, 4.5, 4, col=((255, 90, 120), (60, 70, 50))),
            P("ell", 20, 6, 4.5, 4, col=((255, 220, 60), (60, 70, 50)))]


@item("CSAW")       # candy cane pickup (chainsaw spot)
def cane_pickup():
    p = [stroke([(6, 26), (30, 6), (34, 4), (38, 6), (38, 10)], 4, (255, 255, 255), (160, 160, 150))]
    for t in range(4):
        x = 9 + t * 6
        p.append(ink([(x - 1, 25 - t * 5), (x + 2, 21 - t * 5)], 1.2, col=(230, 30, 40)))
    return p


@item("PLAS")       # glow sticks (plasma gun spot)
def glow_pickup():
    return [stroke([(4, 16), (24, 6)], 3, (120, 255, 120), (230, 230, 230)),
            stroke([(8, 18), (28, 10)], 3, (255, 120, 220), (230, 230, 230))]


ITEM_SIZES = {"STIM": (16, 20), "MEDI": (30, 24), "CLIP": (12, 16), "AMMO": (30, 20), "SHEL": (16, 18),
              "SBOX": (32, 17), "CELL": (20, 20), "CELP": (32, 24), "ROCK": (12, 18), "BROK": (32, 20),
              "BPAK": (24, 26), "SHOT": (54, 21), "MGUN": (52, 24), "LAUN": (32, 28), "CSAW": (42, 28),
              "PLAS": (32, 22)}
