// ============================================================================
// Monster.cs — enemy AI. Each monster on the map is a Thing (its position and
// picture, which the renderer draws) plus a Monster object (its brain).
// Scene.Update calls Update() on every monster once per frame.
//
// Every monster is always in one of five states:
//
//   Idle ──sees you──▶ Chase ──in range──▶ Attack ──done──▶ Chase
//     │                  ▲  │
//     └───gets hit───────┘  └──gets hit──▶ Pain ──6 frames──▶ Chase
//   any state ──health hits 0──▶ Dead (plays the death animation, then lies there)
//
// This is called a "state machine": `state` says which box we're in, `timer`
// counts frames since we entered it, and each box has its own rules.
//
// The sprites are Doom's placeholders (doom1.wad) until our guards and
// scientists are drawn; Kinds below is the only place that names them.
// ============================================================================
class Monster {
  // How each kind of monster attacks.
  //   Hitscan  — a gun: instant hit (or miss), no projectile
  //   Fireball — throws a projectile; claws you instead when you're close
  //   Melee    — can only hit you up close
  public enum Attack { Hitscan, Fireball, Melee }

  // Everything that makes one kind of monster different from another.
  // C#: a `record` is a class made for holding data. The list in parentheses
  // is its fields, set once when it's created.
  //   sprite         — the 4-letter sprite name in the WAD
  //   attackFrames   — letters of its attack pictures; painFrame, deathFrames likewise
  //   speed          — map units per frame (the player does 15)
  //   radius         — body size for collisions
  //   painChance     — out of 256: how likely a hit makes it flinch
  //   damage         — the most one hit does (the least is damage / 8)
  //   shots          — bullets per hitscan attack
  public record Kind(
    string sprite, string attackFrames, string painFrame, string deathFrames,
    int health, double speed, double radius, int painChance,
    Attack attack, int damage, int shots,
    string seeSound, string attackSound, string painSound, string deathSound
  );
  // Doom thing type number → kind. The numbers are what map editors place.
  // Health, speed and damage roughly follow Doom's own monsters.
  public static Dictionary<int, Kind> Kinds = new() {
    [3004] = new("POSS", "EF",  "G", "HIJKL",   20,   2,   20, 200, Attack.Hitscan,  15, 1, "DSPOSIT1", "DSPISTOL", "DSPOPAIN", "DSPODTH1"),
    [9]    = new("SPOS", "EF",  "G", "HIJKL",   30,   2,   20, 170, Attack.Hitscan,  15, 3, "DSPOSIT2", "DSSHOTGN", "DSPOPAIN", "DSPODTH2"),
    [3001] = new("TROO", "EFG", "H", "IJKLM",   60,   2.7, 20, 200, Attack.Fireball, 24, 0, "DSBGSIT1", "DSFIRSHT", "DSPOPAIN", "DSBGDTH1"),
    [3002] = new("SARG", "EFG", "H", "IJKLMN", 150,   5,   30, 180, Attack.Melee,    40, 0, "DSSGTSIT", "DSSGTATK", "DSDMPAIN", "DSSGTDTH"),
    [58]   = new("SARG", "EFG", "H", "IJKLMN", 150,   5,   30, 180, Attack.Melee,    40, 0, "DSSGTSIT", "DSSGTATK", "DSDMPAIN", "DSSGTDTH"),
    [3003] = new("BOSS", "EFG", "H", "IJKLMNO", 1000, 2,   24,  50, Attack.Fireball, 64, 0, "DSBRSSIT", "DSFIRSHT", "DSDMPAIN", "DSBRSDTH"),
  };

  // C#: an enum is a list of named values. `State.Idle` reads better than "0".
  public enum State { Idle, Chase, Attack, Pain, Dead }
  public State state = State.Idle;
  int timer;      // frames since entering the current state
  int cooldown;   // frames until it may attack again
  int health;
  Scene scene;
  Kind kind;
  int thingIdx;   // which entry in scene.things is this monster's body
  ThingType.DataEntry walkAnim, attackAnim, painAnim, deathAnim;

