// ============================================================================
// Player.cs — where the player is, which way they face, and how input moves them.
// Program.cs calls Update() once per frame (35 times a second).
//
// Map coordinates are Doom "map units": x grows east, y grows north
// (like a math graph, NOT like screen pixels where y grows downward).
// A wall texture pixel is about 1 unit; the player's eyes are 41 units up.
//
// ----------------------------------------------------------------------------
// ORIGIN AND CHANGES
// Started from Player.cs in kfdf/fake-doom (MIT, https://github.com/kfdf/fake-doom).
// The original was a free camera with no collision: arrow keys to move and
// turn, Alt to strafe, look up/down, zoom. That code is still here (Steps A
// and B, look up/down, zoom, the start position, eye height).
// Changed or added for C^2 Doom:
//   - angle is a double and the facing arrow uses Math.Cos/Sin, so mouse look
//     turns smoothly (the original used a whole-degree lookup table)
//   - WASD strafing and mouse look (Steps B2-B4)
//   - collision with walls, steps, low gaps and monsters (PushApart,
//     PushOutOfWalls, ClosestPointOnWall)
//   - health, damage, death and footsteps
//   - weapons, ammo, firing, melee (hug) and throwables (Steps E-G)
//   - using doors, lifts and exits, item pickups, damaging floors (Steps H-J)
// Major changes below are marked "C2 NEW:" (code added for C^2 Doom) or
// "C2 CHANGE:" (original code that was changed). Search for "C2 " to find them.
// ----------------------------------------------------------------------------
// ============================================================================
class Player {
  // The map the player is in. Needed to look up which room (sector) they're standing in.
  // C#: no "public" means private — only code inside Player can use this field.
  Scene scene;

  // x, y      — position on the map
  // height    — eye height (floor height + 41), recalculated every frame
  // losDx/Dy  — "line of sight": an arrow of length 1 pointing where the player faces.
  //             facing east = (1, 0), north = (0, 1), west = (-1, 0), south = (0, -1)
  // vertAngle — looking up/down, from -1 (down) to 1 (up)
  // fov       — zoom: smaller = zoomed in, bigger = wider view
  // C#: "double" = a number with decimals. Several fields can share one declaration.
  public double x, y, height, losDx, losDy, vertAngle, fov;

  // sectorIdx — index of the sector (room) the player is standing in
  // C#: "int" = a whole number, no decimals.
  public int sectorIdx;

  // C2 CHANGE: angle was an int in the original.
  // angle     — which way the player faces in degrees, kept in 0..360: 0 = east, 90 = north,
  //             180 = west, 270 = south (counter-clockwise, like in math class).
  //             A double (not an int) so small mouse movements add up instead of
  //             being rounded away to 0.
  public double angle;

  // C2 NEW (down to the constructor): body radius, health, HUD face state, weapons,
  //   ammo and pickups.
  // The player's "body": how close (in map units) they can get to a wall.
  // Without it your eyes could touch the wall, and the renderer can't draw
  // a wall that's right on the camera, so you'd see through it. Doom uses 16.
  // C#: `const` = a value fixed when the program is compiled; it can never change.
  // `public` so monsters and projectiles can use it too (as Player.radius).
  public const double radius = 16;

  // health       — shown on the HUD. Monsters, fireballs and slime take it away;
  //                at 0 you're dead (see TakeDamage).
  // maxHealth    — what you start with, always 100.
  // ammo         — (below, with the weapons) how much of each ammo you carry.
  // fireCooldown — frames until you can fire again. Set to 12 on each shot and
  //                counted down by 1 every frame, so at most one shot every 12
  //                frames (about 3 a second). Program.cs also reads it to pick
  //                the weapon's "just fired" picture.
  // hugCooldown  — the same for the hug (melee).
  // hurtTimer, pickupTimer, flashTimer — frames left of the red / yellow /
  //                white (glow stick) screen flash.
  // deadTimer    — frames since you died (Program.cs waits a second before
  //                letting you restart).
  // throwCooldown — frames until you can throw another balloon or glow stick.
  public int health, maxHealth, fireCooldown, hugCooldown, throwCooldown, hurtTimer, pickupTimer, flashTimer, deadTimer;
  // For the status bar face (Program.cs drawFace):
  // faceHurtTimer — frames left of the flinch after a hit.
  // faceHurtSide  — which way the hit came from: -1 left, 1 right, 0 ahead or unknown.
  // faceBigHit    — the last hit took 20 or more, or had no source, so the face shows "ouch".
  // faceGrinTimer — frames left of the grin after picking up a new weapon.
  // fireHeld      — frames the fire key has been held without letting go.
  public int faceHurtTimer, faceHurtSide, faceGrinTimer, fireHeld;
  public bool faceBigHit;

