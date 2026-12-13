"""Draws the cute world's status bar numbers into art/hud/numbers/.

Run from the repo root:   python3 tools/draw_hud_numbers.py

The real world uses Doom's own number pictures from the WAD (STTNUM, STYSNUM,
STGNUM). The cute one needs crayon numbers to go with the drawn status bar, so
this makes them, at 4 times Doom's size so they stay sharp on a big window:

  big_0.png .. big_9.png, big_percent.png   health, ammo and the box under ARMOR
                                            (Doom's are 14 x 16, these 56 x 64)
  small_0.png .. small_9.png                the ammo table and weapons you have
                                            (Doom's are 4 x 6, these 16 x 24)
  small_gray_0.png .. small_gray_9.png      weapons you don't have yet

They're placeholders in the same crayon look as the other cute art.
"""
import math
import os
import sys

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
sys.path.insert(0, os.path.join(ROOT, "tools", "placeholders"))
from draw import render, stroke  # noqa: E402

RED, BLUE, GRAY = (235, 60, 95), (60, 110, 220), (175, 175, 180)


def arc(cx, cy, rx, ry, a0, a1, n=14):
    """Points on an ellipse from angle a0 to a1 (degrees, 0 = right, 90 = down)."""
    return [(cx + rx * math.cos(math.radians(a0 + (a1 - a0) * i / n)),
             cy + ry * math.sin(math.radians(a0 + (a1 - a0) * i / n))) for i in range(n + 1)]


# Each glyph is a list of lines in a 1 x 1 box (x right, y down).
GLYPHS = {
    "0": [arc(.5, .5, .36, .44, 0, 360, 24)],
    "1": [[(.28, .26), (.55, .06), (.55, .94)]],
    "2": [arc(.5, .3, .32, .24, 190, 380) + [(.15, .94), (.86, .94)]],
    "3": [arc(.48, .28, .3, .22, 200, 450), arc(.48, .72, .34, .22, 270, 520)],
    "4": [[(.66, .94), (.66, .06), (.12, .66), (.9, .66)]],
    "5": [[(.84, .06), (.24, .06), (.18, .46)] + arc(.48, .66, .34, .28, 230, 500)],
    "6": [[(.78, .1), (.5, .06)] + arc(.5, .52, .34, .46, 260, 140) + arc(.5, .7, .32, .24, 140, 500)],
    "7": [[(.12, .06), (.88, .06), (.4, .94)]],
    "8": [arc(.5, .27, .28, .21, 0, 360, 20), arc(.5, .72, .34, .22, 0, 360, 20)],
    "9": [arc(.5, .3, .32, .24, 0, 360, 20), [(.82, .3), (.74, .94)]],
    "percent": [arc(.24, .22, .14, .14, 0, 360, 12), arc(.76, .78, .14, .14, 0, 360, 12), [(.84, .08), (.16, .92)]],
}


def glyph(name, size, color, width, outline, seed):
    w, h = size
    pad = width * .7
    parts = [stroke([(pad + x * (w - 2 * pad), pad + y * (h - 2 * pad)) for x, y in line], width, color)
             for line in GLYPHS[name]]
    return render(parts, size, "cute", seed=seed, outline=outline)


if __name__ == "__main__":
    out = os.path.join(ROOT, "art", "hud", "numbers")
    os.makedirs(out, exist_ok=True)
    for i, name in enumerate(GLYPHS):
        glyph(name, (56, 64), RED, 7, 1.0, 500 + i).save(os.path.join(out, f"big_{name}.png"))
        if name == "percent":
            continue
        glyph(name, (16, 24), BLUE, 3, .35, 600 + i).save(os.path.join(out, f"small_{name}.png"))
        glyph(name, (16, 24), GRAY, 3, .35, 700 + i).save(os.path.join(out, f"small_gray_{name}.png"))
    print("wrote", out)
