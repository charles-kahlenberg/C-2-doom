# Makes PLACEHOLDER art and sounds for the CUTE world (what the player's brain shows them),
# until the real cute art exists. doom1.wad itself is the real world.
#
#   python tools/make_placeholder_cute.py
#
# Writes cute.wad: every wall patch, flat, sprite and sound from doom1.wad under the same
# lump name, redrawn as a kid's drawing (ROADMAP "Two art styles"): white paper, thick black
# outlines, colored-pencil scribbles, and random flowers on walls and floors. Sounds are
# pitched up. The game layers cute.wad on top of doom1.wad and draws from it while
# Scene.cute is on.
#
# To add real cute art: open cute.wad in SLADE and replace a lump with one of the same name.
# Re-running this script OVERWRITES cute.wad, so only re-run it before real art has gone in.
# Standard library only.
import colorsys
import random
import struct
from pathlib import Path

ROOT = Path(__file__).resolve().parent.parent
rng = random.Random(1)  # fixed seed: the same cute.wad every run


# --- WAD files ------------------------------------------------------------------------
def read_wad(path):
    data = path.read_bytes()
    count, dir_offset = struct.unpack_from("<ii", data, 4)
    lumps = []
    for i in range(count):
        offset, size, name = struct.unpack_from("<ii8s", data, dir_offset + i * 16)
        lumps.append((name.rstrip(b"\0").decode(), data[offset:offset + size]))
    return lumps


def write_wad(path, lumps):
    body, directory = bytearray(), bytearray()
    for name, data in lumps:
        directory += struct.pack("<ii8s", 12 + len(body), len(data), name.encode())
        body += data
    path.write_bytes(b"PWAD" + struct.pack("<ii", len(lumps), 12 + len(body)) + body + directory)


lumps = read_wad(ROOT / "doom1.wad")
playpal = next(data for name, data in lumps if name == "PLAYPAL")
palette = [tuple(playpal[i * 3:i * 3 + 3]) for i in range(256)]


def nearest(color):
    return min(range(256), key=lambda i: sum((a - b) ** 2 for a, b in zip(palette[i], color)))


# --- Colors ---------------------------------------------------------------------------
PAPER = nearest((235, 230, 215))
INK = nearest((0, 0, 0))
SKY_BLUE = nearest((120, 170, 255))
SUN = nearest((255, 220, 40))
STEM = nearest((40, 160, 40))
# A kid's pencil box. Each Doom color gets the crayon closest in hue.
CRAYONS = {
    0.00: nearest((220, 30, 30)),    # red
    0.07: nearest((240, 130, 20)),   # orange
    0.15: nearest((250, 220, 30)),   # yellow
    0.33: nearest((40, 170, 40)),    # green
    0.60: nearest((40, 90, 230)),    # blue
    0.78: nearest((150, 50, 200)),   # purple
    0.92: nearest((250, 110, 180)),  # pink
}
PETALS = [CRAYONS[0.00], CRAYONS[0.60], CRAYONS[0.78], CRAYONS[0.92]]
BROWN = nearest((140, 80, 30))


def brightness(i):
    r, g, b = palette[i]
    return 0.3 * r + 0.59 * g + 0.11 * b


def crayon(i):
    # The pencil color for palette index i, or None if it's too gray to color in.
    h, s, v = colorsys.rgb_to_hsv(*(c / 255 for c in palette[i]))
    if s < 0.25 or v < 0.15:
        return None
    if s < 0.6 and h < 0.12:
        return BROWN  # Doom's many browns: wood, dirt, imps
    return CRAYONS[min(CRAYONS, key=lambda k: min(abs(h - k), 1 - abs(h - k)))]


DARK_LINE = 0.82   # ink where a pixel is under 82% as bright as its surroundings (higher = more lines)
CRAYON_OF = [crayon(i) for i in range(256)]
LIGHT = [brightness(i) for i in range(256)]


# --- Drawing ----------------------------------------------------------------------------
def box_blur(values, w, h, r, wrap):
    # Average of each pixel's (2r+1)x(2r+1) neighborhood, skipping see-through (None)
    # pixels. Done as a horizontal pass, then a vertical one, which is much faster.
    def one_pass(rows, w, h):
        out = []
        for row in rows:
            new = []
            for x in range(w):
                total = count = 0
                for d in range(-r, r + 1):
                    i = (x + d) % w if wrap else x + d
                    if 0 <= i < w and row[i] is not None:
                        total += row[i]
                        count += 1
                new.append(total / count if row[x] is not None and count else row[x])
            out.append(new)
        return out
    across = one_pass(values, w, h)
    down = one_pass([list(col) for col in zip(*across)], h, w)
    return [list(row) for row in zip(*down)]