  // --- Weapons -----------------------------------------------------------
  // Each weapon uses one kind of ammo; melee weapons use none.
  // C#: an enum's values are numbers underneath (None = 0, Candy = 1, ...),
  // so `ammo[(int)AmmoType.Candy]` picks the candy count out of the array.
  // Balloons and GlowSticks are the throwables (G and C), not a weapon's ammo.
  public enum AmmoType { None, Candy, Bubbles, Water, Balloons, GlowSticks }
  public int[] ammo = new int[6];
  public static readonly int[] maxAmmo = [0, 200, 300, 100, 10, 10];
  // One row per weapon, in number-key order (1 = hands, 2 = slingshot, ...).
  //   name, realName — what the HUD calls it in the cute and the real world
  //   folder       — art/sprites/<folder>/idle_0.png and fire_0.png (Program.cs)
  //   cooldown     — frames between shots or swings
  //   melee        — hits whoever is right in front of you instead of firing
  //   damage       — each hit does a random amount from minDamage to maxDamage
  //   speed        — how fast the projectile flies (map units per frame)
  //   pellets      — projectiles per shot, fanned out a little (the soaker sprays)
  //   sprite, frames — the projectile's picture (see Scene.Anim)
  //   realSprite   — the projectile's picture in the real world, if it's a
  //                  different thing there (the crossbow's bolt, BOLT in
  //                  art/real-art.wad); null = the same sprite name in both
  // ponytail: water balloon, glow stick and throwable melee aren't here yet;
  // they need an arc and a splash (see ROADMAP).
  public record Weapon(string name, string realName, string folder, AmmoType ammoType, int cooldown, bool melee,
    int minDamage, int maxDamage, double speed, int pellets, string sprite, string frames, string sound,
    string realSprite = null);
  public static readonly Weapon[] Weapons = [
    new("HANDS",         "FISTS",    "hands",        AmmoType.None,    15, true,  10, 20, 0,  1, null,   null,   "DSPUNCH"),
    new("SLINGSHOT",     "CROSSBOW", "slingshot",    AmmoType.Candy,   12, false, 10, 20, 32, 1, "BON1", "ABCD", "DSPISTOL", realSprite: "BOLT"),
    new("CANDY CANE",    "MACHETE",  "candycane",    AmmoType.None,     8, true,  25, 45, 0,  1, null,   null,   "DSCANE"),
    new("BUBBLE BLOWER", "SMG",      "bubbleblower", AmmoType.Bubbles,  4, false,  4,  8, 14, 1, "BUBL", "AB",   "DSBUBBLE"),
    new("SUPER SOAKER",  "SHOTGUN",  "supersoaker",  AmmoType.Water,   20, false,  5, 10, 18, 5, "DROP", "A",    "DSSQUIRT"),
  ];
  // The ammo's name in each world, by AmmoType: (cute, real).
  public static readonly (string cute, string real)[] AmmoNames = [
    ("", ""), ("CANDY", "BOLTS"), ("BUBBLES", "ROUNDS"), ("WATER", "SHELLS"), ("BALLOONS", "GRENADES"), ("GLOW", "FLASH"),
  ];
  public int weapon = 1;                                          // index into Weapons: start with the slingshot
  public bool[] hasWeapon = [true, true, false, false, false];    // hands and slingshot from the start
                                                                  // (just hands on floor 1, see the constructor)
  public Weapon CurrentWeapon => Weapons[weapon];
  // Ammo left for the weapon in your hands (-1 = it needs none).
  public int CurrentAmmo => CurrentWeapon.ammoType == AmmoType.None ? -1 : ammo[(int)CurrentWeapon.ammoType];
  // Switch weapons (number keys, mouse wheel). Ignored for ones you don't have.
  public void SelectWeapon(int idx) {
    if (idx < 0 || idx >= Weapons.Length || !hasWeapon[idx] || idx == weapon) return;
    weapon = idx;
    fireCooldown = 6;   // a short pause while you swap
    swinging = false;   // the pause isn't a shot, so no fire frames
  }
  // true from a shot or swing until the next weapon swap; the HUD plays the
  // weapon's fire frames while this is set and fireCooldown is counting down.
  public bool swinging;

