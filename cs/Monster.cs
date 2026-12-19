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
//                               (a glow stick: Pain for 4 seconds, "stunned")
//   any state ──health hits 0──▶ Dead (plays the death animation, then lies there)
//
// This is called a "state machine": `state` says which box we're in, `timer`
// counts frames since we entered it, and each box has its own rules.
//
// The sprites are Doom's placeholders (doom1.wad) until our guards and
// scientists are drawn; Kinds below is the only place that names them.
//
// ----------------------------------------------------------------------------
// NEW FILE for C^2 Doom: not part of kfdf/fake-doom (MIT, https://github.com/kfdf/fake-doom).
// ----------------------------------------------------------------------------
// ============================================================================
class Monster {
  // How each kind of monster attacks.
  //   Hitscan  — a gun: instant hit (or miss), no projectile. Nothing uses it
  //              any more: you can't dodge it, so the guards got Shot instead.
  //   Shot     — the guards' guns: a slow shot you can see and sidestep
  //              (you run at 15, a shot flies at 9), never a melee hit
  //   Fireball — throws a projectile; claws you instead when you're close
  //   Melee    — can only hit you up close
  public enum Attack { Hitscan, Shot, Fireball, Melee }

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
  //   volley         — shots or fireballs per attack, fanned out (the shotgun
  //                    guard fires 3, bosses throw several)
  //   boss           — a boss: bigger fireballs, stunned for half as long, and
  //                    its fight makes reality slip through (Slips.cs)
  //   final          — the last boss: beating it wins the game
  //   fallbackSprite — used when `sprite` isn't in any loaded WAD (the dean's
  //                    DEAN pictures only exist once the placeholder WADs are made)
  // C#: the fields with `= value` are optional when creating a Kind.
  public record Kind(
    string sprite, string attackFrames, string painFrame, string deathFrames,
    int health, double speed, double radius, int painChance,
    Attack attack, int damage, int shots,
    string seeSound, string attackSound, string painSound, string deathSound,
    int volley = 1, bool boss = false, bool final = false, string fallbackSprite = null
  );
  // Doom thing type number → kind. The numbers are what map editors place.
  // Health and speed roughly follow Doom's own monsters. Damage is lower than
  // Doom's, since you have no armor and candy for a gun: before the Dec 2026
  // rebalance it was 15, 15 (x3 pellets), 24, 40, 48, 48 and 56. The dog had
  // 150 health until Dec 13, now 80 (two or three candy cane hits).
  public static Dictionary<int, Kind> Kinds = new() {
    [3004] = new("POSS", "EF",  "G", "HIJKL",   20,   2,   20, 200, Attack.Shot,      8, 0, "DSPOSIT1", "DSPISTOL", "DSPOPAIN", "DSPODTH1"),
    [9]    = new("SPOS", "EF",  "G", "HIJKL",   30,   2,   20, 170, Attack.Shot,      6, 0, "DSPOSIT2", "DSSHOTGN", "DSPOPAIN", "DSPODTH2", volley: 3),
    [3001] = new("TROO", "EFG", "H", "IJKLM",   60,   2.7, 20, 200, Attack.Fireball, 16, 0, "DSBGSIT1", "DSFIRSHT", "DSPOPAIN", "DSBGDTH1"),
    [3002] = new("SARG", "EFG", "H", "IJKLMN",  80,   5,   30, 180, Attack.Melee,    25, 0, "DSSGTSIT", "DSSGTATK", "DSDMPAIN", "DSSGTDTH"),
    [58]   = new("SARG", "EFG", "H", "IJKLMN",  80,   5,   30, 180, Attack.Melee,    25, 0, "DSSGTSIT", "DSSGTATK", "DSDMPAIN", "DSSGTDTH"),
    // Bosses. 3003 = floor 3's creature (Doom's baron), 69 = floor 5's (Doom's
    // hell knight number, same pictures, angrier), 16 = the dean (Doom's
    // cyberdemon number), who wins you the game.
    [3003] = new("BOSS", "EFG", "H", "IJKLMNO",  600, 2.5, 24,  50, Attack.Fireball, 30, 0, "DSBRSSIT", "DSFIRSHT", "DSDMPAIN", "DSBRSDTH", boss: true),
    [69]   = new("BOSS", "EFG", "H", "IJKLMNO",  900, 3.5, 24,  40, Attack.Fireball, 30, 0, "DSBRSSIT", "DSFIRSHT", "DSDMPAIN", "DSBRSDTH", volley: 3, boss: true),
    [16]   = new("DEAN", "EFG", "H", "IJKLMNO", 2000, 3,   30,  20, Attack.Fireball, 36, 0, "DSBRSSIT", "DSFIRSHT", "DSDMPAIN", "DSBRSDTH", volley: 5, boss: true, final: true, fallbackSprite: "BOSS"),
  };

