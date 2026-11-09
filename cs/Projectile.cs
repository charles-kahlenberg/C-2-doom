// ============================================================================
// Projectile.cs — a candy fired from the slingshot. It flies in a straight line
// at a fixed height until it hits a wall (or runs out of time), then disappears.
//
// Who does what:
//   Player.Update  → creates one when you fire and adds it to scene.projectiles
//   Scene.Update   → calls Update() on every projectile each frame and removes
//                    the ones that return false
//   MapRenderer    → draws them as yellow dots on the Tab map
// It isn't drawn in the 3D view yet: the renderer only knows the map's own
// things, which never move. Moving sprites come with enemies in week 3.
// ============================================================================
class Projectile {
  // x, y — position on the map. z — height above the map's zero level.
  public double x, y, z;
  // Direction of travel as an arrow of length 1 (copied from the player's facing).
  double dirX, dirY;
  // Frames left before it disappears on its own: 105 frames = 3 seconds.
  int life = 105;

  // C#: `const` values are fixed when the program is compiled.
  const double speed = 20;   // map units per frame (Doom's rockets also do 20)
  const double radius = 4;   // how close to a wall counts as a hit
  const double step = 4;     // move in 4-unit hops, checking for walls after each

  public Projectile(double x, double y, double z, double dirX, double dirY) {
    this.x = x;
    this.y = y;
    this.z = z;
    this.dirX = dirX;
    this.dirY = dirY;
  }

  // Moves one frame. Returns true while it's still flying, false once it has hit
  // a wall or expired (Scene.Update then removes it).
  //
  // Why hop in small steps instead of moving 20 at once: we only check how close
  // we are to walls, not whether we crossed one. A 20-unit jump could start 4
  // units in front of a wall and land 16 units behind it, never seeing it.
  // With 4-unit hops and a 4-unit radius, every wall gets caught.
  // (The player gets away with one big move because its radius, 16, is bigger
  // than its speed, 15. See PushOutOfWalls.)
  public bool Update(Scene scene) {
    life--;
    if (life <= 0) return false;
    // speed / step = 5 hops per frame
    for (int i = 0; i < speed / step; i++) {
      x += dirX * step;
      y += dirY * step;
      if (HitsWall(scene)) return false;
    }
    return true;
  }

  // true if the candy is touching a wall it can't fly past.
  bool HitsWall(Scene scene) {
    foreach (var line in scene.linedefs) {
      // Two-sided line (an opening between two rooms): it only stops the candy
      // if the candy is below the higher floor or above the lower ceiling,
      // i.e. it would smack into a step, a ledge or a closed door.
      // Same opening math as Player.PushOutOfWalls, but for a flying object
      // there's no "step up": it just has to fit between floor and ceiling.
      if (line.backSidedefIdx != -1) {
        var front = scene.sectors[scene.sidedefs[line.frontSidedefIdx].sectorIdx];
        var back  = scene.sectors[scene.sidedefs[line.backSidedefIdx].sectorIdx];
        double openBottom = Math.Max(front.floorHeight, back.floorHeight);
        double openTop    = Math.Min(front.ceilingHeight, back.ceilingHeight);
        if (z > openBottom && z < openTop) continue;   // fits through the opening
      }

      var a = scene.vertexes[line.startVertexIdx];
      var b = scene.vertexes[line.endVertexIdx];
      var (closestX, closestY) = Player.ClosestPointOnWall(a.x, a.y, b.x, b.y, x, y);
      double distX = x - closestX, distY = y - closestY;
      // Compare squared distances: same answer as comparing distances, without
      // the square root (√ is slow, and we're doing this for every wall).
      if (distX * distX + distY * distY < radius * radius) return true;
    }
    return false;
  }
}