  // Set when you use an exit switch or walk over an exit line; Program.cs
  // then loads the next floor.
  public bool exited;

  // What each item on the map gives you, by Doom thing type number: health,
  // some ammo of one kind, and maybe a weapon (an index into Weapons, -1 = none).
  // Doom's weapon pickups stand in for ours until the floors are built:
  // shotgun = super soaker, chaingun = bubble blower, chainsaw = candy cane.
  // C#: `(int health, ...)` is a tuple with named parts.
  // How close (map units, center to center) you have to walk to an item to
  // pick it up. Every pickup uses it. 32 until Dec 13, doubled to 64.
  public const double PickupRange = 64;
  static Dictionary<int, (int health, AmmoType type, int amount, int weapon)> pickups = new() {
    [2011] = (10, 0, 0, -1), [2012] = (25, 0, 0, -1), [2014] = (1, 0, 0, -1), [2013] = (100, 0, 0, -1),
    [2007] = (0, AmmoType.Candy, 5, -1),    [2048] = (0, AmmoType.Candy, 25, -1),     // candy bag, candy jar
    [2008] = (0, AmmoType.Bubbles, 10, -1), [2049] = (0, AmmoType.Bubbles, 40, -1),   // soap bottle, jug
    [2047] = (0, AmmoType.Water, 10, -1),   [17] = (0, AmmoType.Water, 40, -1),       // water bottle, jug
    [2010] = (0, AmmoType.Balloons, 1, -1), [2046] = (0, AmmoType.Balloons, 4, -1),   // water balloon, bag of them
    [2045] = (0, AmmoType.GlowSticks, 3, -1),                                         // glow sticks
    [8] = (0, AmmoType.Candy, 20, -1),      [2006] = (0, AmmoType.Candy, 40, -1),
    [2001] = (0, AmmoType.Water, 20, 4),    [2002] = (0, AmmoType.Bubbles, 40, 3),
    [2005] = (0, 0, 0, 2),                  [2003] = (0, AmmoType.Candy, 10, -1),
    [2004] = (0, AmmoType.Candy, 10, -1),
    [Scene.SlingshotPickup] = (0, AmmoType.Candy, 0, 1),   // dropped by floor 1's first guard
  };

  // C#: a constructor — runs once when `new Player(scene)` is called.
  // It has the same name as the class and no return type.
  public Player(Scene scene) {
    // C#: `this.scene` is the field; plain `scene` is the parameter with the same name.
    this.scene = scene;
    // Every Doom map has a "thing" of type 1: the player 1 start position.
    // C#: `thing => thing.type == 1` is a lambda — a tiny unnamed function that
    // FindLast calls on each thing until one returns true.
    var thing = Array.FindLast(scene.things, thing => thing.type == 1);
    x = thing.x;
    y = thing.y;
    angle = thing.angle;
    fov = 2;
    // C2 NEW: starting health and candy, and floor 1's fists-only opening.
    // Every run starts the same: 100 health and 20 candy. (Until Dec 13, XP
    // saved in save.txt added 10 health a level; an old save.txt is ignored.)
    maxHealth = 100;
    health = maxHealth;
    ammo[(int)AmmoType.Candy] = 20;
    // Floor 1's opening: only your hands until the first guard drops the slingshot.
    if (scene.fistsOpening) {
      hasWeapon[1] = false;
      weapon = 0;
    }
  }

  // C2 NEW: taking damage.
  // Called by monsters and fireballs (and slime floors) when they hurt you.
  // fromX/fromY: where the hit came from (a monster, a fireball), so the status
  // bar face can flinch toward it. Slime and other hits without a source leave
  // them out, and the face just winces.
  public void TakeDamage(int amount, double fromX = double.NaN, double fromY = double.NaN) {
    if (health <= 0) return;   // already dead
    health = Math.Max(0, health - amount);
    hurtTimer = Math.Min(30, hurtTimer + amount);   // bigger hits flash longer
    faceHurtTimer = 35;
    faceBigHit = amount >= 20 || double.IsNaN(fromX);
    faceHurtSide = 0;
    if (!double.IsNaN(fromX)) {
      double toX = fromX - x, toY = fromY - y, dist = Math.Sqrt(toX * toX + toY * toY);
      // (-losDy, losDx) points to the player's left. Hits from roughly in front
      // or behind keep the face looking straight ahead.
      if (dist > 0) {
        double side = (toX * -losDy + toY * losDx) / dist;
        faceHurtSide = side > 0.3 ? -1 : side < -0.3 ? 1 : 0;
      }
    }
    Sounds.Play(health == 0 ? "DSPLDETH" : "DSPLPAIN");
  }

