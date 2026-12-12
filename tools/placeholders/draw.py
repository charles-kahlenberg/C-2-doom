"""Two looks from one drawing, as ROADMAP.md asks:

  cute — a kid's drawing: white paper, thick wobbly black outlines, colored
         pencil scribbled over each shape, missing spots here and there.
  real — the same shapes, filled with grimy, shaded, desaturated color,
         thin dark outlines, dirt and blood.

An asset is a list of parts in Doom-pixel coordinates. Each part has a shape
and two colors (cute, real). render() draws them in order at SS times the
size, then scales down. Everything is seeded, so a re-run gives the same art.
"""
import math
import random
from PIL import Image, ImageDraw, ImageFilter

SS = 4                         # supersampling factor
PAPER = (247, 243, 231)
INK = (16, 12, 10)
DARK = (38, 28, 22)


def P(kind, geom, cute=None, real=None, **kw):
    d = dict(kind=kind, geom=geom, cute=cute, real=real)
    d.update(kw)
    return d


def poly(pts, cute, real=None, **kw):
    return P("poly", pts, cute, real or cute, **kw)


def ell(cx, cy, rx, ry, cute, real=None, **kw):
    return P("ell", (cx, cy, rx, ry), cute, real or cute, **kw)


def rect(x0, y0, x1, y1, cute, real=None, **kw):
    return poly([(x0, y0), (x1, y0), (x1, y1), (x0, y1)], cute, real, **kw)


def ink(pts, w=1.0, **kw):
    """Detail lines (eyes, mouths, seams): black in cute, dark brown in real."""
    return P("ink", pts, w=w, **kw)


def dot(x, y, r=0.7, **kw):
    return P("dot", (x, y, r), **kw)


def stroke(pts, w, cute, real=None, **kw):
    """A thick colored line (a string, a stick)."""
    return P("stroke", pts, cute, real or cute, w=w, **kw)


# ---------------------------------------------------------------- geometry
def _densify(pts, step):
    out = []
    n = len(pts)
    for i in range(n):
        (x0, y0), (x1, y1) = pts[i], pts[(i + 1) % n]
        seg = max(1, int(math.hypot(x1 - x0, y1 - y0) / step))
        for k in range(seg):
            t = k / seg
            out.append((x0 + (x1 - x0) * t, y0 + (y1 - y0) * t))
    return out


def _wobble(pts, amp, rng, closed=True):
    if amp <= 0:
        return pts
    n = len(pts)
    # smooth noise: a few random sine waves along the outline
    waves = [(rng.uniform(1, 4), rng.uniform(0, 6.28), rng.uniform(.3, 1)) for _ in range(3)]
    cx = sum(p[0] for p in pts) / n
    cy = sum(p[1] for p in pts) / n
    out = []
    for i, (x, y) in enumerate(pts):
        t = i / max(1, n) * 6.28
        off = sum(a * math.sin(f * t * 3 + ph) for f, ph, a in waves) / 2 * amp
        off += rng.uniform(-.25, .25) * amp
        dx, dy = x - cx, y - cy
        d = math.hypot(dx, dy) or 1
        out.append((x + dx / d * off, y + dy / d * off))
    return out


def _shape_pts(part, rng, amp):
    if part["kind"] == "ell":
        cx, cy, rx, ry = part["geom"]
        n = max(16, int((rx + ry) * 3))
        pts = [(cx + rx * math.cos(a), cy + ry * math.sin(a))
               for a in (2 * math.pi * i / n for i in range(n))]
    else:
        pts = _densify(part["geom"], 1.5)
    return _wobble(pts, amp, rng)


def _sc(pts):
    return [(x * SS, y * SS) for x, y in pts]


def _lerp(c, d, t):
    return tuple(int(c[i] + (d[i] - c[i]) * t) for i in range(3))


