"""Packs the finished cute-world art in art/textures/ into art/cute-art.wad.

The game loads cute-art.wad on top of cute.wad and the placeholders, in the
cute world only (the real world keeps Doom's own textures). Run it from the
repo root after adding or changing a PNG in art/textures/:

    python3 tools/make_art_wad.py

art/textures/CWALL1.png  the room wall (also used for corridors until there is a CWALL2.png)
art/textures/CWALL2.png  the corridor wall (optional)
art/textures/CDOOR2.png  the wide metal door (placeholder from tools/draw_metal_door.py)
art/textures/CDESK.png   desk sides and slime pool edges, for STEP2 (tools/draw_desk.py)
art/textures_real/*.png  the real world's walls, packed into art/real-art.wad (REAL_STAND_IN below)
art/things/*.png         sprites, named as Doom names them (SLPZA0 = the Z's
                         over a sleeping monster, frames A-D; see
                         tools/draw_sleep_z.py; SLNGA0 = the slingshot lying
                         on the floor, cut from the held slingshot picture;
                         POSS/SPOS = the student and teacher, written by
                         tools/placeholders/make_assets.py)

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
    "STEP2": ["CDESK"],   # desk, table and shelf sides, slime pool edges
}
# The real world's walls: Doom texture name -> our picture in art/textures_real/.
#   STARTAN3 = rooms (. and x in tools/floors_layout.py)   -> W12, metal panels and pipes
#   STARG3   = corridors (,)                               -> GREEN_04, mossy stone blocks
#   BROWN1   = tall halls (H) and dark rooms (o)           -> ROCK_01, rough rock
# Doors, door tracks, steps and the exit switch stay Doom's.
REAL_STAND_IN = {"STARTAN3": "W12", "STARTAN2": "W12", "STARG3": "GREEN_04", "BROWN1": "ROCK_01"}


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
    # The real world's few extra sprites go in art/real-art.wad, which the game
    # loads on top of Doom's art: BOLTA0 = the crossbow's bolt (drawn by
    # tools/placeholders/make_assets.py, centered because it flies), SLNGA0 =
    # the crossbow lying on the floor, FSZSW0 = the blood pile under a body,
    # DEANN0/DEANO0 = the dean's last death frames without a pool baked in.
    # Doom's own zombiemen (POSS/SPOS) stay: the student and teacher are cute only.
    folder = os.path.join(ROOT, "art", "things_real")
    real = sorted(f for f in os.listdir(folder) if f.lower().endswith(".png")) if os.path.isdir(folder) else []
    if real:
        lumps = [("S_START", b"")]
        for f in real:
            img = Image.open(os.path.join(folder, f)).convert("RGBA")
            name = os.path.splitext(f)[0].upper()
            top = img.height // 2 if name.startswith("BOLT") else None   # None = stands on the floor
            lumps.append((name, W.encode_picture(img, q, top=top)))
        lumps.append(("S_END", b""))
        # Real-world walls (art/textures_real/), under the Doom texture names
        # the floors use (REAL_STAND_IN). The cute world keeps its own walls,
        # because cute-art.wad and the cute placeholders load on top.
        folder = os.path.join(ROOT, "art", "textures_real")
        walls = {os.path.splitext(f)[0].upper(): Image.open(os.path.join(folder, f)).convert("RGBA")
                 for f in sorted(os.listdir(folder)) if f.lower().endswith(".png")} if os.path.isdir(folder) else {}
        if walls:
            lumps.append(("P_START", b""))
            for name, img in walls.items():
                lumps.append((name, W.encode_picture(img, q, left=0, top=0)))
            lumps.append(("P_END", b""))
            textures = [(name, img.width, img.height, [(name, 0, 0)]) for name, img in walls.items()]
            for doom_name, ours in REAL_STAND_IN.items():
                if ours in walls:
                    img = walls[ours]
                    textures.append((doom_name, img.width, img.height, [(ours, 0, 0)]))
            pnames, tex1 = W.texture_lumps(textures)
            lumps += [("PNAMES", pnames), ("TEXTURE1", tex1)]
        out = os.path.join(ROOT, "art", "real-art.wad")
        W.write_wad(out, lumps)
        print(f"wrote {out}: {len(real)} sprites, {len(walls)} walls")


if __name__ == "__main__":
    main()
