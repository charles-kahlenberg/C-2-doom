# Draws the sleeping Z's (cute world, over defeated monsters) into art/things/SLPZ?0.png.
# Run from the repo root: python3 tools/draw_sleep_z.py art/things, then tools/make_art_wad.py.
import random, sys, os
from PIL import Image, ImageDraw
out = sys.argv[1]; os.makedirs(out, exist_ok=True)
W, H = 52, 72
S = 4  # supersample
def z(d, cx, cy, size, seed):
    rnd = random.Random(seed)
    j = lambda: rnd.uniform(-0.06, 0.06) * size
    h = size / 2
    pts = [(cx - h + j(), cy - h + j()), (cx + h + j(), cy - h + j()),
           (cx - h + j(), cy + h + j()), (cx + h + j(), cy + h + j())]
    pts = [(x * S, y * S) for x, y in pts]
    w = max(2, size / 4.5) * S
    d.line(pts, fill=(20, 20, 20, 255), width=int(w + 3.4 * S), joint="curve")
    d.line(pts, fill=(150, 180, 255, 255), width=int(w), joint="curve")
# (x, y, size) of each Z, bottom-left small rising to top-right big
spots = [(12, 62, 10), (24, 41, 14), (37, 15, 20)]
frames = {"A": [0], "B": [0, 1], "C": [0, 1, 2], "D": [1, 2]}
for f, which in frames.items():
    img = Image.new("RGBA", (W * S, H * S), (0, 0, 0, 0))
    d = ImageDraw.Draw(img)
    for i in which:
        x, y, s = spots[i]
        z(d, x, y, s, seed=i * 7 + 1)
    img = img.resize((W, H), Image.LANCZOS)
    a = img.split()[3].point(lambda v: 255 if v >= 128 else 0)
    img.putalpha(a)
    img.save(os.path.join(out, f"SLPZ{f}0.png"))
