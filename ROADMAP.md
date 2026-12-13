# C^2 Doom — Roadmap

Deadline: end of fall semester (late December 2026). Today: Oct 26 → about 8 weeks.

## Team and tools

We're making one game design as **two builds**, and both use the same art.

| | Charles | Collaborator |
|---|---|---|
| Engine | This repo: C# + Raylib software renderer (from kfdf/fake-doom) | Unity (URP), starting from scratch |
| Goal | Learn C# and how a game engine works from the inside | Learn Unity and 3D asset creation |
| Makes | Engine and gameplay code; Doom-format maps for this build | All 3D assets in **Blender**; the Unity build, including its levels |

Shared between the two builds: the lore, the floor layouts, the weapon list, the palette
(`art/palette/`) and every texture and model.

## The pitch

A roguelike Doom clone. You die, you get stronger, you try again. Clear the 6th floor to win.

You are a test subject in an Umbrella Corp–style facility. They released a horrible virus, then
built a second, cognitive one that makes people unable to *see* the horror. You got the second
one, hard. In your head you're a comp sci student at the University of Tampa, climbing the 6
floors of the tech building handing out candy and bubbles. In reality you are climbing up 6
basement levels of the facility, killing the scientists and guards (SCP vibe).

- The player character never talks. The player works out what's real just by watching.
- Final boss: "Jean Gourd," the CS dean. In reality: a monster or super soldier the facility built.

## Two art styles