  // Called once per frame with the keys that are currently held.
  // Footsteps: map units walked per step (at full speed, 15 a frame, 160 is
  // about 3 steps a second) and how loud they are (0-1).
  public const double StepDistance = 160, StepVolume = 0.35;
  double stepLeft = StepDistance;
  public void Update(InputState input) {
    // C2 NEW (down to Step A): timers and death.
    if (hurtTimer > 0) hurtTimer--;
    if (pickupTimer > 0) pickupTimer--;
    if (flashTimer > 0) flashTimer--;
    if (faceHurtTimer > 0) faceHurtTimer--;
    if (faceGrinTimer > 0) faceGrinTimer--;
    fireHeld = input.fire && health > 0 ? fireHeld + 1 : 0;
    // --- Dead: no moving or shooting, the view sinks to the floor -----------
    if (health <= 0) {
      deadTimer++;
      double floor = scene.sectors[sectorIdx].floorHeight;
      height = Math.Max(floor + 8, floor + 41 - deadTimer * 2);
      return;
    }
    // Remember where we started, to see if this frame's move crosses an exit line.
    double oldX = x, oldY = y;
    // --- Step A: forward / back -------------------------------------------
    // dx, dy = which direction to move this frame. Start at "not moving".
    double dx = 0, dy = 0;
    if (input.forward) {
      // Moving forward = moving along the line of sight.
      dx += losDx;
      dy += losDy;
    } else if (input.back) {
      dx -= losDx;
      dy -= losDy;
    }

    // --- Step B: turn, or strafe if Alt is held ---------------------------
    if (input.right) {
      if (input.strafe) {
        // Rotating an arrow (a, b) by 90° clockwise gives (b, -a).
        // So (losDy, -losDx) points to the player's right.
        dx += losDy;
        dy -= losDx;
      } else {
        // Turning right = angle goes DOWN (angles go counter-clockwise).
        // C#: `cond ? a : b` is the ternary operator: "if cond then a else b".
        // So: turn 1° per frame while holding Shift, otherwise 7°.
        angle -= input.creep ? 1 : 7;
        // Keep angle in 0..360 so it never grows without limit.
        if (angle < 0) angle += 360;
      }
    } else if (input.left) {
      if (input.strafe) {
        // (-losDy, losDx) is the line of sight rotated 90° counter-clockwise = left.
        dx -= losDy;
        dy += losDx;
      } else {
        angle += input.creep ? 1 : 7;
        if (angle >= 360) angle -= 360;
      }
    }
    // --- Step B2: strafe with A / D ----------------------------------------
    // C2 NEW: Steps B2-B4, A/D strafing and mouse look.
    if (input.strafeRight) {
      dx += losDy;
      dy -= losDx;
    }
    if (input.strafeLeft) {
      dx -= losDy;
      dy += losDx;
    }
    
    // --- Step B3: turn horizontally with the mouse ---------------------------
    // mouseDx = how many pixels the mouse moved right this frame; MouseSpeed is
    // the sensitivity (degrees per pixel, 0.2 at the title screen's default
    // MOUSE setting of 5). Mouse right → angle goes down → turn right.
    angle -= (input.mouseDx * GameSettings.MouseSpeed);
    // Wrap back into 0..360. C#: `%` is the remainder, and it works on doubles too.
    // A negative number's remainder is negative (-10 % 360 == -10), so adding
    // 360 and taking the remainder again makes it positive.
    angle = (angle % 360 + 360) % 360;

    // --- Step B4: turn vertically with the mouse -----------------------------
    // Screen Y grows downward, so moving the mouse up gives a negative mouseDy.
    // Subtracting flips it: mouse up → vertAngle goes up → you look up.
    vertAngle -= input.mouseDy * 0.025 * GameSettings.MouseSpeed;   // 0.005 at the default
    // C#: Math.Clamp(value, min, max) keeps value inside min..max.
    vertAngle = Math.Clamp(vertAngle, -1, 1);
    
    // --- Step C: actually move ----------------------------------------------
    // C#: `!=` means "not equal", `||` means "or".
    if (dx != 0 || dy != 0) {
      // Forward + strafe gives a diagonal arrow about 1.41 long, which would
      // move you 41% faster. Dividing by the length "normalizes" it back to 1,
      // so speed is the same in every direction.
      double len = Math.Sqrt(dx * dx + dy * dy);
      double speed = input.creep ? 2 : 15;   // map units per frame
      // Move first, even if that puts us a little inside a wall's radius...
      x += dx / len * speed;
      y += dy / len * speed;
      // C2 NEW: collision. The original moved you straight through walls.
      // ...then shove ourselves back out: first out of monsters, then out of
      // walls (walls go last so a monster can never push us into one).
      // See PushApart and PushOutOfWalls below.
      foreach (var monster in scene.monsters) {
        if (monster.Solid) PushApart(ref x, ref y, radius + monster.Radius, monster.X, monster.Y);
      }
      PushOutOfWalls(scene, ref x, ref y, radius, scene.sectors[sectorIdx].floorHeight);
    }
    // --- Footsteps: one every StepDistance units actually walked --------------
    // C2 NEW: footsteps.
    // Walking into a wall moves you nowhere, so it makes no steps; creeping
    // (Shift) makes them slowly. The sound is Sounds.Step (see Sounds.cs).
    // A teleport or a new floor jumps far, so one frame counts 40 units at most.
    stepLeft -= Math.Min(40, Math.Sqrt((x - oldX) * (x - oldX) + (y - oldY) * (y - oldY)));
    if (stepLeft <= 0) {
      stepLeft += StepDistance;
      Sounds.Play(Sounds.Step, StepVolume, pitch: 0.9 + 0.2 * Random.Shared.NextDouble());
    }

    // --- Look up / down (R / F) ---------------------------------------------
    if (input.up) {
      vertAngle += input.creep ? 0.01 : 0.07;
      if (vertAngle > 1) vertAngle = 1;     // clamp so you can't look too far
    }
    if (input.down) {
      vertAngle -= input.creep ? 0.01 : 0.07;
      if (vertAngle < -1) vertAngle = -1;
    }

    // --- Zoom (Z / X) -------------------------------------------------------
    // C#: `fov /= 1.06` is short for `fov = fov / 1.06`.
    if (input.zoomIn) {
      fov /= input.creep ? 1.01 : 1.06;
      if (fov < 0.1) fov = 0.1;
    }
    if (input.zoomOut) {
      fov *= input.creep ? 1.01 : 1.06;
      if (fov > 10) fov = 10;
    }

    // --- Step D: bookkeeping for the renderer -------------------------------
    // C2 CHANGE: the original read Scene.Sins[angle], a whole-degree table.
    // Recompute the line-of-sight arrow from the angle.
    // (cos, sin) of the angle is the facing arrow: cos(0°) = 1, sin(0°) = 0 → east.
    // C#: Math.Cos / Math.Sin work in radians, not degrees. A full circle is
    // 360° = 2π radians, so multiplying by π/180 converts degrees to radians.
    // Using the exact angle (not a whole-degree lookup table) makes turning smooth.
    double rad = angle * Math.PI / 180;
    losDx = Math.Cos(rad);
    losDy = Math.Sin(rad);
    // Which room are we in now? (Walks the map's BSP tree — see Scene.FindSectorIdx.)
    sectorIdx = scene.FindSectorIdx(x, y);
    // C#: `ref` gives direct access to the array element instead of a copy.
    ref var sector = ref scene.sectors[sectorIdx];
    // Eyes sit 41 units above the floor, but never above the ceiling.
    // This is why you walk up stairs automatically.
    height = Math.Min(sector.floorHeight + 41, sector.ceilingHeight - 1);

    // --- Step E: fire (or swing) the weapon in your hands ---------------------
    // C2 NEW: Steps E-J and everything below them (weapons, melee, throwables,
    //   use/doors/exits, pickups, damaging floors and the collision helpers).
    // C#: `x--` subtracts 1 from x.
    if (fireCooldown > 0) fireCooldown--;
    var w = CurrentWeapon;
    if (input.fire && fireCooldown == 0 && CurrentAmmo != 0) {
      fireCooldown = w.cooldown;
      swinging = true;
      Sounds.Play(w.sound, 0.5);
      if (w.melee) {
        Melee(w.minDamage, w.maxDamage);
      } else {
        ammo[(int)w.ammoType]--;
        // Aiming up/down: looking up by vertAngle moves the horizon down by
        // height × vertAngle / fov pixels, and one map unit away is width / fov
        // pixels wide, so the middle of the screen climbs 200/320 × vertAngle
        // units per unit forward. The shot flies at that slope and goes where
        // the middle of the screen points.
        double slope = 0.625 * vertAngle;
        // BUBL and DROP come from the generated placeholder WADs. Without
        // them, show Doom's health bonus (BON1) instead of crashing.
        var picture = scene.HasSprite(w.sprite + w.frames[0] + "0")
          ? scene.Anim(w.sprite, w.frames) : scene.Anim("BON1", "ABCD");
        // In the real world it may be something else (a bolt, not candy).
        // Without art/real-art.wad it stays the same picture.
        var realPicture = w.realSprite != null && scene.HasSprite(w.realSprite + "A0")
          ? scene.Anim(w.realSprite, "A") : null;
        for (int i = 0; i < w.pellets; i++) {
          // Fan the pellets out: turn each one's direction by a small angle
          // (0 for a single shot). Rotating (dx, dy) by a: (dx·cos − dy·sin, dx·sin + dy·cos).
          double a = w.pellets == 1 ? 0 : (i - (w.pellets - 1) / 2.0) * 0.05;
          double dirX = losDx * Math.Cos(a) - losDy * Math.Sin(a);
          double dirY = losDx * Math.Sin(a) + losDy * Math.Cos(a);
          scene.projectiles.Add(new Projectile(x, y, height - 8, dirX, dirY, slope,
            w.speed, Random.Shared.Next(w.minDamage, w.maxDamage + 1), true, picture) { realSprite = realPicture });
        }
      }
    }

    // --- Step F: hug (melee) ------------------------------------------------
    // Right mouse / Q hugs with whatever you're holding.
    if (hugCooldown > 0) hugCooldown--;
    if (input.hug && hugCooldown == 0) {
      hugCooldown = 15;
      Sounds.Play("DSPUNCH", 0.6);
      Melee(10, 20);
    }

    // --- Step G: throwables ----------------------------------------------------
    // G throws a water balloon (really a grenade), C a glow stick (really a
    // flashbang). They fly in an arc, land, and go off a moment later; see
    // Projectile.cs for what they do.
    if (throwCooldown > 0) throwCooldown--;
    if (throwCooldown == 0 && (input.throwBalloon || input.throwGlow)) {
      var type = input.throwBalloon ? AmmoType.Balloons : AmmoType.GlowSticks;
      if (ammo[(int)type] > 0) {
        ammo[(int)type]--;
        throwCooldown = 20;
        Sounds.Play("DSPUNCH", 0.4);
        scene.projectiles.Add(Projectile.Throw(scene, x, y, height - 8, losDx, losDy, vertAngle,
          type == AmmoType.Balloons ? Projectile.Kind.Balloon : Projectile.Kind.GlowStick));
      }
    }

    // --- Step H: E (use), exits, doors and walk-over lines --------------------
    // Line types from Doom map editors: 11 = exit switch, 51 = secret exit
    // switch (you press E at them), 52 = exit line, 124 = secret exit line
    // (you walk over them). Doors and lifts are in Movers.cs.
    // E works on the nearest usable line within 64 units (Doom's reach) in
    // front of you, so a door and a switch side by side don't both go off.
    int useIdx = -1;
    double useDist = 64 * 64;
    for (int i = 0; i < scene.linedefs.Length; i++) {
      ref var line = ref scene.linedefs[i];
      if (line.lineType == 52 || line.lineType == 124) {
        if (scene.Crosses(line, oldX, oldY, x, y, out _)) exited = true;
        continue;
      }
      if (line.lineType != 0 && (oldX != x || oldY != y) && scene.Crosses(line, oldX, oldY, x, y, out _)) {
        scene.movers.Cross(i);
      }
      bool usable = line.lineType == 11 || line.lineType == 51 || Movers.IsUsable(line.lineType);
      if (!input.use || !usable) continue;
      var a = scene.vertexes[line.startVertexIdx];
      var b = scene.vertexes[line.endVertexIdx];
      var (closestX, closestY) = ClosestPointOnWall(a.x, a.y, b.x, b.y, x, y);
      double toX = closestX - x, toY = closestY - y;
      double d2 = toX * toX + toY * toY;
      if (d2 < useDist && toX * losDx + toY * losDy > 0) {
        useIdx = i;
        useDist = d2;
      }
    }
    if (useIdx != -1) {
      short type = scene.linedefs[useIdx].lineType;
      if (type == 11 || type == 51) {
        Sounds.Play("DSSWTCHX");
        exited = true;
      } else {
        scene.movers.Use(useIdx);
      }
    }

    // --- Step I: pick things up -----------------------------------------------
    // Walk within PickupRange units of an item to take it, but only if it helps:
    // health when you're hurt, candy when you're not full.
    for (int i = 0; i < scene.mapThingCount; i++) {
      ref var thing = ref scene.things[i];
      // C#: `out var item` fills `item` if the type is in the table.
      if (thing.hidden || !pickups.TryGetValue(thing.type, out var item)) continue;
      double dx2 = thing.x - x, dy2 = thing.y - y;
      if (dx2 * dx2 + dy2 * dy2 > PickupRange * PickupRange) continue;
      int t = (int)item.type;
      bool newWeapon = item.weapon >= 0 && !hasWeapon[item.weapon];
      if (item.health > 0 && health < maxHealth) {
        health = Math.Min(maxHealth, health + item.health);
      } else if (newWeapon || item.amount > 0 && ammo[t] < maxAmmo[t]) {
        ammo[t] = Math.Min(maxAmmo[t], ammo[t] + item.amount);
        if (newWeapon) {
          hasWeapon[item.weapon] = true;
          SelectWeapon(item.weapon);   // like Doom: a new weapon goes straight into your hands
          faceGrinTimer = 70;          // and the face grins for two seconds
        }
      } else {
        continue;
      }
      thing.hidden = true;   // gone from the map
      pickupTimer = 6;
      Sounds.Play(newWeapon ? "DSWPNUP" : "DSITEMUP");
    }

    // --- Step J: slime and lava floors ----------------------------------------
    // Doom sector types 7, 5 and 16 (and 4, which also blinks) hurt 5, 10 or 20
    // every 32 frames (about once a second) while you stand in them.
    if (scene.frameCount % 32 == 0) {
      // C#: a switch expression with `or` patterns; `_` = anything else.
      int burn = sector.type switch { 7 => 5, 5 => 10, 16 or 4 => 20, _ => 0 };
      if (burn > 0) TakeDamage(burn);
    }
  }

