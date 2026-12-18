# C^2 Doom

## [⬇ Download the game (FakeDoom.exe, 64-bit Windows)](https://github.com/charles-kahlenberg/C-2-doom/raw/main/dist/FakeDoom.exe)

One file, about 72 MB, with everything inside: download it and double-click to play. Windows may
warn that it's from an unknown publisher; click "More info", then "Run anyway".

Independent-study Doom clone in C#. Based on [kfdf/fake-doom](https://github.com/kfdf/fake-doom) (MIT, see LICENSE).

**AI assistance:** Claude (Anthropic's AI assistant) helped with this project's placeholders and
documentation.

- **Placeholder art and sound:** `cute.wad` (converted from `doom1.wad`) and everything in
  `art/placeholder/`, plus the title pictures in `art/title/` (drawn from simple shapes, no outside images or AI image models) were made
  with Claude, using the scripts in `tools/`. It is all placeholder, to be replaced.
- **Documentation:** the explanatory comments in `cs/` (the `C#:` notes, section comments and file
  headers), `ROADMAP.md` and the files in `art/palette/` were written or drafted with Claude.

**Shipping:** `dotnet publish cs -o dist` builds `dist/FakeDoom.exe`, one file with the game, .NET
and all the game data inside (64-bit Windows). Run it again after any change to the code or art.
The built `dist/FakeDoom.exe` is committed, so it can be downloaded straight from the repo; commit it
again after rebuilding.

**Title screen:** the game opens on a menu (START GAME, SETTINGS, CREDITS): Up/Down or W/S and
Enter, or the mouse; Esc goes back a page, or quits from the main page. SETTINGS sets music
volume, sound volume and mouse speed (0-10, Left/Right or click), saved to `settings.txt` next to
`doom1.wad`. CREDITS shows `art/title/credits.txt`, which you can edit. After a minute on the
title the picture slips to the real world and "No Return to Light" plays
(`art/sounds_real/No Return to Light.mp3`, or `.ogg`/`.wav`/`.flac`); it is never used during the game. The pictures are
`art/title/title_cute.png` and `title_real.png` (320x200, drawn by `tools/draw_title.py`, fine to
repaint). Naming a map on the command line (`dotnet run -- 0 E1M3`) skips the title.

**Controls:** WASD to move (A/D strafe), mouse to look around. Left Shift for slow movement.
Left click or Left Ctrl to fire (aim up and down with the mouse).
1-5 or the mouse wheel switch weapons: 1 hands, 2 slingshot, 3 candy cane, 4 bubble blower,
5 super soaker (you find 3-5 on the map). With the Tab map open, number keys pick a map instead.
Floor 1 starts with only your hands: its doors (all but the one out of the start room) stay shut
until you've punched down the first guard, which drops the slingshot. Every floor you start on
gives you 20 candy; jumping to floor 1 with the map keys starts the opening fresh.
Right click or Q to hug (melee). E opens the door or lift in front of you and presses exit switches.
G throws a water balloon (splash damage), C throws a glow stick (stuns monsters that see it,
and flashes you if you look at it). V switches between the cute and real worlds.
When you die (or win), click to start a new run from floor 1. Every run starts the same,
with 100 health and 20 candy.
The original Fake Doom keys below still work too, except that opening every door at once
moved from E to P.

**Sound and music:** footsteps play every 160 units you walk (`StepDistance` and `StepVolume` in
`cs/Player.cs`). Their placeholder sounds are `art/sounds/DSSTEP.wav` (cute world) and
`art/sounds_real/DSSTEP.wav` (real world), made by `python3 tools/make_step_sounds.py`. Any sound can
be swapped the same way: a WAV named after the sound's lump (for example `DSDOROPN.wav` for doors) in
`art/sounds/` or `art/sounds_real/` plays instead of the WAD's. The cute world's music is every song
(`.mp3`, `.ogg`, `.wav` or `.flac`) in `art/sounds/` or `art/music/cute/`, played on shuffle: a song
can't come back until two others have played, and it pauses during slips. The real world does the
same with every song in `art/sounds_real/` or `art/music/real/` (except "No Return to Light", which
is only for the title screen).
The game stays quiet with no music files. The volume is the title screen's MUSIC setting
(4 of 10 by default).

**Floors:** the six floors are `floors.wad`, loaded on top of `doom1.wad` automatically (they
replace E1M1-E1M6, and beating E1M6 wins). They're laid out like a school: hallways with classrooms
off them, one door after another, each classroom with a chalkboard on the far wall
(`art/textures/CHALKBRD.png` cute, `art/textures_real/CHALKBRD.png` real, both 256x128; swap your own
in and run `python3 tools/make_art_wad.py`). They are drawn as text in `tools/floors_layout.py` and
built with `python3 tools/make_floors.py --png` (needs the `zdbsp` node builder on your PATH),
which also writes the top-down sketches in `design/floors/`. You can also open `floors.wad` in
Ultimate Doom Builder or SLADE and edit it there. To start on a floor: `dotnet run -- 0 E1M3`.

**Art:** the real world keeps Doom's own sprites, doors, steps and floors, monsters included (Doom's
zombiemen, imps and the rest). In the cute world the zombiemen are the student (POSS) and the teacher
(SPOS), the same people as on the title screen. The placeholder `c2-real.wad` only adds what Doom has no picture for. Its walls are ours, in `art/textures_real/`: `W12.png` in the
rooms, `GREEN_04.png` in the corridors and `ROCK_01.png` in the tall halls and dark rooms (the table
`REAL_STAND_IN` in `tools/make_art_wad.py` says which Doom texture each one replaces). Bodies in the
real world lie on a separate blood pile, `art/things_real/FSZSW0.png`. Finished cute-world walls go in
`art/textures/` (`CWALL1.png` is the wall), then run `python3 tools/make_art_wad.py` to pack them
into `art/cute-art.wad`, which the game loads on top of the placeholders. Cute-world sprites go
in `art/things/` under their Doom names (`SLPZA0.png` to `SLPZD0.png` are the sleeping Z's) and
are packed the same way. Real-world sprites that Doom doesn't have (the crossbow bolt
`BOLTA0.png`, the crossbow pickup `SLNGA0.png`, the blood pile) go in `art/things_real/` and are packed
into `art/real-art.wad`, with the real walls. The student and teacher frames in `art/things/` are
written by `tools/placeholders/make_assets.py`. Weapon views are
`art/sprites/<weapon>/idle_0.png` plus `fire_0.png`, `fire_1.png` ... for a shot or swing, played
in order (the candy cane hit has four, the slingshot shot has three: the pouch flung forward as the candy
leaves, the bands snapping back through the fork, then the bands hanging slack). The real-world versions go in `<weapon>_real/`, so the
candy cane becomes a machete and the slingshot a crossbow. Weapons are drawn at 60% of the
picture's size (`weaponScale` in `Program.cs`). A door's picture is stretched to fill its doorway once, so a door
texture of any size shows whole on a door of any width or height. Doorways one square wide use the office door
(Doom's DOOR3 in the real world), and doorways two or three squares wide use a metal door (Doom's BIGDOOR2 in the
real world, a crayon metal door drawn by `tools/draw_metal_door.py` in the cute world).
The status bar along the bottom is `art/hud/statusbar.png` (cute) and `art/hud/statusbar_real.png`, laid
out like Doom's: the 320 x 32 bar, a 1-pixel gap, then the 40 x 32 ARMS panel, which is drawn over
the FRAG box as in Doom's single player. The 3D view above it is 320 x 168. The bar's numbers are
Doom's own in the real world and crayon ones from `art/hud/numbers/` (drawn by
`tools/draw_hud_numbers.py`) in the cute world. AMMO is the weapon in your hands, ARMOR counts glow
sticks (there's no armor), and the ammo table's BULL, SHEL, RCKT and CELL rows hold candy, water,
balloons and bubbles.

The face in the middle of the bar comes from Charles's head strips in `art/hud/faces/source/`
(`cute_1-4.png` and `real_1-4.png`, healthiest first, plus `cute_dead.png` and `real_dead.png`).
`python3 tools/split_faces.py` cuts each strip at its teal separator lines into
`art/hud/faces/<world>/pain<0-3>_<frame>.png` and `dead.png`. The eight frames of a strip, left
to right: straight, grin, ouch, look right, rampage, look left, head turned left, head turned right.
It acts like Doom's face: the strip follows your health (pain 0 at full, 3 below a quarter), it
glances around when idle, turns toward the side a hit came from (ouch for a hit from in
front, a big hit or slime), grins for two seconds after a new weapon, shows rampage
only after two seconds of holding fire, and shows the dead face at 0 health. It follows the world on V
and during slips.

---

# Fake Doom

Another recreation of Doom rendering engine inspired by the [Recreating DOOM](https://www.youtube.com/watch?v=KdYTvqZmyBk&list=PLi77irUVkDasNAYQPr3N8nVcJLQAlANva) youtube series, which in turn seems to have been inspired by the [DIYDoom](https://github.com/amroibrahim/DIYDoom) project. Familiarity with both projects is assumed. 

This project is originaly written in javascript in two parts, which are available [here](https://kfdf.github.io/fake-doom/js/2d.html) and [here](https://kfdf.github.io/fake-doom/js/3d.html) (open with Ctrl+click in new window to avoid Alt+arrow issues). The first part corresponds to the first three and a half episodes of Recreating Doom. Use arrow keys or numpad to move and rotate the player, use left Alt key for strafing and press and hold Space to see animated visualisation of search and traversal of BSP trees. Toggling switches in the upper left corner changes rendering options. The second, much larger part, is the final result. Additional controls include left Shift for very slow walking, Q and A to look up and down a bit. Holding Space now shows rendering of a frame in slow motion, column by column, row by row, sprite by sprite. 

The project is also available in C#, with (arguably) better structure and less clutter in some algorithms thanks to value types. Some enhancements over the javascript version include correct rendering of spectres (I tried to make them look cooler), multiple resolutions and parallel rendering, controlled by the PageUp/PageDown and Home/End keys respectively. There are no onscreen controls so options are controled by keyboard: keys 1 through 9 can be used to select a map, Z and X to zoom in and out, Tab for map view, R and F to look up and down, P to toggle doors and raise floors in monster pits, L for light levels, O to toggle overbright mode and V to flip between the cute and real worlds (you start in the cute one).
 
The DIYDoom series end abruptly, and the creator of Recreating Doom added some missing features and took some different approaches. This project is no different. There are some additions and changes. The most obvious addition is rendering of monsters, items and semitransparent textures (which I call "floaters"). The C# version can also load pwads via command line arguments. The first argument is `1` or `2` to select the base wad, `doom.wad` or `doom2.wad`. It can be followed by additional wads, like so: `fakedoom 2 btsx_e2a.wad btsx_e2b.wad`. Maps with ZDoom's extended nodes, like `TheGiven` and many maps from `Sunder` are supported. Monsters and animations are limited to those in Doom 2, so any maps with custom animations and sprites will have glitches. This project is not about being complete and accurate, it's about math and algorithms, so non rendering functionality is kept to a minimum.

I tried to use approaches appropriate for the era, but within reason. For instance, `doubles` are used for all calculations (javascript doesn't really give you a choice here) but there are no multiplications in loops that draw pixel columns and rows. Also, the amount of work while rendering a frame should be proportional to the visible area and not the total map size and there should not be pathological cases, or at least they should be improbable.

## Segment Projection

I find all the trigonometry code in Recreating Doom and DIYDoom quite messy and make heavy use of the dot product instead. For instance, multiplying vectors from the player to segment edges by the line of sight unit vector and it's orthogonal gives us all the data we need to project the segment on the screen and find the range of columns it covers (all pixel ranges are half-open).

![project line segment edges](plots/edges_to_screen.png)

dist1 and dist2 are distances from the edges to the plane that is parallel to the screen and contains the player. These are the distances that we actually want so there is no need for "fisheye" corrections. 

Then we project column centers back on the segment. This is basically finding the intersection point of two lines, but we only need the distance to it from the segment edge and dot products give it to us without calculating square roots.

![project segment](plots/column_to_segment.png)

Since we are dealing with vectors and not lengths, math works out regardless of relative positions of various points. There are no separate cases to handle.

Same principle is applied to vertical pixel runs, upper and lower wall edges are projected on the screen, pixel range is found, clamped to the clipping range of the current screen column, and then centers of the pixels are projected back onto the segment to determine the pixel color.

## Clipping Array

A bit array is used for wall clipping and occlusion. It's relatively simple and fast, because it can test 32 columns at a time. It takes at most ten comparisions and some bit fiddling to determine if a certain range is visble or not. 

The clipping array is also used for BSP tree trimming. During the tree traversal every node's bounding box edges as seen from the player's point of view are projected on the screen. That tells us if the box or part of it is inside the field of view, if so then the column range it spans is tested against the clipping array and if some part of it is visible the subtree is then traversed.

## Floors and Ceilings

While a segment is being rendered a pair of "flat renderers", one for ceilings and one for floors, keeps track of horizontal lines that form the floor/ceiling that lie directly below/above the segment. These rows are grouped into three groups, one central "core" group where all the rows start at the left edge of the segment and two "edge" groups that lie above and below the core group with rows that don't start at the edge of the segment and their starting points are tracked individually. These groups change as the segment rendering progresses and rows are extended, created or drawn. Oftentimes, particulary when segments are small, the core group is by far the tallest. With some simple heuristics the core group is added to a block renderer. A flat renderer can have a bunch of block renderers for every combination of floor/ceiling texture, height and light level. A block renderer takes all the blocks that were added to it and tries to render them with continuous rows that are as long as possible. This short, but pretty nasty "linked list in an array" algrorithm makes barely any performance impact even in the most favorable conditions. Floating point multiplications are just that fast on modern hardware, so tryig to avoid them barely saves any time. But it's not too dissimilar to how visplane rendering worked in Doom, so it serves its representative purpose. In the C# version it can be disabled with the B key.

## Things and Floaters

As the BSP tree is being traversed during rendering, things that lie in the bounding boxes of its nodes and subsectors are set for rendering. Things may belong not only to subsectors, but also to nodes because a thing can lie in several subsectors and a subsector's bounding box doesn't cover the entire subsector, only segments in it. So, when the BSP tree is searched for a subsector to put a thing in, for every node if the thing doesn't lie completely on one side of the splitting line and inside the bounding box of a child, then the search is stopped and the thing is set to belong to the this node. Some things might end up very high in the tree, but for such simple approach the end result is acceptable.
A list of things and floaters is then sorted by the distance to them (for floaters it's the distance to its farthest edge) and they are rendered back to front with the zbuffer used for clipping. The zbuffer is an array of stacks, one stack per screen column, that are filled with "clipping windows" when segments are rendered and occlusion is possible. When things are rendered these "clipping windows" are popped from their stacks to clip individual columns of the sprites, so the stacks are only traversed at most once in every direction. Floaters are rendered alongside things one column at a time, and since that changes distances to them they can be rerendered several times until they are completely "consumed".
