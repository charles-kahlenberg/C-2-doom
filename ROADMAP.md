# C^2 Doom — Roadmap

Deadline: end of fall semester (late December 2026). Today: Oct 26 → about 8 weeks.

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
| Look | chromatic, flowery, bubbly, round, pink, pastel | edgy, grungy, sharp, gross |
| Made | **first** | after cute is done |

**Slips** are the core trick. The game flashes the real art for about 2 frames, then snaps back to
cute. They start rare and get more frequent floor by floor. In the engine, a slip just swaps which
texture/sprite set (and palette) gets drawn for a few frames.

## Floors

| Floor | Purpose | New weapon | Boss | Slips |
|---|---|---|---|---|
| 1 | Tutorial. Your cell opens; you **hug** the guard (melee) and take his **candy slingshot**. Learn movement and shooting. Easy enemies. | Candy slingshot | — | none |
| 2 | More enemies. | Bubble blower | — | none |
| 3 | Harder. | (candy cane?) | **Mini-boss:** a horrible creature that's clearly out of place, another of the facility's experiments. First crack in the illusion. | none (the boss is the crack) |
| 4 | Hordes. | Giant Super Soaker (big gun) at the start of floor 4 or 5 | — | start, rare |
| 5 | | | Mini-boss, with lots of slips during the fight | more |
| 6 | The realization. Full gruesome fight. | — | **Final boss** | reality |

## Weapons

The player's hands are drawn together with each weapon as a first-person sprite (Doom-style). The
HUD face is a separate portrait.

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

## What the engine has today vs. what we need

The engine (from kfdf/fake-doom) is a renderer and nothing else. It draws Doom maps, but there's no
game yet:

- **Has:** BSP rendering, sprites, WAD/PWAD loading, map switching, keyboard movement.
- **Missing:** wall collision, mouse look/WASD, a weapon sprite on screen, HUD, shooting,
  projectiles, enemy AI, health/damage, pickups, level exits, death/restart, meta-progression
  saves, sound.

Floors are built as Doom maps in **Ultimate Doom Builder** (or SLADE) and loaded as a PWAD. The engine
already loads PWADs: `dotnet run -- 0 floors.wad`.

## Schedule (one week per row)

Code = Charles (writing it himself to learn C#; Claude explains and reviews). Art = collaborator.

| Week | Code | Art / maps | Done when |
|---|---|---|---|
| 1 · Oct 26 | Builds and runs. WASD + mouse look. Wall collision (slide along walls). | Style sheet (palette, keywords). Hands + slingshot sprite. | You can walk E1M1 without clipping through walls, and the slingshot is drawn on screen. |
| 2 · Nov 2 | Weapon system: hug + slingshot (projectile). HUD: health, ammo, face. | Floor 1 blockout in Doom Builder. Guard sprite. | Shooting a wall spawns a candy projectile. |
| 3 · Nov 9 | Enemy AI (idle → chase → attack → hurt → die). Player damage and death. | Guard animation frames. Floor 1 textures. | **Floor 1 is playable from start to finish.** |
| 4 · Nov 16 | Floor exit → next map. Death → back to floor 1, with XP/upgrades saved to a file. Bubble blower. | Floor 2 map. Bubble blower sprite. | Die, respawn stronger, reach floor 2. |
| 5 · Nov 23 *(Thanksgiving, light week)* | Pickups. Water balloon + glow stick. Mini-boss behavior. | Floor 3 map + mini-boss. | Floor 3 mini-boss can be beaten. |
| 6 · Nov 30 | Slip system (swap art sets). Super Soaker. | Floors 4–5. First "real" art set. | Slips show up on floor 4. |
| 7 · Dec 7 | Candy cane. Final boss. Sound. | Floor 6 + boss. Real-style art for the rest. | **The whole game can be beaten.** |
| 8 · Dec 14 | Bug fixes, balance, release build. **No new features.** | Polish. | Ship it. |

If a week slips, cut from the bottom of this list first: throwable melee, candy cane, floor 5
mini-boss, real-style art for every sprite (slips can use a palette shift instead), sound.

## Open questions

1. **Unity vs. this engine. (Not agreed yet.)** The collaborator wants Unity; Charles wants to keep
   this Raylib engine to learn Raylib and how a game engine actually works. Proposed compromise: the
   game stays here, and the collaborator uses Unity (or Blender) as an **art tool**, building and
   animating the 3D hand and weapon models there and rendering them out as 2D sprite frames.
2. **Colors.** The engine draws in 256 colors using Doom's palette, which is mostly browns and reds,
   so pastels will look muddy. We need our own palette (PLAYPAL + COLORMAP), and it has to be chosen
   **before** lots of art gets made.
3. **Roguelike progression.** What carries over after you die? (XP → stat upgrades? Weapons you keep
   unlocked? Do you restart at floor 1 every time?)
4. **Throwable melee** cute version (see Weapons).
5. **The final boss is a real person.** Worth checking that Jean Gourd and your advisor are fine with it.