| | Cute (what you see) | Real (what's happening) |
|---|---|---|
| Look | A **kid's drawing**: mostly black-and-white, on paper, thick black outlines, scribbled over with colored pencil the way a kid would. Random pops of color (flowers) everywhere. | Realistic, grungy, visceral, gory |
| Made | **Same time** as real: one model per asset, two looks | Same time as cute |

The cute look is cheap to make: take the same model, make it plain white with a black outline
(e.g. the hands), then scribble colored pencil over it. Because both looks come from one model,
the collaborator can do cute and real together instead of finishing cute first.

**Slips** are the core trick. The game flashes the real art for about 2 frames, then snaps back to
cute. They start rare and get more frequent floor by floor. Either build handles a slip the same
way: for a few frames, it draws the "real" set of textures, models or sprites instead of the cute
one.

## Floors

| Floor | Purpose | New weapon | Boss | Slips |
|---|---|---|---|---|
| 1 | Tutorial. Your cell opens; you **hug** the guard (melee) and take his **candy slingshot**. Learn movement and shooting. Easy enemies. | Candy slingshot | — | none |
| 2 | More enemies. | Bubble blower | — | start, rare |
| 3 | Harder. | (candy cane?) | **Mini-boss:** a horrible creature that's clearly out of place, another of the facility's experiments. First crack in the illusion. | some (the boss is the big crack) |
| 4 | Hordes. | Giant Super Soaker (big gun) at the start of floor 4 or 5 | — | more |
| 5 | | | Mini-boss, with lots of slips during the fight | more |
| 6 | The realization. Full gruesome fight. | — | **Final boss** | reality |

Each floor gets a top-down layout sketch (rooms, doors, enemy spots, exit) in `design/floors/`.
Both builds follow the same sketch.

## Weapons

Each weapon is modeled together with the player's hands in Blender. Unity uses the 3D model as the
first-person viewmodel, and the Raylib build uses rendered sprite frames of it. The HUD face is a
separate 2D portrait.

| Slot | Cute | Real / role | Status |
|---|---|---|---|
| Melee (start) | Hug | Melee strike | decided |
| Melee | Giant candy cane, held by the hook with the curve facing out | Machete | decided |
| Ranged 1 | Candy slingshot | Crossbow | decided |
| Ranged 2 | Automatic bubble blower | SMG | decided |
| Big gun | Giant Super Soaker | Very strong shotgun | decided |
| Throwable | Water balloon: sits there, then pops after ~5 s | Grenade | decided |
| Throwable | Glow stick | Flashbang / stun | decided |
| Throwable melee | ? (game controller was rejected) | Thrown axe/knife | **open** |

## Getting assets from Blender into each build

| Asset | Unity build | Raylib build |
|---|---|---|
| Weapons + hands | Import the `.fbx` / `.blend` with its animations | Render each animation frame from a fixed first-person camera → PNG |
| Enemies, bosses, items | Import the 3D model | Render PNG frames. Front view only to start; add 8 Doom-style rotations if there's time |
| Wall / floor textures | PNG on a material, Point filtering | Same PNG. Walls 64 or 128 px wide × 128 tall; floors/ceilings exactly 64×64 |
| Colors | `art/palette/DoomPalette.shader` snaps the screen to the palette | Sprites/textures are converted to the palette when imported into a WAD with SLADE |

Rendered frames go in `art/sprites/<thing>/<animation>_<frame>.png`, and textures go in
`art/textures/`. Both builds read from these folders.

## What the Raylib engine has today vs. what it needs

The engine (from kfdf/fake-doom) is a renderer and nothing else. It draws Doom maps, but there's no
game yet:

- **Has:** BSP rendering, sprites, WAD/PWAD loading, map switching, WASD + mouse look, wall
  collision (solid walls, steps up to 24, closed doors). Slingshot: placeholder weapon sprite
  (`art/sprites/slingshot/`), candy ammo, aim up/down, projectiles drawn in the 3D view (Doom's
  health-bonus sprite as a stand-in candy). Hug (melee). Moving things (things are re-linked
  into the BSP tree every frame). Enemy AI in `Monster.cs`: idle → chase → attack → pain → die,
  with Doom's monsters as stand-ins (the guards fire slow shots you can dodge, imp and baron
  throw fireballs, demon bites; damage is below Doom's). In the cute world a defeated monster
  only falls asleep, with Z's floating over it. Player damage (monsters, fireballs, slime floors), death, and restart from
  floor 1. Pickups (health items, any ammo = candy). Level exits (switches and exit lines) →
  next map, and "you win" after the last one. No XP: every run starts with 100 health and
  20 candy (XP and levels were removed Dec 13). HUD: a Doom-style status bar in each world (`art/hud/`) with the
  numbers and Doom-style faces from Charles's head strips (`art/hud/faces/`), red/yellow flashes. Sound effects read from the WAD (`Sounds.cs`); sounds in the map (doors, lifts,
  monsters, balloons) fade out by 1200 units and lean into the ear they're on. Footsteps every
  160 units (placeholder WAVs in `art/sounds*/`), shuffled cute-world songs from
  `art/sounds/` (no song repeats within two), and a looping real-world track from `art/music/`. Real ↔ cute flip on V (`Scene.cute`), starting cute:
  doom1.wad is the real world; in the cute world every wall, floor, sky, sprite and sound comes
  from `cute.wad` instead (same lump names, layered on top), rooms ignore lighting so the paper
  stays white, weapon frames come from `art/sprites/<thing>/` (real ones from `<thing>_real/`),
  and the HUD changes to match (weapon and ammo names too: in the real world the slingshot is a
  crossbow that fires bolts and the candy cane is a machete). `cute.wad` is all placeholders made by
  `tools/make_placeholder_cute.py` (kid's drawing: paper, ink lines, pencil scribbles, flowers;
  pitched-up sounds). Replace its lumps with SLADE as the real cute art comes in. Weapons 1-5
  (hands, slingshot, candy cane, bubble blower, super soaker) each with their own ammo.
  `tools/placeholders/make_assets.py` makes placeholder guards, scientists, weapons and sounds
  (see `art/placeholder/README.md`).
  Doors and lifts that open with E, one at a time, and close again on their own; walk-over
  lifts; monsters open doors they bump into (`Movers.cs`). Monsters remember where they last saw
  you, go there, and steer around walls and corners (`Monster.cs`). Throwables: G water balloon
  (splash damage), C glow stick (stuns monsters that see it, flashes you if you look at it).
  Slips (`Slips.cs`): none on floor 1. After each slip there's a quiet gap, then the chance grows
  every second until a slip is certain (about 50 s apart on floor 2 down to 20 s on floor 5, 8 s while
  its boss fights you); slips flash for a third of a second on floors 2-3 and last 5-10 s from floor 4 on, each long enough to see, and on floor 6 the drawing is gone for good once the dean wakes up.
  Bosses: floor 3 and floor 5 mini-bosses, the final boss on floor 6 (throws volleys of
  fireballs, gets faster at half health, beating it wins). The six floors, `floors.wad`.