  // How tall monsters are, for projectile hits. ponytail: one height for all; Doom's barons are 64.
  public const double height = 56;
  // Map units: you have to be this close to claw or be hugged.
  public const double meleeRange = 64;

  public Monster(Scene scene, int thingIdx, Kind kind) {
    this.scene = scene;
    this.thingIdx = thingIdx;
    this.kind = kind;
    health = kind.health;
    bool see = scene.things[thingIdx].type == 58;   // the Spectre: a see-through demon
    walkAnim = scene.Anim(kind.sprite, "ABCD", see);
    attackAnim = scene.Anim(kind.sprite, kind.attackFrames, see);
    painAnim = scene.Anim(kind.sprite, kind.painFrame, see);
    deathAnim = scene.Anim(kind.sprite, kind.deathFrames, see);
    scene.things[thingIdx].anim = walkAnim;
  }

  // C#: `ref Thing Body => ref ...` returns the array element itself, not a
  // copy, so `Body.x += 1` really moves the monster.
  ref Thing Body => ref scene.things[thingIdx];
  // C#: `=>` on a property = "calculate this every time it's read".
  public double X => Body.x;
  public double Y => Body.y;
  public double Radius => kind.radius;
  public double Floor => scene.sectors[Body.sectorIdx].floorHeight;
  // Dead monsters are corpses: you walk over them and candy flies through.
  public bool Solid => state != State.Dead;

  void SetState(State newState) {
    state = newState;
    timer = 0;
  }

  // Sounds get quieter with distance; past 1500 units they're silent.
  void PlaySound(string name, Player player) {
    double dx = player.x - X, dy = player.y - Y;
    Sounds.Play(name, 1 - Math.Sqrt(dx * dx + dy * dy) / 1500);
  }

  public void Update(Player player) {
    ref var body = ref Body;
    timer++;
    if (cooldown > 0) cooldown--;
    double dx = player.x - body.x, dy = player.y - body.y;
    double dist = Math.Sqrt(dx * dx + dy * dy);
    double eyes = Floor + 40;
    bool playerAlive = player.health > 0;

    // C#: `switch` runs the `case` that matches `state`. `break` ends that case.
    switch (state) {
      case State.Idle:
        // Stand still, shuffling between the first two walking pictures.
        body.anim = walkAnim;
        body.animFrame = timer / 10 % 2;
        // Look for the player 9 times a second (every 4th frame) to save time.
        if (playerAlive && timer % 4 == 0 && dist < 2048 &&
            scene.CanSee(body.x, body.y, eyes, player.x, player.y, player.height)) {
          PlaySound(kind.seeSound, player);
          SetState(State.Chase);
        }
        break;

      case State.Chase:
        if (!playerAlive) { SetState(State.Idle); break; }
        FacePlayer(dx, dy);
        body.anim = walkAnim;
        body.animFrame = timer / 4 % 4;
        // Walk straight at the player, stopping when we bump into them.
        // ponytail: no path finding, so monsters slide along walls and can get
        // stuck behind pillars. Add Doom-style random turns if that matters.
        if (dist > kind.radius + Player.radius) {
          body.x += dx / dist * kind.speed;
          body.y += dy / dist * kind.speed;
        }
        // Don't stand inside the player or each other, then don't stand in walls.
        Player.PushApart(ref body.x, ref body.y, kind.radius + Player.radius, player.x, player.y);
        foreach (var other in scene.monsters) {
          if (other == this || !other.Solid) continue;
          Player.PushApart(ref body.x, ref body.y, kind.radius + other.Radius, other.X, other.Y);
        }
        Player.PushOutOfWalls(scene, ref body.x, ref body.y, kind.radius, Floor);
        // Attack? Up close, anything that can claw does. Further away, ranged
        // monsters shoot now and then (1 in 32 frames) if they can see you.
        if (cooldown == 0) {
          bool close = dist < meleeRange + Player.radius && kind.attack != Attack.Hitscan;
          bool shoot = kind.attack != Attack.Melee && Random.Shared.Next(32) == 0 &&
            scene.CanSee(body.x, body.y, eyes, player.x, player.y, player.height);
          if (close || shoot) SetState(State.Attack);
        }
        break;

      case State.Attack:
        // 20 frames: wind up, strike on frame 10, then hold the last picture.
        FacePlayer(dx, dy);
        body.anim = attackAnim;
        body.animFrame = Math.Min(timer * attackAnim.sprites.Length / 12, attackAnim.sprites.Length - 1);
        if (timer == 10) DoAttack(player, dist, eyes);
        if (timer >= 20) {
          cooldown = 35;   // one second before the next attack
          SetState(State.Chase);
        }
        break;

      case State.Pain:
        body.anim = painAnim;
        body.animFrame = 0;
        if (timer >= 6) SetState(State.Chase);
        break;

      case State.Dead:
        // One death picture every 5 frames, then stay on the last one (the corpse).
        body.anim = deathAnim;
        body.animFrame = Math.Min(timer / 5, deathAnim.sprites.Length - 1);
        break;
    }
  }