  // C#: an enum is a list of named values. `State.Idle` reads better than "0".
  public enum State { Idle, Chase, Attack, Pain, Dead }
  public State state = State.Idle;
  int timer;      // frames since entering the current state
  int cooldown;   // frames until it may attack again
  int health;
  Scene scene;
  Kind kind;
  public readonly int thingIdx;   // which entry in scene.things is this monster's body
  ThingType.DataEntry walkAnim, attackAnim, painAnim, deathAnim;
  int stunTimer;   // frames of Pain left from a glow stick (0 = a normal flinch)
  // Where it last saw you: it goes there when it loses sight of you,
  // instead of walking into the wall between you.
  double lastSeenX, lastSeenY;
  // Steering around walls (see Steer): how far it has turned away from the
  // way it wants to go, in degrees, and for how many more frames.
  double steerAngle;
  int steerTimer;
  bool sawPlayer;  // could see you the last time it looked (every 4 frames)

  // How tall monsters are at least, for projectile hits (see HitHeight).
  public const double height = 56;
  // Frames between attacks (35 = 1 second); the final boss, once it's losing,
  // waits the shorter one. Each frame after that, a monster that can see you
  // shoots with a chance of 1 in shootChance. (Before: 35, 18 and 32.)
  const int attackCooldown = 50, angryCooldown = 30, shootChance = 40;
  // How fast monsters' shots fly, map units per frame (you run at 15).
  // (Before: fireballs 10, boss fireballs 15, guards hit instantly.)
  const double shotSpeed = 9, fireballSpeed = 8, bossFireballSpeed = 11;
  // Map units: you have to be this close to claw or be hugged.
  public const double meleeRange = 64;

  public Monster(Scene scene, int thingIdx, Kind kind) {
    this.scene = scene;
    this.thingIdx = thingIdx;
    this.kind = kind;
    health = kind.health;
    bool see = scene.things[thingIdx].type == 58;   // the Spectre: a see-through demon
    // A sprite counts as present if its first picture exists, one-angle (A0)
    // or eight-angle (A1, or A1 shared as A2A8...).
    string sprite = kind.sprite;
    bool present = scene.HasSprite(sprite + "A0") || scene.HasSprite(sprite + "A1");
    if (!present && kind.fallbackSprite != null) sprite = kind.fallbackSprite;
    walkAnim = scene.Anim(sprite, "ABCD", see);
    attackAnim = scene.Anim(sprite, kind.attackFrames, see);
    painAnim = scene.Anim(sprite, kind.painFrame, see);
    deathAnim = scene.Anim(sprite, kind.deathFrames, see);
    scene.things[thingIdx].anim = walkAnim;
    lastSeenX = scene.things[thingIdx].x;
    lastSeenY = scene.things[thingIdx].y;
  }

  // C#: `ref Thing Body => ref ...` returns the array element itself, not a
  // copy, so `Body.x += 1` really moves the monster.
  ref Thing Body => ref scene.things[thingIdx];
  // C#: `=>` on a property = "calculate this every time it's read".
  public double X => Body.x;
  public double Y => Body.y;
  public double Radius => kind.radius;
  // What candy and hugs have to touch: the picture you see, not just the body
  // used for bumping into walls. The bosses' pictures are much bigger than
  // their bodies, so hits on their shoulders and heads used to fly straight
  // through. Measured from the widest and tallest picture of their walk,
  // attack and pain frames, from every angle, in whichever world is showing;
  // never smaller than the body.
  public double HitRadius => Math.Max(kind.radius, Math.Max(scene.DrawnSize(walkAnim).reach,
    Math.Max(scene.DrawnSize(attackAnim).reach, scene.DrawnSize(painAnim).reach)));
  public double HitHeight => Math.Max(height, Math.Max(scene.DrawnSize(walkAnim).height,
    Math.Max(scene.DrawnSize(attackAnim).height, scene.DrawnSize(painAnim).height)));
  public double Floor => scene.sectors[Body.sectorIdx].floorHeight;
  public int SectorIdx => Body.sectorIdx;
  // A boss that's awake and fighting you (Slips.cs makes reality slip through).
  public bool BossFighting => kind.boss && state is State.Chase or State.Attack or State.Pain;
  public bool IsFinalBoss => kind.final;
  // Dead monsters are corpses: you walk over them and candy flies through.
  public bool Solid => state != State.Dead;
  // Done falling over: in the cute world it's asleep, and Scene.LinkThings
  // floats Z's over it.
  public bool Asleep => state == State.Dead && timer >= deathAnim.sprites.Length * 5;