# ---------------------------------------------------------------- render
def render(parts, size, look, seed=1, outline=1.6, scribble=1.0):
    """parts → RGBA image of `size` (Doom pixels). look = 'cute' or 'real'."""
    rng = random.Random(seed)
    W, H = size[0] * SS, size[1] * SS
    img = Image.new("RGBA", (W, H), (0, 0, 0, 0))
    cute = look == "cute"
    amp = .55 if cute else .12
    for part in parts:
        k = part["kind"]
        if k in ("ink", "dot"):
            continue
        prng = random.Random(rng.random())
        if k == "stroke":
            col = part["cute"] if cute else part["real"]
            w = part["w"] * SS
            d = ImageDraw.Draw(img)
            pts = _sc(part["geom"])
            if cute:
                d.line(pts, fill=INK + (255,), width=int(w + outline * SS * 1.2), joint="curve")
                d.line(pts, fill=_lerp(PAPER, col, .75) + (255,), width=int(w), joint="curve")
            else:
                d.line(pts, fill=_lerp(col, DARK, .45) + (255,), width=int(w + SS), joint="curve")
                d.line(pts, fill=col + (255,), width=int(w), joint="curve")
            continue
        pts = _sc(_shape_pts(part, prng, amp))
        mask = Image.new("L", (W, H), 0)
        ImageDraw.Draw(mask).polygon(pts, fill=255)
        if cute:
            layer = _cute_fill(mask, part["cute"], prng, scribble, part.get("solid", False))
            img.alpha_composite(layer)
            ow = part.get("ow", outline)
            if ow > 0:
                ImageDraw.Draw(img).line(pts + pts[:1], fill=INK + (255,), width=max(1, int(ow * SS)), joint="curve")
        else:
            if part["real"] is None:
                part = dict(part, real=(30, 28, 26))
            layer = _real_fill(mask, part["real"], prng, part)
            img.alpha_composite(layer)
            ImageDraw.Draw(img).line(pts + pts[:1], fill=_lerp(part["real"], DARK, .7) + (255,),
                                     width=max(1, int(.8 * SS)), joint="curve")
    d = ImageDraw.Draw(img)
    for part in parts:
        col = (INK if cute else DARK) + (255,)
        if part.get("col"):
            col = tuple(part["col"]) + (255,)
        if part["kind"] == "ink":
            w = part["w"] * (1 if cute else .8)
            d.line(_sc(part["geom"]), fill=col, width=max(1, int(w * SS)), joint="curve")
        elif part["kind"] == "dot":
            x, y, r = part["geom"]
            d.ellipse((x * SS - r * SS, y * SS - r * SS, x * SS + r * SS, y * SS + r * SS), fill=col)
    return img.resize(size, Image.BOX)


def _cute_fill(mask, color, rng, amount, solid):
    W, H = mask.size
    layer = Image.new("RGBA", (W, H), PAPER + (255,))
    if color is None:
        layer.putalpha(mask)
        return layer
    if solid:
        layer = Image.new("RGBA", (W, H), _lerp(PAPER, color, .9) + (255,))
        layer.putalpha(mask)
        return layer
    d = ImageDraw.Draw(layer)
    ang = rng.uniform(.45, 1.1) * rng.choice([1, -1])
    dx, dy = math.cos(ang), math.sin(ang)
    gap = 1.25 * SS
    diag = W + H
    n = int(2 * diag / gap)
    for i in range(n):
        if rng.random() > .86 * amount:
            continue                      # a spot the kid missed
        off = (i - n / 2) * gap + rng.uniform(-.4, .4) * SS
        cx, cy = W / 2 - dy * off, H / 2 + dx * off
        x0, y0 = cx - dx * diag, cy - dy * diag
        x1, y1 = cx + dx * diag, cy + dy * diag
        shade = _lerp(color, (0, 0, 0), rng.uniform(0, .12))
        d.line((x0, y0, x1, y1), fill=shade + (255,), width=int(rng.uniform(.8, 1.15) * SS))
    # a few back-and-forth zigzags on top, like pressing harder
    for _ in range(3):
        x, y = rng.uniform(0, W), rng.uniform(0, H)
        pts = [(x + rng.uniform(-6, 6) * SS, y + rng.uniform(-6, 6) * SS) for _ in range(6)]
        d.line(pts, fill=_lerp(color, (0, 0, 0), .15) + (255,), width=int(.9 * SS))
    grown = mask.filter(ImageFilter.MaxFilter(3))   # strokes poke past the line a bit
    layer.putalpha(grown)
    paper = Image.new("RGBA", (W, H), PAPER + (255,))
    paper.putalpha(mask)
    paper.alpha_composite(layer)
    return paper