  // Hits the first live monster within reach that's roughly in front of us:
  // the arrow to it, made length 1, must point within ~45° of where we face
  // (dot product above 0.7). Used by the hug, the hands and the candy cane.
  void Melee(int minDamage, int maxDamage) {
    foreach (var monster in scene.monsters) {
      if (!monster.Solid) continue;
      double dx2 = monster.X - x, dy2 = monster.Y - y;
      double dist = Math.Sqrt(dx2 * dx2 + dy2 * dy2);
      if (dist > Monster.meleeRange + monster.HitRadius) continue;
      if ((dx2 * losDx + dy2 * losDy) / dist < 0.7) continue;
      monster.TakeDamage(Random.Shared.Next(minDamage, maxDamage + 1), this);
      break;
    }
  }

  // Pushes point (x, y) straight away from (otherX, otherY) until they're at
  // least minDist apart: two circles that bump instead of overlapping.
  // Used for you vs. monsters and monsters vs. each other.
  // C#: `ref double x` means the method changes the caller's variable itself.
  public static void PushApart(ref double x, ref double y, double minDist, double otherX, double otherY) {
    double awayX = x - otherX, awayY = y - otherY;
    double dist = Math.Sqrt(awayX * awayX + awayY * awayY);
    if (dist < minDist && dist > 0) {
      x += awayX / dist * (minDist - dist);
      y += awayY / dist * (minDist - dist);
    }
  }