- **Missing:** our own art and sounds (everything above uses doom1.wad stand-ins and the
  placeholders), throwable melee (cut list).

The six floors are laid out like a school (Dec 13): hallways lined with classrooms of one size,
each with a chalkboard on the far wall (`K`, texture `CHALKBRD`, drawn by `tools/draw_chalkboards.py`),
which are really test chambers, supply rooms and guard break rooms; floor 3's boss is in the gym,
floor 5's in the auditorium. They are drawn as text in `tools/floors_layout.py` and built into `floors.wad` by
`tools/make_floors.py` (with the `zdbsp` node builder); the game loads it automatically. Charles
can keep editing them as text, or open `floors.wad` in **Ultimate Doom Builder** (or SLADE) and
change them there. Other PWADs still load from the command line: `dotnet run -- 0 my.wad`.

## Schedule (one week per row)

Charles writes his code himself to learn C#; Claude explains and reviews.

| Week | Charles (Raylib build) | Collaborator (Blender + Unity build) | Both done when |
|---|---|---|---|
| 1 · Oct 26 | Builds and runs. WASD + mouse look. Wall collision (slide along walls). | Unity URP project + palette shader. First-person controller. Hands + slingshot model. | Both builds: walk around without going through walls. |
| 2 · Nov 2 | Weapon system: hug + slingshot (projectile). HUD: health, ammo, face. Slingshot sprite frames on screen. | Slingshot shooting + animation. Render slingshot frames for Charles. Guard model. Floor 1 sketch. | Slingshot fires in both builds. |
| 3 · Nov 9 | Enemy AI (idle → chase → attack → hurt → die). Player damage and death. Floor 1 map. | Guard AI + animations; render guard frames. Floor 1 textures. Floor 1 level in Unity. | **Floor 1 playable start to finish in both builds.** |
| 4 · Nov 16 | Floor exit → next map. Death → back to floor 1, with XP/upgrades saved to a file. Bubble blower. Floor 2 map. | Same features in Unity. Bubble blower model. Floor 2. | Die, respawn stronger, reach floor 2. |
| 5 · Nov 23 *(Thanksgiving, light week)* | Pickups. Water balloon + glow stick. Mini-boss behavior. Floor 3 map. | Throwables. Floor 3 + mini-boss model. | Floor 3 mini-boss can be beaten. |
| 6 · Nov 30 | Slip system (swap art sets). Super Soaker. Floors 4–5. | Slips in Unity. Super Soaker. Floors 4–5. | Slips show up on floor 4. |
| 7 · Dec 7 | Candy cane. Final boss. Sound. Floor 6. | Candy cane. Final boss model. Floor 6. | **The whole game can be beaten.** |
| 8 · Dec 14 | Bug fixes, balance, release build. **No new features.** | Same. | Ship it. |

If a week slips, cut from the bottom of this list first: throwable melee, candy cane, floor 5
mini-boss, real-style versions of minor sprites (slips can use a palette shift instead), enemy rotation
sprites, sound.

## Open questions

1. **What gets submitted?** Both builds, or does one count as "the" game? This decides whether the
   two builds have to match feature for feature.
2. **Colors.** Both builds use Doom's 256-color palette (`art/palette/`). The kid's-drawing style
   (mostly black, white and paper with a few bright scribbles) fits it much better than pastels did,
   and Doom's palette is good at gore. Still, test a cute texture through the palette shader before
   lots of art gets made, in case the colored-pencil colors come out muddy.
3. **Roguelike progression.** Settled for now (Dec 13): nothing carries over. XP and levels were
   removed, and every run starts at floor 1 with 100 health and 20 candy.
4. **Throwable melee** cute version (see Weapons).
5. **The final boss is a real person.** Worth checking that Jean Gourd and your advisor are fine with it.
