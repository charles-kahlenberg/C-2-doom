// ============================================================================
// Player.cs — where the player is, which way they face, and how input moves them.
// Program.cs calls Update() once per frame (35 times a second).
//
// Map coordinates are Doom "map units": x grows east, y grows north
// (like a math graph, NOT like screen pixels where y grows downward).
// A wall texture pixel is about 1 unit; the player's eyes are 41 units up.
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

  // angle     — which way the player faces in degrees, kept in 0..360: 0 = east, 90 = north,
  //             180 = west, 270 = south (counter-clockwise, like in math class).
  //             A double (not an int) so small mouse movements add up instead of
  //             being rounded away to 0.
  public double angle;

  // The player's "body": how close (in map units) they can get to a wall.
  // Without it your eyes could touch the wall, and the renderer can't draw
  // a wall that's right on the camera, so you'd see through it. Doom uses 16.
  // C#: `const` = a value fixed when the program is compiled; it can never change.
  const double radius = 16;

  // health       — shown on the HUD. Nothing hurts you yet (enemies come in week 3).
  // ammo         — candy left for the slingshot. Each shot uses one.
  // fireCooldown — frames until you can fire again. Set to 12 on each shot and
  //                counted down by 1 every frame, so at most one shot every 12
  //                frames (about 3 a second). Program.cs also reads it to pick
  //                the weapon's "just fired" picture.
  // C#: `= 100` gives a field its starting value when the Player is created.
  public int health = 100, ammo = 20, fireCooldown;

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
  }

  // Called once per frame with the keys that are currently held.
  public void Update(InputState input) {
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
    if (input.strafeRight) {
      dx += losDy;
      dy -= losDx;
    }
    if (input.strafeLeft) {
      dx -= losDy;
      dy += losDx;
    }
    
    // --- Step B3: turn horizontally with the mouse ---------------------------
    // mouseDx = how many pixels the mouse moved right this frame; 0.2 is the
    // sensitivity (degrees per pixel). Mouse right → angle goes down → turn right.
    angle -= (input.mouseDx * 0.2);
    // Wrap back into 0..360. C#: `%` is the remainder, and it works on doubles too.
    // A negative number's remainder is negative (-10 % 360 == -10), so adding
    // 360 and taking the remainder again makes it positive.
    angle = (angle % 360 + 360) % 360;

    // --- Step B4: turn vertically with the mouse -----------------------------
    // Screen Y grows downward, so moving the mouse up gives a negative mouseDy.
    // Subtracting flips it: mouse up → vertAngle goes up → you look up.
    vertAngle -= input.mouseDy * 0.005;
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
      // ...then shove ourselves back out. See PushOutOfWalls below.
      PushOutOfWalls();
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

    // --- Step E: fire the slingshot -----------------------------------------
    // C#: `x--` subtracts 1 from x.
    if (fireCooldown > 0) fireCooldown--;
    if (input.fire && fireCooldown == 0 && ammo > 0) {
      ammo--;
      fireCooldown = 12;
      // Launch a candy from just below eye level, flying the way we face.
      // It's added to the scene, which moves it every frame (see Projectile.cs).
      // ponytail: flies flat and ignores looking up/down; aim with vertAngle once there are enemies to hit.
      scene.projectiles.Add(new Projectile(x, y, height - 8, losDx, losDy));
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
  // C#: `void` = this method doesn't return anything. No `public`, so only Player can call it.
  void PushOutOfWalls() {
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
        double myFloor = scene.sectors[sectorIdx].floorHeight;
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