  void SetState(State newState) {
    state = newState;
    timer = 0;
  }

  // Sounds get quieter with distance and come from the monster's side
  // (Sounds.PlayAt; until Dec 13 they faded out at 1500 units with no side).
  void PlaySound(string name, Player player) => Sounds.PlayAt(name, X, Y);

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
          WakeUp(player);
        }
        break;

      case State.Chase:
        if (!playerAlive) { SetState(State.Idle); break; }
        body.anim = walkAnim;
        body.animFrame = timer / 4 % 4;
        // Look for the player every 4th frame; remember where we last saw them.
        if (timer % 4 == 1) sawPlayer = scene.CanSee(body.x, body.y, eyes, player.x, player.y, player.height);
        if (sawPlayer) (lastSeenX, lastSeenY) = (player.x, player.y);
        // Head for the player if we can see them, or else to where we last
        // did, steering around walls on the way (see Steer).
        double tx = lastSeenX - body.x, ty = lastSeenY - body.y;
        double targetDist = Math.Sqrt(tx * tx + ty * ty);
        if (dist > kind.radius + Player.radius && targetDist > kind.speed) {
          var (mx, my) = Steer(tx / targetDist, ty / targetDist);
          // The final boss gets faster once it's below half health.
          double speed = kind.final && health < kind.health / 2 ? kind.speed * 1.5 : kind.speed;
          body.x += mx * speed;
          body.y += my * speed;
          if (sawPlayer) FacePlayer(dx, dy); else FacePlayer(mx, my);
        } else {
          FacePlayer(dx, dy);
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
          bool close = dist < meleeRange + Player.radius && kind.attack is Attack.Fireball or Attack.Melee;
          bool shoot = kind.attack != Attack.Melee && Random.Shared.Next(shootChance) == 0 &&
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
          // A pause before the next attack; shorter for the final boss when it's losing.
          cooldown = kind.final && health < kind.health / 2 ? angryCooldown : attackCooldown;
          SetState(State.Chase);
        }
        break;

      case State.Pain:
        body.anim = painAnim;
        body.animFrame = 0;
        if (timer >= Math.Max(6, stunTimer)) {
          stunTimer = 0;
          SetState(State.Chase);
        }
        break;

      case State.Dead:
        // One death picture every 5 frames, then stay on the last one (the corpse).
        body.anim = deathAnim;
        body.animFrame = Math.Min(timer / 5, deathAnim.sprites.Length - 1);
        break;
    }
  }

  void WakeUp(Player player) {
    (lastSeenX, lastSeenY) = (player.x, player.y);
    sawPlayer = true;
    SetState(State.Chase);
  }

  // Simple path finding: try to walk the way we want to go (dirX, dirY). If
  // a wall is in the way within a short distance, try turning 40, 80, 120
  // degrees to one side and then the other, and keep the first way that's
  // clear for a few frames, so it walks around pillars and through doorways
  // instead of grinding against the wall. Returns the direction to move in.
  // Bumping into a closed door opens it (Movers.MonsterBump).
  (double, double) Steer(double dirX, double dirY) {
    ref var body = ref Body;
    double probe = kind.radius + 24;
    if (steerTimer > 0) {
      steerTimer--;
      var kept = Turn(dirX, dirY, steerAngle);
      if (!scene.PathBlocked(body.x, body.y, body.x + kept.x * probe, body.y + kept.y * probe, Floor)) {
        return kept;
      }
    }
    // Which side to try first: keep turning the way we turned last time.
    int side = steerAngle < 0 ? -1 : 1;
    foreach (double turn in new double[] { 0, 40, -40, 80, -80, 120, -120 }) {
      var d = Turn(dirX, dirY, turn * side);
      if (scene.PathBlocked(body.x, body.y, body.x + d.x * probe, body.y + d.y * probe, Floor)) continue;
      steerAngle = turn * side;
      steerTimer = turn == 0 ? 0 : 12;
      return d;
    }
    // Boxed in: maybe it's a door. Back off for a moment either way.
    scene.movers.MonsterBump(body.x, body.y, kind.radius + 24);
    steerAngle = 180;
    steerTimer = 6;
    return (-dirX, -dirY);
  }

  // The arrow (x, y) turned by `degrees` (counterclockwise).
  static (double x, double y) Turn(double x, double y, double degrees) {
    double r = degrees * Math.PI / 180, c = Math.Cos(r), s = Math.Sin(r);
    return (x * c - y * s, x * s + y * c);
  }

  // A glow stick went off where this monster could see it: it stands there
  // dazed (the pain picture) for `frames`, half as long for a boss.
  public void Stun(int frames, Player player) {
    if (!Solid) return;
    if (state == State.Idle) (lastSeenX, lastSeenY) = (player.x, player.y);
    stunTimer = kind.boss ? frames / 2 : frames;
    SetState(State.Pain);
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
    if (kind.attack is Attack.Fireball or Attack.Melee && dist < meleeRange + Player.radius) {
      if (sees) {
        PlaySound(kind.attack == Attack.Melee ? kind.attackSound : "DSCLAW", player);
        player.TakeDamage(RollDamage(), body.x, body.y);
      }
      return;
    }
    PlaySound(kind.attackSound, player);
    if (kind.attack == Attack.Hitscan) {
      // Guns are less accurate the further away you are.
      double hitChance = Math.Clamp(1 - dist / 1500, 0.15, 0.9);
      for (int i = 0; i < kind.shots; i++) {
        if (sees && Random.Shared.NextDouble() < hitChance) player.TakeDamage(RollDamage(), body.x, body.y);
      }
    } else {
      // A shot or a fireball from chest height, aimed at the player's middle.
      // dz = how much it climbs (or drops) per map unit flown.
      double z = Floor + 32;
      double dz = (player.height - 12 - z) / dist;
      var ball = kind.attack == Attack.Shot ? scene.Anim("BAL2", "AB")
        : kind.boss ? scene.Anim("BAL7", "AB") : scene.Anim("BAL1", "AB");
      double speed = kind.attack == Attack.Shot ? shotSpeed : kind.boss ? bossFireballSpeed : fireballSpeed;
      // A volley fans out between shots, centered on the player: 6 degrees
      // for the shotgun guard's pellets, 8 for a boss's fireballs.
      double fan = kind.attack == Attack.Shot ? 6 : 8;
      for (int i = 0; i < kind.volley; i++) {
        var (bx, by) = Turn((player.x - body.x) / dist, (player.y - body.y) / dist, (i - (kind.volley - 1) / 2.0) * fan);
        scene.projectiles.Add(new Projectile(body.x, body.y, z, bx, by, dz,
          speed, RollDamage(), false, ball));
      }
    }
  }

  // Called when candy or a hug hits this monster.
  public void TakeDamage(int amount, Player player) {
    if (!Solid) return;
    health -= amount;
    if (health <= 0) {
      PlaySound(kind.deathSound, player);
      SetState(State.Dead);
      if (kind.final) scene.bossDefeatedTimer = 1;   // the game is won (Scene.Update)
      return;
    }
    // Every hit shows and sounds: the monster flashes bright for a few frames
    // and you hear a thud. Flinching (the pain picture and pain cry) is still
    // a chance, like Doom's, so a boss doesn't stop at every candy.
    Body.flashUntil = scene.frameCount + 4;
    PlaySound("DSPUNCH", player);
    // Getting hit wakes a monster up, and sometimes makes it flinch.
    if (state == State.Idle) {
      PlaySound(kind.seeSound, player);
      WakeUp(player);
    }
    if (Random.Shared.Next(256) < kind.painChance && stunTimer == 0) {
      PlaySound(kind.painSound, player);
      SetState(State.Pain);
    }
  }
}