def cuteify(grid, w, h, *, wrap=False, flowers=False, sky=False, outline_border=False):
    # grid[y][x] = palette index, or None where the image is see-through.
    # Returns a new grid of the same shape, drawn like a kid's drawing.
    def at(x, y):
        if wrap:
            return grid[y % h][x % w]
        return grid[y][x] if 0 <= x < w and 0 <= y < h else None

    # Ink lines go where a pixel is clearly darker than its surroundings: the seams, cracks
    # and creases Doom's artists painted dark. Comparing a small blur to a big blur ignores
    # big flat dark areas (they stay paper) and ignores single-pixel speckle.
    # Also outline where the image touches see-through (holes in a grate, a sprite's
    # silhouette). outline_border: outline the image's own edge too (sprites yes; wall
    # patches no, since their edges just meet the next patch).
    lights = [[None if p is None else LIGHT[p] for p in row] for row in grid]
    small, big = box_blur(lights, w, h, 1, wrap), box_blur(lights, w, h, 3, wrap)
    thick = [[False] * w for _ in range(h)]
    for y in range(h):
        for x in range(w):
            if grid[y][x] is None:
                continue
            if small[y][x] < big[y][x] * DARK_LINE:
                thick[y][x] = True
            for nx, ny in ((x + 1, y), (x, y + 1), (x - 1, y), (x, y - 1)):
                if at(nx, ny) is None and (outline_border or 0 <= nx < w and 0 <= ny < h):
                    thick[y][x] = True
    # Fatten every line by 1 px (down and right), like a marker instead of a pen.
    for y in reversed(range(h)):
        for x in reversed(range(w)):
            if thick[y][x]:
                for nx, ny in ((x + 1, y), (x, y + 1)):
                    if wrap:
                        nx, ny = nx % w, ny % h
                    if nx < w and ny < h and grid[ny][nx] is not None:
                        thick[ny][nx] = True

    # Pencil strokes run diagonally (x + y = constant) and wobble by a pixel every few pixels.
    jitter = [rng.randrange(2) for _ in range(64)]
    gap = 3 if outline_border else 4   # sprites get colored in more densely
    out = [[None] * w for _ in range(h)]
    for y in range(h):
        for x in range(w):
            p = grid[y][x]
            if p is None:
                continue
            hatch = (x + y + jitter[(x - y) // 5 % 64]) % gap == 0
            if sky:
                color = SKY_BLUE if hatch or (x - y) % 7 == 0 else PAPER
            else:
                pencil = CRAYON_OF[p]
                color = pencil if pencil is not None and hatch else PAPER
            out[y][x] = INK if thick[y][x] else color

    if flowers:
        for _ in range(sum(rng.randrange(3) for _ in range(max(1, w * h // 4096)))):
            draw_flower(out, w, h, rng.randrange(w), rng.randrange(h), wrap)
    if sky:
        cx, cy = w - 14, 12
        for y in range(h):
            for x in range(w):
                if (x - cx) ** 2 + (y - cy) ** 2 <= 36 and out[y][x] is not None:
                    out[y][x] = SUN
    return out


def draw_flower(out, w, h, cx, cy, wrap):
    petal = rng.choice(PETALS)
    shape = [(0, 0, SUN), (1, 0, petal), (-1, 0, petal), (0, 1, petal), (0, -1, petal),
             (0, 2, STEM), (0, 3, STEM)]
    for dx, dy, color in shape:
        x, y = cx + dx, cy + dy
        if wrap:
            x, y = x % w, y % h
        if 0 <= x < w and 0 <= y < h and out[y][x] == PAPER:
            out[y][x] = color


# --- Doom picture format (sprites and wall patches) -------------------------------------
# Header (width, height, left/top offset), one offset per column, then each column is
# "posts": [top, length, pad, pixels..., pad], ending with 255.
def posts(data, width):
    for col in range(width):
        pos = struct.unpack_from("<i", data, 8 + col * 4)[0]
        while data[pos] != 255:
            top, length = data[pos], data[pos + 1]
            yield col, top, pos + 3, length
            pos += length + 4


def cuteify_picture(data, **kwargs):
    data = bytearray(data)
    w, h = struct.unpack_from("<hh", data)
    grid = [[None] * w for _ in range(h)]
    for col, top, start, length in posts(data, w):
        for i in range(length):
            if top + i < h:
                grid[top + i][col] = data[start + i]
    out = cuteify(grid, w, h, **kwargs)
    for col, top, start, length in posts(data, w):
        for i in range(length):
            if top + i < h:
                data[start + i] = out[top + i][col]
    return bytes(data)


def cuteify_flat(data):
    grid = [list(data[y * 64:(y + 1) * 64]) for y in range(64)]
    out = cuteify(grid, 64, 64, wrap=True, flowers=True)
    return bytes(p for row in out for p in row)


def pitch_up(data):
    # DMX sound: format 3, sample rate, sample count, samples. The same samples played at
    # a higher rate sound higher and faster.
    fmt, rate = struct.unpack_from("<HH", data)
    return struct.pack("<HH", fmt, min(65535, int(rate * 1.35))) + data[4:]


# --- Build cute.wad ---------------------------------------------------------------------
out = []
section = None
for name, data in lumps:
    if name in ("P_START", "S_START", "F_START"):
        section = name[0]
        out.append((name, b""))
    elif name in ("P_END", "S_END", "F_END"):
        section = None
        out.append((name, b""))
    elif not data:
        continue  # inner markers like P1_START
    elif section == "F":
        out.append((name, cuteify_flat(data)))
    elif section == "P":
        out.append((name, cuteify_picture(data, flowers=not name.startswith("SKY"),
                                          sky=name.startswith("SKY"))))
    elif section == "S":
        out.append((name, cuteify_picture(data, outline_border=True)))
    elif name.startswith("DS") and data[:2] == b"\x03\x00":
        out.append((name, pitch_up(data)))
write_wad(ROOT / "cute.wad", out)
print(f"cute.wad: {len(out)} lumps")
