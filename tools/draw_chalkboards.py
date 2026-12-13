# Draws the placeholder chalkboard walls the classrooms use (K in
# tools/floors_layout.py, texture CHALKBRD), each painted over its world's
# room wall so it sits on the wall around it:
#   art/textures/CHALKBRD.png       cute world, on CWALL1: green board, wood frame
#   art/textures_real/CHALKBRD.png  real world, on W12: dark slate, steel frame
# 256x128, the width of the 4-square chalkboard wall. Replace either file with
# your own 256x128 picture, then run python3 tools/make_art_wad.py.
import os, random
from PIL import Image, ImageDraw

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
W, H = 256, 128

def board(wall_path, out_path, board, frame, chalk, seed, cute):
    wall = Image.open(wall_path).convert("RGB")
    img = Image.new("RGB", (W, H))
    for x in range(0, W, wall.width):
        img.paste(wall, (x, 0))
    d = ImageDraw.Draw(img)
    x0, y0, x1, y1 = 14, 26, W - 15, 92
    d.rectangle([x0 - 5, y0 - 5, x1 + 5, y1 + 5], fill=frame)
    d.rectangle([x0, y0, x1, y1], fill=board)
    d.rectangle([x0 - 8, y1 + 5, x1 + 8, y1 + 9], fill=frame)          # chalk tray
    d.rectangle([x0 + 30, y1 + 3, x0 + 40, y1 + 5], fill=chalk)          # a stick of chalk
    rnd = random.Random(seed)
    if cute:
        # crayon-bright doodles: a sun, a smiley, a few wobbly lines of "writing"
        d.ellipse([x0 + 12, y0 + 8, x0 + 30, y0 + 26], outline=(250, 230, 120), width=2)
        d.ellipse([x1 - 40, y0 + 18, x1 - 12, y0 + 46], outline=chalk, width=2)
        d.point([(x1 - 31, y0 + 28), (x1 - 21, y0 + 28)], fill=chalk)
        d.arc([x1 - 34, y0 + 26, x1 - 18, y0 + 40], 20, 160, fill=chalk, width=2)
    rows = 4 if cute else 5
    for row in range(rows):
        y = y0 + 12 + row * 12
        x = x0 + (44 if cute and row < 2 else 10)
        end = x1 - (50 if cute and row < 3 else 14)
        while x < end - 10:
            w = rnd.randint(6, 22)
            pts = [(x + i, y + rnd.randint(-2, 2)) for i in range(0, w, 3)]
            if len(pts) > 1:
                d.line(pts, fill=chalk, width=1)
            x += w + rnd.randint(4, 8)
    if not cute:
        # erased smudges
        for _ in range(6):
            sx, sy = rnd.randint(x0, x1 - 40), rnd.randint(y0, y1 - 14)
            d.rectangle([sx, sy, sx + rnd.randint(20, 40), sy + rnd.randint(6, 12)],
                        fill=tuple(min(255, c + 10) for c in board))
    img.save(out_path)

board(os.path.join(ROOT, "art", "textures", "CWALL1.png"), os.path.join(ROOT, "art", "textures", "CHALKBRD.png"),
      board=(46, 110, 76), frame=(190, 140, 90), chalk=(245, 245, 235), seed=1, cute=True)
board(os.path.join(ROOT, "art", "textures_real", "W12.png"), os.path.join(ROOT, "art", "textures_real", "CHALKBRD.png"),
      board=(36, 44, 40), frame=(120, 124, 128), chalk=(170, 175, 168), seed=2, cute=False)