def _real_fill(mask, color, rng, part):
    W, H = mask.size
    small = (max(1, W // SS), max(1, H // SS))
    noise = Image.effect_noise(small, 40).resize((W, H), Image.NEAREST)
    base = Image.new("RGB", (W, H), color)
    dark = Image.new("RGB", (W, H), _lerp(color, (0, 0, 0), .55))
    # shading: edges and lower parts darker
    edge = mask.filter(ImageFilter.GaussianBlur(2.2 * SS))
    shade = Image.eval(edge, lambda v: 255 - v)
    grad = Image.linear_gradient("L").resize((W, H))
    grad = Image.eval(grad, lambda v: v // 3)
    from PIL import ImageChops
    shade = ImageChops.add(shade, grad)
    shade = ImageChops.add(shade, Image.eval(noise, lambda v: max(0, v - 110)))
    out = Image.composite(dark, base, shade)
    # grime spots
    d = ImageDraw.Draw(out)
    for _ in range(int(W * H / (SS * SS) / 60)):
        x, y = rng.uniform(0, W), rng.uniform(0, H)
        r = rng.uniform(.4, 1.2) * SS
        d.ellipse((x - r, y - r, x + r, y + r), fill=_lerp(color, (25, 20, 15), rng.uniform(.3, .7)))
    out = out.convert("RGBA")
    out.putalpha(mask)
    if part.get("blood"):
        bl = Image.new("RGBA", (W, H), (0, 0, 0, 0))
        bd = ImageDraw.Draw(bl)
        for _ in range(part["blood"]):
            x, y = rng.uniform(.2, .8) * W, rng.uniform(.2, .8) * H
            for _ in range(5):
                r = rng.uniform(.6, 2.2) * SS
                ox, oy = rng.uniform(-3, 3) * SS, rng.uniform(-3, 3) * SS
                bd.ellipse((x + ox - r, y + oy - r, x + ox + r, y + oy + r),
                           fill=(rng.randint(100, 150), 8, 6, 255))
        clip = Image.new("L", (W, H), 0)
        clip.paste(bl.getchannel("A"), (0, 0))
        from PIL import ImageChops
        bl.putalpha(ImageChops.multiply(clip, mask))
        out.alpha_composite(bl)
    return out


# ---------------------------------------------------------------- helpers
def sheet(images, scale=3, bg=(90, 90, 100)):
    """Contact sheet for checking the art by eye."""
    w = sum(i.width for i in images) + 4 * (len(images) + 1)
    h = max(i.height for i in images) + 8
    s = Image.new("RGBA", (w, h), bg + (255,))
    x = 4
    for i in images:
        s.alpha_composite(i, (x, h - 4 - i.height))
        x += i.width + 4
    return s.resize((w * scale, h * scale), Image.NEAREST)


def transform(img, angle=0, dx=0, dy=0, sx=1.0, sy=1.0, size=None):
    """Rotate/scale/shift a finished sprite (for death and pain frames)."""
    size = size or img.size
    im = img
    if sx != 1 or sy != 1:
        im = im.resize((max(1, int(im.width * sx)), max(1, int(im.height * sy))), Image.NEAREST)
    if angle:
        im = im.rotate(angle, resample=Image.NEAREST, expand=True)
    out = Image.new("RGBA", size, (0, 0, 0, 0))
    out.alpha_composite(im, (int((size[0] - im.width) / 2 + dx), int(size[1] - im.height + dy)))
    return out
