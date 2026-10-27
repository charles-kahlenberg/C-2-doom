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
      // Work out where we'd end up, but don't move yet.
      // C#: these are local variables — they only exist inside this `if` block.
      double newX = x + dx / len * speed;
      double newY = y + dy / len * speed;

      // Wall collision: try the full move, then just its x part, then just its
      // y part. The first one that isn't blocked wins; if none are, stay put.
      // Trying x and y separately is what makes you slide along a wall you
      // walk into at an angle, instead of stopping dead.
      // C#: `!` means "not", so `!Blocked(...)` reads "is not blocked".
      if (!Blocked(x, y, newX, newY)) {
        x = newX;
        y = newY;
      } else if (!Blocked(x, y, newX, y)) {
        x = newX;
        // y does not change
      } else if (!Blocked(x, y, x, newY)) {
        // x does not change
        y = newY;
      }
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
  }

  // true if walking from (x1, y1) to (x2, y2) would go through a wall.
  // C#: `bool` before the name is the return type: this method answers true/false.
  // No `public`, so only Player can call it.
  bool Blocked(double x1, double y1, double x2, double y2) {
    // C#: foreach runs the block once for every item in the array.
    foreach (var line in scene.linedefs) {
      // 1. skip two-sided lines for now (backSidedefIdx is -1 when there's no back side)
      if (line.backSidedefIdx != -1) continue;

      // 2. the wall's two ends
      var a = scene.vertexes[line.startVertexIdx];
      var b = scene.vertexes[line.endVertexIdx];

      // 3. does the move (x1,y1)→(x2,y2) cross the wall a→b?
      //    Check 1: which side of the wall are the start and end of the move on?
      double s1 = Side(a.x, a.y, b.x, b.y, x1, y1);   // where we are now
      double s2 = Side(a.x, a.y, b.x, b.y, x2, y2);   // where we want to go
      //    Check 2: which side of the move are the wall's two ends on?
      //    (Side treats a line as endless, so this makes sure we cross the
      //    real wall between a and b, not just its imaginary extension.)
      double s3 = Side(x1, y1, x2, y2, a.x, a.y);     // wall end a
      double s4 = Side(x1, y1, x2, y2, b.x, b.y);     // wall end b

      // Opposite sides ⇔ one value is + and the other −, so their product is −.
      // Both checks must say "opposite" for the move to go through the wall.
      // C#: `&&` means "and".
      if (s1 * s2 < 0 && s3 * s4 < 0) {
        return true;   // found a wall in the way — no need to check the rest
      }
    }
    return false;   // checked every wall, none in the way
  }
  
  // Side: which side of the line a→b is the point p on?
  //   positive → p is on the LEFT  of the line (standing at a, looking toward b)
  //   negative → p is on the RIGHT
  //   0        → p is exactly ON the line
  //
  // How it works — two arrows that both start at a:
  //   line arrow:  a → b   = (bx - ax, by - ay)   which way the line points
  //   point arrow: a → p   = (px - ax, py - ay)   which way p is from a
  // The formula `lineX * pointY - lineY * pointX` is the 2D "cross product".
  // It measures how far you have to turn left to get from the line arrow
  // to the point arrow. Turn left = positive, turn right = negative,
  // no turn (p lies straight along the line) = 0.
  //
  // Worked example: a = (0, 0), b = (10, 0), so the line points east.
  //
  //            p = (5, 3)                 10 * 3  - 0 * 5 =  30  → left
  //   a ━━━━━━━━━━━━━━━━━━━ b  → east
  //            p = (5, -3)                10 * -3 - 0 * 5 = -30  → right
  //
  //   p = (20, 0)  → 10 * 0 - 0 * 20 = 0  → on the line
  //
  // Notice that last one: (20, 0) is past b, yet it still counts as "on the
  // line". Side treats the line as going on forever in both directions,
  // past a and past b. That's why Blocked needs a second check — to make
  // sure the move passes between a and b, not just across the endless line.
  //
  // The size of the number doesn't matter here (it's twice the area of the
  // triangle a, b, p). Blocked only looks at whether it's +, − or 0.
  double Side(double ax, double ay, double bx, double by, double px, double py) {
    return (bx - ax) * (py - ay) - (by - ay) * (px - ax);
  }
}
