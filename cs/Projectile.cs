// ============================================================================
// Projectile.cs — a candy fired from the slingshot, or a monster's fireball.
// It flies in a straight line (climbing or dropping at a fixed slope) until it
// hits a wall, floor, ceiling or someone, or runs out of time.
// Throwables (a water balloon or a glow stick, see Throw at the bottom) fly
// in an arc instead, land, and go off a moment later.
//
// Who does what:
//   Player.Update / Monster  → create one and add it to scene.projectiles
//   Scene.Update             → calls Update() on every projectile each frame and
//                              removes the ones that return false
//   Scene.LinkThings         → copies each one into a spare Thing slot, so the
//                              3D view draws it like any other sprite
//   MapRenderer              → draws them as yellow dots on the Tab map
//
// ----------------------------------------------------------------------------
// NEW FILE for C^2 Doom: not part of kfdf/fake-doom (MIT, https://github.com/kfdf/fake-doom).
// ----------------------------------------------------------------------------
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
  // The picture in the real world when it's a different thing there (the
  // crossbow's bolt); null = `sprite` in both. Scene.LinkThings picks.
  public ThingType.DataEntry realSprite;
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
    // Monsters' shots are slower than candy, so give them longer to fly:
    // about 1200 map units, the same reach whatever their speed.
    if (!fromPlayer) life = (int)(1200 / speed);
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
    if (kind != Kind.Shot) return UpdateThrown(scene, player);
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
  //
  // For candy, "touching" counts the candy's own picture too, not just its
  // 4-unit middle: if the candy you see overlaps the monster you see, it hits.
  bool HitsSomeone(Scene scene, Player player) {
    if (fromPlayer) {
      var look = !Scene.cute && realSprite != null ? realSprite : sprite;
      double size = Math.Max(radius, scene.DrawnSize(look).reach);
      foreach (var monster in scene.monsters) {
        if (!monster.Solid || !Touches(monster.X, monster.Y, monster.HitRadius, monster.Floor, monster.HitHeight, size)) continue;
        monster.TakeDamage(damage, player);
        return true;
      }
    } else if (player.health > 0 && Touches(player.x, player.y, Player.radius, player.height - 41, 56)) {
      Sounds.Play("DSFIRXPL");
      player.TakeDamage(damage, x, y);
      return true;
    }
    return false;
  }
  bool Touches(double otherX, double otherY, double otherRadius, double bottom, double height, double size = radius) {
    double dx = x - otherX, dy = y - otherY;
    double reach = otherRadius + size;
    double extra = size - radius;   // 0 for a fireball against you
    return dx * dx + dy * dy < reach * reach && z >= bottom - extra && z <= bottom + height + extra;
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

  // --- Throwables ---------------------------------------------------------
  // Balloon   = a water balloon (real: a grenade). Lands, sits for about 3
  //             seconds, then pops and hurts everyone close by who it can see,
  //             you included (half as much), so throw it far.
  // GlowStick = a glow stick (real: a flashbang). Lands, and a second later
  //             flashes: every monster who can see it is stunned for 4 seconds
  //             (bosses for 2).
  public enum Kind { Shot, Balloon, GlowStick }
  public Kind kind = Kind.Shot;
  double vx, vy, vz;     // velocity in map units per frame (thrown things only)
  bool landed;
  int fuse;              // frames until it goes off

  const double balloonRange = 160, glowRange = 320;

  // Makes a throwable leaving the player's hands. (dirX, dirY) is where they
  // face; vertAngle (-1..1, looking down..up) throws it higher or lower.
  // C#: a `static` method belongs to the class, not to one projectile, so it
  // can build and return a new one: Projectile.Throw(...).
  public static Projectile Throw(Scene scene, double x, double y, double z,
                                 double dirX, double dirY, double vertAngle, Kind kind) {
    var sprite = kind == Kind.Balloon
      ? (scene.HasSprite("ROCKA0") ? scene.Anim("ROCK", "A") : scene.Anim("BON1", "ABCD"))
      : (scene.HasSprite("PVISA0") ? scene.Anim("PVIS", "AB") : scene.Anim("BON1", "ABCD"));
    return new Projectile(x, y, z, dirX, dirY, 0, 12, 0, true, sprite) {
      kind = kind,
      vx = dirX * 12,
      vy = dirY * 12,
      vz = 5 + 7 * vertAngle,
      fuse = kind == Kind.Balloon ? 105 : 35,
    };
  }

  bool UpdateThrown(Scene scene, Player player) {
    var sector = scene.sectors[scene.FindSectorIdx(x, y)];
    if (!landed) {
      // Fly: move in small hops like a shot; a wall stops it dead and it drops.
      double speedNow = Math.Sqrt(vx * vx + vy * vy);
      int hops = Math.Max(1, (int)Math.Ceiling(speedNow / step));
      for (int i = 0; i < hops && (vx != 0 || vy != 0); i++) {
        x += vx / hops;
        y += vy / hops;
        if (HitsWall(scene)) {
          x -= vx / hops;
          y -= vy / hops;
          vx = vy = 0;
        }
      }
      sector = scene.sectors[scene.FindSectorIdx(x, y)];
      z += vz;
      vz -= 1;   // gravity: Doom pulls things down 1 unit per frame, every frame
      if (z > sector.ceilingHeight - 4) {
        z = sector.ceilingHeight - 4;
        vz = 0;
      }
      if (z <= sector.floorHeight + 4) landed = true;
    } else {
      fuse--;
    }
    if (landed) z = sector.floorHeight + 4;   // stays on the floor, even on a lift
    if (fuse > 0) return true;
    GoOff(scene, player);
    return false;
  }

  void GoOff(Scene scene, Player player) {
    if (kind == Kind.Balloon) {
      Sounds.PlayAt(Scene.cute ? "DSBALPOP" : "DSBAREXP", x, y);
      foreach (var monster in scene.monsters) {
        if (!monster.Solid) continue;
        double d = Distance(monster.X, monster.Y);
        if (d > balloonRange || !scene.CanSee(x, y, z + 8, monster.X, monster.Y, monster.Floor + 32)) continue;
        monster.TakeDamage((int)(10 + 100 * (1 - d / balloonRange)), player);
      }
      double dp = Distance(player.x, player.y);
      if (player.health > 0 && dp < balloonRange && scene.CanSee(x, y, z + 8, player.x, player.y, player.height)) {
        player.TakeDamage((int)(5 + 50 * (1 - dp / balloonRange)), x, y);
      }
    } else {
      Sounds.PlayAt(Scene.cute ? "DSGLOW" : "DSTELEPT", x, y);
      if (Distance(player.x, player.y) < glowRange && scene.CanSee(x, y, z + 8, player.x, player.y, player.height)) {
        player.flashTimer = 8;   // you see the flash too (a white screen for a moment)
      }
      foreach (var monster in scene.monsters) {
        if (!monster.Solid || Distance(monster.X, monster.Y) > glowRange) continue;
        if (!scene.CanSee(x, y, z + 8, monster.X, monster.Y, monster.Floor + 40)) continue;
        monster.Stun(140, player);
      }
    }
  }

  double Distance(double otherX, double otherY) {
    double dx = otherX - x, dy = otherY - y;
    return Math.Sqrt(dx * dx + dy * dy);
  }
}
