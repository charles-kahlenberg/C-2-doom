"""Builds floors.wad, the six floors of C^2 Doom, from tools/floors_layout.py.

Run from the repo root:   python tools/make_floors.py
Needs ZDBSP (the Doom node builder) on your PATH: it adds the BSP tree the
renderer walks. Windows: https://zdoom.org/files/utils/zdbsp/ ; Linux: apt install zdbsp.
Add --png to also write a top-down picture of each floor to design/floors/.

How it works: every character in the layout is a 64x64 square. Squares of the
same kind that touch become one sector (a room with one floor and ceiling
height). Wherever two different squares meet, a wall line goes between them:
one-sided against solid squares, two-sided between rooms (a step or a door).
Long runs of the same wall are merged into one line.
"""
import os, struct, subprocess, sys, tempfile
from collections import Counter, deque

sys.path.insert(0, os.path.dirname(__file__))
from floors_layout import FLOORS

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
CELL = 64

# Region kinds. floor/ceil are map units; light is 0-255; type is Doom's
# sector special (7 = slime that hurts 5 every second or so).
# Steps (- _ ~) take their ceiling from the room around them and offset the floor.
REGIONS = {
    ".": dict(floor=0, ceil=128, fflat="FLOOR4_8", cflat="CEIL3_5",  light=176, wall="STARTAN3"),
    ",": dict(floor=0, ceil=96,  fflat="FLOOR5_1", cflat="CEIL3_5",  light=144, wall="STARG3"),
    "H": dict(floor=0, ceil=192, fflat="FLOOR4_8", cflat="TLITE6_4", light=192, wall="BROWN1"),
    "o": dict(floor=0, ceil=128, fflat="FLOOR5_1", cflat="CEIL3_5",  light=96,  wall="BROWN1"),
    "x": dict(floor=0, ceil=112, fflat="FLOOR4_8", cflat="TLITE6_4", light=255, wall="STARTAN3"),
    "-": dict(step=24,  fflat="FLOOR5_1", wall="STEP2"),
    "_": dict(step=-24, fflat="FLOOR5_1", wall="STEP2"),
    "~": dict(step=-8,  fflat="NUKAGE1",  wall="STEP2", type=7),
    "D": dict(door=True),
}
SOLID = "#XK"
THINGS = {
    "P": 1, "z": 3004, "s": 9, "i": 3001, "d": 3002, "M": 3003, "N": 69, "J": 16,
    "j": 2011, "h": 2012, "k": 2007, "c": 2048, "b": 2049, "w": 2001, "B": 2002,
    "C": 2005, "r": 2046, "g": 2045, "a": 8,
}
DOOR_FACE, DOOR_TRACK, EXIT_SWITCH, STEP = "DOOR3", "DOORTRAK", "SW1STRTN", "STEP2"
CHALKBOARD = "CHALKBRD"   # art/textures/CHALKBRD.png (cute), art/textures_real/CHALKBRD.png (real)
WIDE_DOOR_FACE = "BIGDOOR2"   # the metal door for doorways 2 or 3 squares wide


def parse(text):
    rows = text.strip("\n").split("\n")
    w = max(map(len, rows))
    grid = [list(r.ljust(w, "#")) for r in rows]
    things = []
    # A thing's square belongs to the room around it: copy the nearest
    # non-thing neighbour (searching outwards).
    for r, row in enumerate(grid):
        for c, ch in enumerate(row):
            if ch in THINGS:
                things.append((ch, r, c))
    for _, r, c in things:
        grid[r][c] = None
    changed = True
    while changed:
        changed = False
        for _, r, c in things:
            if grid[r][c] is not None:
                continue
            for dr, dc in ((0, -1), (0, 1), (-1, 0), (1, 0)):
                n = grid[r + dr][c + dc]
                if n is not None and n not in SOLID and n != "D":
                    grid[r][c] = n
                    changed = True
                    break
    return grid, things


