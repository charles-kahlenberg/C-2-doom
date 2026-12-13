# Cuts Charles's status bar face strips into one picture per face.
#   art/hud/faces/source/cute_1.png .. cute_4.png   cute world, 1 = healthy .. 4 = badly hurt
#   art/hud/faces/source/real_1.png .. real_4.png   real world, same order
#   art/hud/faces/source/cute_dead.png, real_dead.png
# Each strip is 8 faces split by 1-pixel teal lines (0, 127, 127):
#   0 straight   1 grin      2 ouch       3 look right
#   4 rampage    5 look left 6 turned left 7 turned right
# They're written to art/hud/faces/cute/ and real/ as pain0_straight.png and so
# on (pain0 = healthy), plus dead.png. Run: python3 tools/split_faces.py
import os
from PIL import Image

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
FACES = os.path.join(ROOT, "art", "hud", "faces")
NAMES = ["straight", "grin", "ouch", "right", "rampage", "left", "turnleft", "turnright"]
TEAL = (0, 127, 127)

def clear_teal(img):
    px = img.load()
    for x in range(img.width):
        for y in range(img.height):
            if px[x, y][:3] == TEAL:
                px[x, y] = (0, 0, 0, 0)
    return img

for world in ("cute", "real"):
    out = os.path.join(FACES, world)
    os.makedirs(out, exist_ok=True)
    for level in range(4):
        strip = Image.open(os.path.join(FACES, "source", f"{world}_{level + 1}.png")).convert("RGBA")
        # Teal separator columns split the faces.
        seps = [x for x in range(strip.width)
                if sum(strip.getpixel((x, y))[:3] == TEAL for y in range(strip.height)) > strip.height // 2]
        edges = [-1] + seps + [strip.width]
        frames = [(a + 1, b) for a, b in zip(edges, edges[1:]) if b - a > 1]
        assert len(frames) == 8, f"{world}_{level + 1}.png: found {len(frames)} faces, expected 8"
        for name, (a, b) in zip(NAMES, frames):
            clear_teal(strip.crop((a, 0, b, strip.height))).save(os.path.join(out, f"pain{level}_{name}.png"))
    dead = Image.open(os.path.join(FACES, "source", f"{world}_dead.png")).convert("RGBA")
    clear_teal(dead).save(os.path.join(out, "dead.png"))
print("wrote faces to", FACES)