  // Wall collision. For every wall we're closer to than `radius` (solid walls,
  // plus openings too high to step up or too short to fit through), push
  // the player straight away from the wall until they're exactly `radius` away.
  //
  //   before:   p (only 10 from the wall)       after:   p (16 from the wall)
  //             ┊                                        ┊
  //   a ━━━━━━━━•━━━━━ b                        a ━━━━━━━•━━━━━━ b
  //
  // Why this slides along walls: the push only undoes the part of your move
  // that went INTO the wall. The part that went ALONG the wall is left over,
  // so you glide along it at any angle, and you always stop exactly `radius` away.
  //
  // Can a move skip right through a wall? No: a move is at most 15 units, and
  // you start every frame at least 16 from every wall, so you can't reach the
  // other side in one frame.
  // ponytail: one pass over the walls; in a sharp (< 90°) corner one push can
  // nudge you into the other wall for a frame. Loop twice if that ever shows.
  // ponytail: if speed ever goes above radius, fast moves could skip walls; add a crossing test then.
  // It's `static` with the position passed in by `ref`, so monsters use it too
  // (with their own radius and floor). myFloor = the floor you're standing on,
  // to decide whether a step is too high.
  // C#: `void` = this method doesn't return anything.
  public static void PushOutOfWalls(Scene scene, ref double x, ref double y, double radius, double myFloor) {
    // C#: foreach runs the block once for every item in the array.
    foreach (var line in scene.linedefs) {
      // 1. two-sided lines (backSidedefIdx is -1 when there's no back side) are
      //    openings between two rooms. They only count as a wall if you can't
      //    fit through:
      //
      //      ceiling ━━━━━━┓          openTop    = the lower of the two ceilings
      //                    ┃  gap     openBottom = the higher of the two floors
      //              ┏━━━━━┛          blocked if the step up from our floor is
      //      floor ━━┛ step           over 24, or the gap is under 56 tall.
      //
      //    A closed door is a sector whose ceiling sits on its floor, so its gap
      //    is 0 and it blocks. Open the door and the gap grows, so you pass.
      if (line.backSidedefIdx != -1) {
        var front = scene.sectors[scene.sidedefs[line.frontSidedefIdx].sectorIdx];
        var back  = scene.sectors[scene.sidedefs[line.backSidedefIdx].sectorIdx];
        double openBottom = Math.Max(front.floorHeight, back.floorHeight);
        double openTop    = Math.Min(front.ceilingHeight, back.ceilingHeight);
        bool tooHighToStep = openBottom - myFloor > 24;
        bool tooShort      = openTop - openBottom < 56;

        // C#: `!` means "not". Neither problem → walk through, skip to the next line.
        if (!tooHighToStep && !tooShort) continue;
      }

      // 2. the wall's two ends
      var a = scene.vertexes[line.startVertexIdx];
      var b = scene.vertexes[line.endVertexIdx];

      // 3. the spot on the wall closest to us, and the arrow from there to us
      // C#: this unpacks the two numbers ClosestPointOnWall returns into two variables.
      var (closestX, closestY) = ClosestPointOnWall(a.x, a.y, b.x, b.y, x, y);
      double awayX = x - closestX, awayY = y - closestY;
      double dist = Math.Sqrt(awayX * awayX + awayY * awayY);

      // 4. too close? Move along that arrow by however much we're short.
      //    awayX / dist makes it length 1; times (radius - dist) makes it the
      //    exact length that puts us back at `radius`.
      //    (dist > 0 just avoids dividing by zero if we're exactly on the wall.)
      // C#: `&&` means "and".
      if (dist < radius && dist > 0) {
        x += awayX / dist * (radius - dist);
        y += awayY / dist * (radius - dist);
      }
    }
  }

