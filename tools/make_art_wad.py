"""Packs the finished cute-world art in art/textures/ into art/cute-art.wad.

The game loads cute-art.wad on top of cute.wad and the placeholders, in the
cute world only (the real world keeps Doom's own textures). Run it from the
repo root after adding or changing a PNG in art/textures/:

    python3 tools/make_art_wad.py

art/textures/CWALL1.png  the room wall (also used for corridors until there is a CWALL2.png)
art/textures/CWALL2.png  the corridor wall (optional)
art/textures/CDOOR2.png  the wide metal door (placeholder from tools/draw_metal_door.py)
art/things/*.png         sprites, named as Doom names them (SLPZA0 = the Z's
                         over a sleeping monster, frames A-D; see
                         tools/draw_sleep_z.py)

Each PNG becomes a wall patch and texture of the same name, plus the Doom
texture names the floors use for that wall (STAND_IN below). Colors are
snapped to Doom's palette, so keep the art in roughly those colors.
"""
import os
import sys
from PIL import Image

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
sys.path.insert(0, os.path.join(ROOT, "tools", "placeholders"))
import wad as W  # noqa: E402

# Doom texture name -> our art, first one that exists wins.
STAND_IN = {
    "STARTAN3": ["CWALL1"], "STARTAN2": ["CWALL1"],
    "STARG3": ["CWALL2", "CWALL1"], "BROWN1": ["CWALL2", "CWALL1"],
    "BIGDOOR2": ["CDOOR2"],
}


def main():
    folder = os.path.join(ROOT, "art", "textures")
    pngs = {os.path.splitext(f)[0].upper(): os.path.join(folder, f)
            for f in sorted(os.listdir(folder)) if f.lower().endswith(".png")}
    q = W.Quantizer(W.Wad(os.path.join(ROOT, "doom1.wad")).palette())
    images = {name: Image.open(path).convert("RGBA") for name, path in pngs.items()}
    lumps = [("P_START", b"")]
    for name, img in images.items():
        lumps.append((name, W.encode_picture(img, q, left=0, top=0)))
    lumps.append(("P_END", b""))
    things = os.path.join(ROOT, "art", "things")
    sprites = sorted(f for f in os.listdir(things) if f.lower().endswith(".png")) if os.path.isdir(things) else []
    if sprites:
        lumps.append(("S_START", b""))
        for f in sprites:
            img = Image.open(os.path.join(things, f)).convert("RGBA")
            lumps.append((os.path.splitext(f)[0].upper(), W.encode_picture(img, q)))
        lumps.append(("S_END", b""))
    textures = [(name, img.width, img.height, [(name, 0, 0)]) for name, img in images.items()]
    for doom_name, ours in STAND_IN.items():
        pick = next((o for o in ours if o in images), None)
        if pick:
            img = images[pick]
            textures.append((doom_name, img.width, img.height, [(pick, 0, 0)]))
    pnames, tex1 = W.texture_lumps(textures)
    lumps += [("PNAMES", pnames), ("TEXTURE1", tex1)]
    out = os.path.join(ROOT, "art", "cute-art.wad")
    W.write_wad(out, lumps)
    print(f"wrote {out}: {len(images)} pictures, {len(textures)} textures, {len(sprites)} sprites")
    # The real world's few extra sprites (art/things_real/, e.g. BOLTA0 = the
    # crossbow's bolt, drawn by tools/placeholders/make_assets.py) go in
    # art/real-art.wad, which the game loads on top of Doom's art.
    folder = os.path.join(ROOT, "art", "things_real")
    real = sorted(f for f in os.listdir(folder) if f.lower().endswith(".png")) if os.path.isdir(folder) else []
    if real:
        lumps = [("S_START", b"")]
        for f in real:
            img = Image.open(os.path.join(folder, f)).convert("RGBA")
            lumps.append((os.path.splitext(f)[0].upper(), W.encode_picture(img, q, top=img.height // 2)))
        lumps.append(("S_END", b""))
        out = os.path.join(ROOT, "art", "real-art.wad")
        W.write_wad(out, lumps)
        print(f"wrote {out}: {len(real)} sprites")


if __name__ == "__main__":
    main()
