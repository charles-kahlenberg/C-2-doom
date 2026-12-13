"""Draws the cute world's wide metal door into art/textures/CDOOR2.png.

Run from the repo root:   python3 tools/draw_metal_door.py
then tools/make_art_wad.py, which packs it into art/cute-art.wad as the cute
stand-in for BIGDOOR2 (the wide metal door the 2- and 3-square doorways use).
It's a placeholder in the same crayon look as the other cute art.
"""
import os
import sys

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
sys.path.insert(0, os.path.join(ROOT, "tools", "placeholders"))
from draw import render, rect, ell, poly, ink  # noqa: E402

STEEL, STEEL_DARK, BAND = (170, 182, 196), (120, 132, 148), (140, 152, 168)
YELLOW, BLACK = (250, 205, 40), (40, 40, 44)


def door():
    w, h = 128, 128
    parts = [rect(-3, -3, w + 3, h + 3, STEEL_DARK)]
    # two sliding halves with a seam down the middle
    for x0, x1 in ((4, 63), (65, 124)):
        parts += [rect(x0, 4, x1, 124, STEEL),
                  rect(x0 + 6, 14, x1 - 6, 30, BAND),          # top band
                  rect(x0 + 6, 58, x1 - 6, 70, BAND)]          # middle band
        for y in (20, 64):                                     # rivets on the bands
            for x in (x0 + 11, x1 - 11):
                parts.append(ell(x, y + 2, 2.2, 2.2, (215, 222, 230)))
    # grab handles beside the seam
    parts += [rect(52, 42, 58, 86, (90, 96, 104)), rect(70, 42, 76, 86, (90, 96, 104))]
    # hazard stripe along the bottom
    parts.append(rect(4, 96, 124, 120, YELLOW))
    for x in range(-8, 124, 16):
        parts.append(poly([(x, 120), (x + 8, 120), (x + 20, 96), (x + 12, 96)], BLACK))
    parts.append(rect(-3, 96, 4, 120, STEEL_DARK))
    parts.append(rect(124, 96, w + 3, 120, STEEL_DARK))
    parts.append(ink([(64, 4), (64, 124)], w=1.4))
    return render(parts, (w, h), "cute", seed=4242, outline=1.8).convert("RGB")


if __name__ == "__main__":
    out = os.path.join(ROOT, "art", "textures", "CDOOR2.png")
    door().save(out)
    print("wrote", out)