  // ClosestPointOnWall: which spot on the wall a→b is closest to point p?
  //
  //        p
  //        ┊
  //   a ━━━•━━━━━━━━━ b
  //     closest point
  //
  // If p is past an end of the wall, the closest spot is that end itself,
  // so walls act as if they have round ends: no snagging on corners.
  // C#: `(double, double)` as the return type means it returns two numbers at
  // once (a "tuple"), written as `return (theX, theY);`.
  // C#: `static` = it belongs to the Player class, not to one player. It only
  // uses its parameters (never x, y or scene), so it doesn't need a player.
  // `public static` lets other classes call it as Player.ClosestPointOnWall(...),
  // which is how Projectile reuses it.
  public static (double, double) ClosestPointOnWall(double ax, double ay, double bx, double by, double px, double py) {
    double wallX = bx - ax, wallY = by - ay;   // arrow along the wall, from a to b
    // t = how far along the wall the closest point is: 0 = at a, 1 = at b,
    // 0.5 = halfway. (This is the "dot product" of a→p with the wall arrow,
    // divided by the wall's length squared.)
    double t = ((px - ax) * wallX + (py - ay) * wallY) / (wallX * wallX + wallY * wallY);
    // Past an end, t goes below 0 or above 1; clamp it back onto the wall.
    t = Math.Clamp(t, 0, 1);
    // Start at a and walk t of the way along the wall.
    return (ax + t * wallX, ay + t * wallY);
  }
}
