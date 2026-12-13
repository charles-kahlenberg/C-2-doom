"""Draws the cute world's desk side into art/textures/CDESK.png.

Run from the repo root:   python3 tools/draw_desk.py
then tools/make_art_wad.py, which packs it into art/cute-art.wad as the cute
stand-in for STEP2, the texture on the sides of desks, tables and shelves
(24 tall) and on the edge of slime pools (which shows the top 8 rows).
It's 64 x 24 so each map square shows one desk panel. Same crayon look as the
other cute art.
"""
import os
import sys

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
sys.path.insert(0, os.path.join(ROOT, "tools", "placeholders"))
from draw import render, rect, ell, ink  # noqa: E402

WOOD, WOOD_DARK, LIP = (214, 156, 92), (170, 112, 60), (150, 96, 50)


def desk():
    w, h = 64, 24
    parts = [rect(-3, -3, w + 3, h + 3, WOOD),
             rect(-3, -3, w + 3, 5, LIP)]                    # the desk top's edge
    # a drawer in the middle with a round knob
    parts += [rect(16, 9, 48, 20, WOOD_DARK), ell(32, 14.5, 2.2, 2.2, (90, 60, 34))]
    # a little wood grain on either side of the drawer
    for x0, x1 in ((3, 13), (51, 61)):
        parts.append(ink([(x0, 11), (x0 + 3, 10), (x1, 11)], w=0.8))
        parts.append(ink([(x0, 17), (x1 - 3, 18), (x1, 17)], w=0.8))
    parts.append(ink([(0, 5), (w, 5)], w=1.2))
    return render(parts, (w, h), "cute", seed=2424, outline=1.2).convert("RGB")


if __name__ == "__main__":
    out = os.path.join(ROOT, "art", "textures", "CDESK.png")
    desk().save(out)
    print("wrote", out)
