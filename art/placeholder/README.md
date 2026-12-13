# Placeholder art and sound

Everything in this folder is a stand-in, made by `tools/placeholders/make_assets.py`
(run it from the repo root to remake it). It's drawn by those scripts out of simple shapes,
so it's ours to use, and none of it is meant to ship.

- `c2-cute.wad` is loaded on top of `cute.wad` automatically (the cute world, V). It replaces Doom's sprites,
  sounds and a few E1 wall and floor textures by name: student = POSS, teacher = SPOS,
  scientist = TROO, experiment dog = SARG, floor 3 creature = BOSS, dean = DEAN (not wired
  in yet), flask = BAL1, slime = BAL7, candy = BON1, bubble = BUBL, water drop = DROP.
  Pickups: juice box = STIM, lunchbox = MEDI, candy bag/jar = CLIP/AMMO, soap = SHEL/SBOX,
  water = CELL/CELP, balloons = ROCK/BROK, backpack = BPAK, weapons = SHOT/MGUN/LAUN/CSAW/PLAS.
- `c2-real.wad` has the same sprites in the gritty look. The real world keeps Doom's own sprites, so
  the game only takes from it what doom1.wad has no picture for (the dean, bubbles, water drops,
  water pickups). The student and teacher are the exception: the script also writes their frames to
  `art/things/` and `art/things_real/`, packed into the committed `art/cute-art.wad` and
  `art/real-art.wad`, so they show in both worlds without running it. Both WADs are gitignored: run the script once after cloning. Without them weapons
  4 and 5 shoot Doom's health bonus sprite.
- `sprites/<thing>/` and `sprites/<thing>_real/` are the same pictures as PNGs.
  Weapon views are `sprites/<weapon>/idle_0.png` and `fire_0.png` at 320x180.
- `hud/face/` and `hud/face_real/` are the HUD portrait (health0 = fine ... health4, hurt, dead),
  drawn in the status bar's black box.
- `textures/` and `textures_real/` are walls (CWALL1, CWALL2, CDOOR1, CSWITCH) and flats
  (CFLOOR1, CCEIL1). `sounds/` has every sound as a WAV.

To replace a weapon or the face, put real art at the same path under `art/` (for example
`art/sprites/bubbleblower/idle_0.png`); the game uses it instead of the placeholder.
Monsters, items and sounds come from the WAD, so for those, rebuild the WAD with the new art
or put a PWAD with the same lump names after it on the command line.