  // Turn the sprite toward the player, so the renderer picks the right angle.
  // C#: Math.Atan2(y, x) = the angle of the arrow (x, y), in radians.
  void FacePlayer(double dx, double dy) {
    Body.angle = (short)((Math.Atan2(dy, dx) * 180 / Math.PI + 360) % 360);
  }

  // A random amount of damage between damage / 8 and damage.
  int RollDamage() => Random.Shared.Next(kind.damage / 8, kind.damage + 1);

  void DoAttack(Player player, double dist, double eyes) {
    var body = Body;
    bool sees = scene.CanSee(body.x, body.y, eyes, player.x, player.y, player.height);
    // Close enough to claw?
    if (kind.attack != Attack.Hitscan && dist < meleeRange + Player.radius) {
      if (sees) {
        PlaySound(kind.attack == Attack.Melee ? kind.attackSound : "DSCLAW", player);
        player.TakeDamage(RollDamage());
      }
      return;
    }
    PlaySound(kind.attackSound, player);
    if (kind.attack == Attack.Hitscan) {
      // Guns are less accurate the further away you are.
      double hitChance = Math.Clamp(1 - dist / 1500, 0.15, 0.9);
      for (int i = 0; i < kind.shots; i++) {
        if (sees && Random.Shared.NextDouble() < hitChance) player.TakeDamage(RollDamage());
      }
    } else if (kind.attack == Attack.Fireball) {
      // Throw a fireball from chest height, aimed at the player's middle.
      // dz = how much it climbs (or drops) per map unit flown.
      double z = Floor + 32;
      double dz = (player.height - 12 - z) / dist;
      var ball = kind.sprite == "BOSS" ? scene.Anim("BAL7", "AB") : scene.Anim("BAL1", "AB");
      scene.projectiles.Add(new Projectile(
        body.x, body.y, z, (player.x - body.x) / dist, (player.y - body.y) / dist, dz,
        kind.sprite == "BOSS" ? 15 : 10, RollDamage(), false, ball));
    }
  }

  // Called when candy or a hug hits this monster.
  public void TakeDamage(int amount, Player player) {
    if (!Solid) return;
    health -= amount;
    if (health <= 0) {
      PlaySound(kind.deathSound, player);
      SetState(State.Dead);
      // Experience for the roguelike side, saved right away (see Progress in Player.cs).
      Progress.xp += Math.Max(1, kind.health / 10);
      Progress.Save();
      return;
    }
    // Getting hit wakes a monster up, and sometimes makes it flinch.
    if (state == State.Idle) PlaySound(kind.seeSound, player);
    if (Random.Shared.Next(256) < kind.painChance) {
      PlaySound(kind.painSound, player);
      SetState(State.Pain);
    } else if (state == State.Idle) {
      SetState(State.Chase);
    }
  }
}
