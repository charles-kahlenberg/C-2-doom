// ============================================================================
// Projectile.cs — a candy fired from the slingshot, or a monster's fireball.
// It flies in a straight line (climbing or dropping at a fixed slope) until it
// hits a wall, floor, ceiling or someone, or runs out of time.
//
// Who does what:
//   Player.Update / Monster  → create one and add it to scene.projectiles
//   Scene.Update             → calls Update() on every projectile each frame and
//                              removes the ones that return false
//   Scene.LinkThings         → copies each one into a spare Thing slot, so the
//                              3D view draws it like any other sprite
//   MapRenderer              → draws them as yellow dots on the Tab map
// ============================================================================
class Projectile {
  // x, y — position on the map. z — height of its middle above the map's zero level.
  public double x, y, z;
  // Direction of travel as an arrow of length 1, and dz = how much z changes
  // per map unit flown (0 = flat, 0.5 = climbs 1 unit every 2 flown).
  double dirX, dirY, dz;
  double speed;          // map units per frame
  int damage;
  // true = candy from the player (hurts monsters), false = a monster's (hurts you)
  bool fromPlayer;
  // The animation the 3D view shows (see Scene.Anim).
  public ThingType.DataEntry sprite;
  // Frames left before it disappears on its own: 105 frames = 3 seconds.
  int life = 105;

  // C#: `const` values are fixed when the program is compiled.
  const double radius = 4;   // how close to a wall counts as a hit
  const double step = 4;     // move in hops of at most 4 units, checking after each

  public Projectile(double x, double y, double z, double dirX, double dirY, double dz,
                    double speed, int damage, bool fromPlayer, ThingType.DataEntry sprite) {
    this.x = x;
    this.y = y;
    this.z = z;
    this.dirX = dirX;
    this.dirY = dirY;
    this.dz = dz;
    this.speed = speed;
    this.damage = damage;
    this.fromPlayer = fromPlayer;
    this.sprite = sprite;
  }

  // Moves one frame. Returns true while it's still flying, false once it has hit
  // something or expired (Scene.Update then removes it).
  //
  // Why hop in small steps instead of moving 20 at once: we only check how close
  // we are to walls, not whether we crossed one. A 20-unit jump could start 4
  // units in front of a wall and land 16 units behind it, never seeing it.
  // With hops of 4 or less and a 4-unit radius, every wall gets caught.
  // (The player gets away with one big move because its radius, 16, is bigger
  // than its speed, 15. See PushOutOfWalls.)
  public bool Update(Scene scene, Player player) {
    life--;
    if (life <= 0) return false;
    // e.g. speed 10 → 3 hops of 3.33. C#: (int) drops the decimals.
    int hops = (int)Math.Ceiling(speed / step);
    double hop = speed / hops;
    for (int i = 0; i < hops; i++) {
      x += dirX * hop;
      y += dirY * hop;
      z += dz * hop;
      if (HitsWall(scene)) return false;
      // Below the floor or above the ceiling of the room it's in now?
      var sector = scene.sectors[scene.FindSectorIdx(x, y)];
      if (z < sector.floorHeight || z > sector.ceilingHeight) return false;
      if (HitsSomeone(scene, player)) return false;
    }
    return true;
  }

  // Candy hits the first live monster it touches; a fireball hits the player.
  // Touching = closer than the two radii added together, and between their
  // feet and the top of their head.
  bool HitsSomeone(Scene scene, Player player) {
    if (fromPlayer) {
      foreach (var monster in scene.monsters) {
        if (!monster.Solid || !Touches(monster.X, monster.Y, monster.Radius, monster.Floor, Monster.height)) continue;
        monster.TakeDamage(damage, player);
        return true;
      }
    } else if (player.health > 0 && Touches(player.x, player.y, Player.radius, player.height - 41, 56)) {
      Sounds.Play("DSFIRXPL");
      player.TakeDamage(damage);
      return true;
    }
    return false;
  }
  bool Touches(double otherX, double otherY, double otherRadius, double bottom, double height) {
    double dx = x - otherX, dy = y - otherY;
    double reach = otherRadius + radius;
    return dx * dx + dy * dy < reach * reach && z >= bottom && z <= bottom + height;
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