def regions(grid):
    """Label touching squares of the same kind; each label becomes a sector."""
    h, w = len(grid), len(grid[0])
    label = [[-1] * w for _ in range(h)]
    kinds = []
    for r in range(h):
        for c in range(w):
            ch = grid[r][c]
            if ch in SOLID or label[r][c] != -1:
                continue
            if ch not in REGIONS:
                raise ValueError(f"unknown square {ch!r} at row {r}, column {c}")
            idx = len(kinds)
            kinds.append(ch)
            q = deque([(r, c)])
            label[r][c] = idx
            while q:
                y, x = q.popleft()
                for dy, dx in ((0, 1), (0, -1), (1, 0), (-1, 0)):
                    ny, nx = y + dy, x + dx
                    if 0 <= ny < h and 0 <= nx < w and label[ny][nx] == -1 and grid[ny][nx] == ch:
                        label[ny][nx] = idx
                        q.append((ny, nx))
    return label, kinds


def neighbours(label, idx):
    h, w = len(label), len(label[0])
    count = Counter()
    for r in range(h):
        for c in range(w):
            if label[r][c] != idx:
                continue
            for dr, dc in ((0, 1), (0, -1), (1, 0), (-1, 0)):
                nr, nc = r + dr, c + dc
                if 0 <= nr < h and 0 <= nc < w and label[nr][nc] not in (-1, idx):
                    count[label[nr][nc]] += 1
    return count


def sectors(label, kinds):
    """Floor/ceiling/flats/light for each region, resolving steps and doors."""
    secs = [None] * len(kinds)
    for i, k in enumerate(kinds):
        if "floor" in REGIONS[k]:
            secs[i] = dict(REGIONS[k], kind=k)
    # Steps, then doors, copy the room they sit in (the neighbour they touch most).
    for wanted in ("step", "door"):
        for i, k in enumerate(kinds):
            spec = REGIONS[k]
            if wanted not in spec:
                continue
            base = next((secs[n] for n, _ in neighbours(label, i).most_common() if secs[n]), None)
            if base is None:
                raise ValueError(f"{k!r} region has no room next to it")
            s = dict(base, kind=k, type=spec.get("type", 0))
            if wanted == "step":
                s.update(floor=base["floor"] + spec["step"], fflat=spec["fflat"], wall=spec["wall"])
            else:
                s.update(ceil=base["floor"], wall=DOOR_TRACK)   # closed: ceiling down on the floor
            secs[i] = s
    return secs


def validate(name, grid, label, things):
    h, w = len(grid), len(grid[0])
    problems = []
    for r in range(h):
        for c in range(w):
            if grid[r][c] != "D":
                continue
            l, rt, u, d = grid[r][c - 1], grid[r][c + 1], grid[r - 1][c], grid[r + 1][c]
            sideways = l in SOLID + "D" and rt in SOLID + "D" and u not in SOLID + "D" and d not in SOLID + "D"
            upright = u in SOLID + "D" and d in SOLID + "D" and l not in SOLID + "D" and rt not in SOLID + "D"
            if not (sideways or upright):
                problems.append(f"door at row {r}, column {c} isn't in a wall")
    starts = [t for t in things if t[0] == "P"]
    if len(starts) != 1:
        problems.append(f"{len(starts)} player starts")
    else:
        _, sr, sc = starts[0]
        seen, q = {(sr, sc)}, deque([(sr, sc)])
        exit_found = False
        while q:
            r, c = q.popleft()
            for dr, dc in ((0, 1), (0, -1), (1, 0), (-1, 0)):
                nr, nc = r + dr, c + dc
                if grid[nr][nc] == "X":
                    exit_found = True
                if grid[nr][nc] not in SOLID and (nr, nc) not in seen:
                    seen.add((nr, nc))
                    q.append((nr, nc))
        has_boss = any(t[0] == "J" for t in things)
        if not exit_found and not has_boss:
            problems.append("no exit switch reachable from the start")
        open_squares = sum(1 for r in range(h) for c in range(w) if grid[r][c] not in SOLID)
        if len(seen) != open_squares:
            problems.append(f"{open_squares - len(seen)} squares can't be reached from the start")
    for p in problems:
        print(f"{name}: {p}")
    return not problems


def build_map(spec):
    grid, things = parse(spec["rows"])
    label, kinds = regions(grid)
    if not validate(spec["name"], grid, label, things):
        raise SystemExit(1)
    secs = sectors(label, kinds)
    h, w = len(grid), len(grid[0])

    # Unit wall pieces, grouped so that runs with identical settings merge.
    # key -> list of positions along the line.
    runs = {}

    def add(axis, coord, pos, front, back, solid_ch):
        runs.setdefault((axis, coord, front, back, solid_ch), []).append(pos)

    for r in range(h):
        for c in range(1, w):           # vertical lines at x = c
            a, b = label[r][c - 1], label[r][c]
            if a == b:
                continue
            if a == -1 or b == -1:
                open_, solid_ch, east = (b, grid[r][c - 1], True) if a == -1 else (a, grid[r][c], False)
                add("v", c, r, open_, -1, (solid_ch, east))
            else:
                front, back = (a, b) if (kinds[b] == "D" or (kinds[a] != "D" and a < b)) else (b, a)
                add("v", c, r, front, back, (None, front == b))
    for r in range(1, h):               # horizontal lines at y = r
        for c in range(w):
            a, b = label[r - 1][c], label[r][c]
            if a == b:
                continue
            if a == -1 or b == -1:
                open_, solid_ch, south = (b, grid[r - 1][c], True) if a == -1 else (a, grid[r][c], False)
                add("h", r, c, open_, -1, (solid_ch, south))
            else:
                front, back = (a, b) if (kinds[b] == "D" or (kinds[a] != "D" and a < b)) else (b, a)
                add("h", r, c, front, back, (None, front == b))

    vertexes, vindex = [], {}

    def vert(x, y):
        if (x, y) not in vindex:
            vindex[(x, y)] = len(vertexes)
            vertexes.append((x, y))
        return vindex[(x, y)]

    linedefs, sidedefs = [], []

    def side(sec, upper="-", lower="-", middle="-"):
        sidedefs.append((0, 0, upper, lower, middle, sec))
        return len(sidedefs) - 1

    for (axis, coord, front, back, (solid_ch, second)), positions in sorted(runs.items(), key=str):
        positions.sort()
        start = prev = positions[0]
        for p in positions[1:] + [None]:
            if p == prev + 1:
                prev = p
                continue
            # Map y grows north, rows grow south, so row r is at y = -r * CELL.
            # The front side of a line is on its right. `second` = the front
            # sector is the east (vertical) or south (horizontal) square.
            if axis == "v":
                x = coord * CELL
                y0, y1 = -start * CELL, -(prev + 1) * CELL
                a, b = ((x, y1), (x, y0)) if second else ((x, y0), (x, y1))   # north if front is east
            else:
                y = -coord * CELL
                x0, x1 = start * CELL, (prev + 1) * CELL
                a, b = ((x0, y), (x1, y)) if second else ((x1, y), (x0, y))   # east if front is south
            fs = secs[front]
            if back == -1:
                if solid_ch == "X":
                    linedefs.append((vert(*a), vert(*b), 1, 11, 0, side(front, middle=EXIT_SWITCH), -1))
                elif solid_ch == "K":
                    linedefs.append((vert(*a), vert(*b), 1, 0, 0, side(front, middle=CHALKBOARD), -1))
                elif fs["kind"] == "D":
                    linedefs.append((vert(*a), vert(*b), 1 | 16, 0, 0, side(front, middle=DOOR_TRACK), -1))
                else:
                    linedefs.append((vert(*a), vert(*b), 1, 0, 0, side(front, middle=fs["wall"]), -1))
            else:
                bs = secs[back]
                if bs["kind"] == "D":
                    # front = the room, back = the door. Type 1: opens on E, closes again.
                    face = DOOR_FACE if prev == start else WIDE_DOOR_FACE
                    linedefs.append((vert(*a), vert(*b), 4, 1, 0,
                                     side(front, upper=face), side(back, upper=DOOR_TRACK)))
                else:
                    low_ceil = fs if fs["ceil"] < bs["ceil"] else bs
                    upper = low_ceil["wall"] if fs["ceil"] != bs["ceil"] else "-"
                    lower = STEP if fs["floor"] != bs["floor"] else "-"
                    if upper == STEP:
                        upper = REGIONS["."]["wall"]
                    linedefs.append((vert(*a), vert(*b), 4, 0, 0,
                                     side(front, upper, lower), side(back, upper, lower)))
            start = prev = p

    thing_recs = []
    for ch, r, c in things:
        angle = spec["angle"] if ch == "P" else 270
        thing_recs.append((c * CELL + CELL // 2, -(r * CELL + CELL // 2), angle, THINGS[ch], 7))

    def name8(s):
        return s.encode().ljust(8, b"\0")

    lumps = [
        (spec["name"], b""),
        ("THINGS", b"".join(struct.pack("<hhhhh", *t) for t in thing_recs)),
        ("LINEDEFS", b"".join(struct.pack("<hhhhhhh", *l) for l in linedefs)),
        ("SIDEDEFS", b"".join(struct.pack("<hh8s8s8sh", xo, yo, name8(u), name8(lo), name8(m), s)
                              for xo, yo, u, lo, m, s in sidedefs)),
        ("VERTEXES", b"".join(struct.pack("<hh", *v) for v in vertexes)),
        ("SEGS", b""), ("SSECTORS", b""), ("NODES", b""),
        ("SECTORS", b"".join(struct.pack("<hh8s8shhh", s["floor"], s["ceil"], name8(s["fflat"]),
                                          name8(s["cflat"]), s["light"], s.get("type", 0), 0) for s in secs)),
        ("REJECT", b""), ("BLOCKMAP", b""),
    ]
    print(f"{spec['name']}: {len(secs)} sectors, {len(linedefs)} lines, {len(things)} things")
    return lumps, grid, things


def write_wad(path, lumps):
    data, directory = bytearray(), []
    offset = 12
    for name, raw in lumps:
        directory.append(struct.pack("<ii8s", offset, len(raw), name.encode().ljust(8, b"\0")))
        data += raw
        offset += len(raw)
    with open(path, "wb") as f:
        f.write(b"PWAD" + struct.pack("<ii", len(lumps), offset))
        f.write(data)
        f.write(b"".join(directory))


def picture(name, grid, things):
    from PIL import Image, ImageDraw
    colors = {"#": (30, 30, 30), "X": (255, 60, 60), ".": (200, 200, 190), ",": (160, 160, 150),
              "H": (220, 220, 235), "-": (150, 200, 150), "_": (120, 140, 170), "~": (80, 200, 60),
              "o": (110, 110, 100), "x": (255, 240, 120), "D": (170, 110, 50),
              "K": (40, 110, 70)}
    s = 16
    img = Image.new("RGB", (len(grid[0]) * s, len(grid) * s))
    d = ImageDraw.Draw(img)
    for r, row in enumerate(grid):
        for c, ch in enumerate(row):
            d.rectangle([c * s, r * s, c * s + s - 1, r * s + s - 1], fill=colors.get(ch, (255, 0, 255)))
    for ch, r, c in things:
        d.text((c * s + 4, r * s + 2), ch, fill=(200, 0, 0) if ch.islower() or ch in "MNJ" else (0, 0, 200))
    os.makedirs(os.path.join(ROOT, "design", "floors"), exist_ok=True)
    img.save(os.path.join(ROOT, "design", "floors", f"{name}.png"))


def main():
    lumps, pictures = [], []
    for spec in FLOORS:
        l, grid, things = build_map(spec)
        lumps += l
        pictures.append((spec["name"], grid, things))
    out = os.path.join(ROOT, "floors.wad")
    with tempfile.TemporaryDirectory() as tmp:
        src = os.path.join(tmp, "floors_src.wad")
        write_wad(src, lumps)
        subprocess.run(["zdbsp", "-o", out, src], check=True)
    if "--png" in sys.argv:
        for name, grid, things in pictures:
            g = [row[:] for row in grid]
            for ch, r, c in things:
                g[r][c] = g[r][c] or "."
            picture(name, g, things)
    print("wrote", out)


if __name__ == "__main__":
    main()
