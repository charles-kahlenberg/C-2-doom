// ============================================================================
// Movers.cs — doors and lifts: sectors whose ceiling or floor slides up and
// down. A door is a sector whose ceiling sits on its floor (closed); pressing
// E on its line raises the ceiling, waits, and lowers it again. A lift is a
// sector whose floor drops to the lowest room next to it, waits, and comes back.
//
// Which line does what comes from the line's type number in the map, the same
// numbers Doom uses, so Doom's own maps work too:
//   1, 26-28, 117   door: opens on E, closes again after about 4 seconds
//   31-34, 118      door: opens on E and stays open
//   21, 62, 122-123 switch: lowers every lift sector with the line's tag (E)
//   10, 88, 120-121 walk-over line: lowers the tagged lifts when you cross it
// (26-28 and 32-34 are Doom's key doors; there are no keys here, so they just open.)
//
// ----------------------------------------------------------------------------
// NEW FILE for C^2 Doom: not part of kfdf/fake-doom (MIT, https://github.com/kfdf/fake-doom).
// ----------------------------------------------------------------------------
// ============================================================================
class Movers {
  // One moving sector. `dir` is +1 while the door opens / the lift comes up,
  // -1 while the door closes / the lift goes down, 0 while it waits.
  class Mover {
    public bool isLift, stayOpen;
    public int sectorIdx, dir, waitLeft;
    public double low, high, speed;
  }
  Scene scene;
  // C#: a Dictionary keyed by sector index, so pressing E twice on the same
  // door finds the door that's already moving instead of starting a second one.
  Dictionary<int, Mover> active = [];

  static readonly HashSet<short> closingDoors = [1, 26, 27, 28, 117];
  static readonly HashSet<short> stayOpenDoors = [31, 32, 33, 34, 118];
  static readonly HashSet<short> switchLifts = [21, 62, 122, 123];
  static readonly HashSet<short> walkLifts = [10, 88, 120, 121];
  static bool IsFast(short type) => type is 117 or 118 or 120 or 121 or 122 or 123;

  public static bool IsDoor(short type) => closingDoors.Contains(type) || stayOpenDoors.Contains(type);
  public static bool IsUsable(short type) => IsDoor(type) || switchLifts.Contains(type);

  // Door and lift sounds come from the middle of their sector (Sounds.PlayAt
  // fades them out with distance), so a door across the map can't be heard.
  // Each sector's middle is worked out the first time it's needed.
  Dictionary<int, (double x, double y)> sectorMiddles = [];
  void PlayAtSector(string sound, int sectorIdx) {
    if (!sectorMiddles.TryGetValue(sectorIdx, out var middle)) {
      // The middle of the box around every line that borders the sector.
      double minX = double.MaxValue, minY = double.MaxValue, maxX = double.MinValue, maxY = double.MinValue;
      foreach (var line in scene.linedefs) {
        bool borders = line.frontSidedefIdx != -1 && scene.sidedefs[line.frontSidedefIdx].sectorIdx == sectorIdx
          || line.backSidedefIdx != -1 && scene.sidedefs[line.backSidedefIdx].sectorIdx == sectorIdx;
        if (!borders) continue;
        foreach (var v in new[] { scene.vertexes[line.startVertexIdx], scene.vertexes[line.endVertexIdx] }) {
          (minX, minY) = (Math.Min(minX, v.x), Math.Min(minY, v.y));
          (maxX, maxY) = (Math.Max(maxX, v.x), Math.Max(maxY, v.y));
        }
      }
      sectorMiddles[sectorIdx] = middle = ((minX + maxX) / 2, (minY + maxY) / 2);
    }
    Sounds.PlayAt(sound, middle.x, middle.y);
  }
  void PlayAtLine(string sound, int lineIdx) {
    var line = scene.linedefs[lineIdx];
    var (a, b) = (scene.vertexes[line.startVertexIdx], scene.vertexes[line.endVertexIdx]);
    Sounds.PlayAt(sound, (a.x + b.x) / 2, (a.y + b.y) / 2);
  }

  const int doorWait = 150;   // frames a door stays open (Doom: about 4 seconds)
  const int liftWait = 105;   // frames a lift waits at the bottom (3 seconds)

  public Movers(Scene scene) {
    this.scene = scene;
  }

  // E pressed on line `lineIdx`. Returns true if something started moving.
  public bool Use(int lineIdx) {
    ref var line = ref scene.linedefs[lineIdx];
    if (IsDoor(line.lineType)) {
      if (line.backSidedefIdx == -1) return false;   // a door needs a sector behind the line
      int doorSector = scene.sidedefs[line.backSidedefIdx].sectorIdx;
      // Floor 1's opening: shut until the first guard is beaten (Scene.DoorLocked).
      if (scene.DoorLocked(doorSector)) { PlayAtSector("DSNOWAY", doorSector); return false; }
      return UseDoor(doorSector, line.lineType);
    }
    if (switchLifts.Contains(line.lineType)) {
      bool any = StartLifts(line.sectorTag, line.lineType);
      if (any) PlayAtLine("DSSWTCHN", lineIdx);
      return any;
    }
    return false;
  }

  // Walked over line `lineIdx` (Player.Update checks which lines you cross).
  public void Cross(int lineIdx) {
    ref var line = ref scene.linedefs[lineIdx];
    if (walkLifts.Contains(line.lineType)) StartLifts(line.sectorTag, line.lineType);
  }

  bool UseDoor(int sectorIdx, short type) {
    ref var sector = ref scene.sectors[sectorIdx];
    if (active.TryGetValue(sectorIdx, out var door)) {
      // Already moving: E on a closing door opens it again, and E on an open,
      // waiting door shuts it (like Doom).
      if (door.dir == -1) door.dir = 1;
      else if (door.dir == 0) door.dir = -1;
      else return false;
      PlayAtSector(door.dir == 1 ? "DSDOROPN" : "DSDORCLS", sectorIdx);
      return true;
    }
    double top = scene.LowestAdjacentCeiling(sectorIdx) - 4;
    if (top <= sector.ceilingHeight) return false;   // already open
    active[sectorIdx] = new Mover {
      sectorIdx = sectorIdx, dir = 1, low = sector.floorHeight, high = top,
      speed = IsFast(type) ? 8 : 2, stayOpen = stayOpenDoors.Contains(type),
    };
    PlayAtSector("DSDOROPN", sectorIdx);
    return true;
  }

  bool StartLifts(short tag, short type) {
    if (tag == 0) return false;
    int first = -1;
    for (int i = 0; i < scene.sectors.Length; i++) {
      ref var sector = ref scene.sectors[i];
      if (sector.tag != tag || active.ContainsKey(i)) continue;
      double low = scene.LowestAdjacentFloor(i);
      if (low >= sector.floorHeight) continue;
      active[i] = new Mover {
        isLift = true, sectorIdx = i, dir = -1, low = low, high = sector.floorHeight,
        speed = IsFast(type) ? 8 : 4,
      };
      if (first == -1) first = i;
    }
    if (first != -1) PlayAtSector("DSPSTART", first);
    return first != -1;
  }

  // Somebody standing in the doorway: a closing door goes back up instead of
  // shutting on them.
  bool Occupied(int sectorIdx, Player player) {
    if (player.health > 0 && player.sectorIdx == sectorIdx) return true;
    foreach (var monster in scene.monsters) {
      if (monster.Solid && monster.SectorIdx == sectorIdx) return true;
    }
    return false;
  }

  // Called once a frame from Scene.Update: move everything a step.
  public void Update(Player player) {
    // C#: ToList() copies the values first, because finished movers are
    // removed from `active` inside the loop (you can't change a Dictionary
    // while looping over it directly).
    foreach (var m in active.Values.ToList()) {
      ref var sector = ref scene.sectors[m.sectorIdx];
      if (m.dir == 0) {
        if (--m.waitLeft > 0) continue;
        if (m.isLift) {
          m.dir = 1;
          PlayAtSector("DSPSTART", m.sectorIdx);
        } else {
          m.dir = -1;
          PlayAtSector("DSDORCLS", m.sectorIdx);
        }
      }
      if (m.isLift) {
        // Floor: down to `low`, wait, back up to `high`.
        sector.floorHeight = Math.Clamp(sector.floorHeight + m.dir * m.speed, m.low, m.high);
        if (m.dir == -1 && sector.floorHeight == m.low) {
          m.dir = 0;
          m.waitLeft = liftWait;
          PlayAtSector("DSPSTOP", m.sectorIdx);
        } else if (m.dir == 1 && sector.floorHeight == m.high) {
          active.Remove(m.sectorIdx);
          PlayAtSector("DSPSTOP", m.sectorIdx);
        }
        continue;
      }
      // Door: ceiling up to `high`, wait, back down to the floor.
      if (m.dir == -1 && Occupied(m.sectorIdx, player)) {
        m.dir = 1;
        PlayAtSector("DSDOROPN", m.sectorIdx);
      }
      sector.ceilingHeight = Math.Clamp(sector.ceilingHeight + m.dir * m.speed, m.low, m.high);
      if (m.dir == 1 && sector.ceilingHeight == m.high) {
        if (m.stayOpen) {
          active.Remove(m.sectorIdx);
        } else {
          m.dir = 0;
          m.waitLeft = doorWait;
        }
      } else if (m.dir == -1 && sector.ceilingHeight == m.low) {
        active.Remove(m.sectorIdx);
      }
    }
  }

  // A chasing monster bumped into something: if a closed door is within
  // `reach` of it, it opens the door, like Doom's monsters do. Only the
  // ordinary closing doors (type 1 and 117), not the stay-open ones.
  public void MonsterBump(double x, double y, double reach) {
    for (int i = 0; i < scene.linedefs.Length; i++) {
      ref var line = ref scene.linedefs[i];
      if (line.lineType != 1 && line.lineType != 117 || line.backSidedefIdx == -1) continue;
      int doorIdx = scene.sidedefs[line.backSidedefIdx].sectorIdx;
      if (active.ContainsKey(doorIdx)) continue;
      var a = scene.vertexes[line.startVertexIdx];
      var b = scene.vertexes[line.endVertexIdx];
      var (cx, cy) = Player.ClosestPointOnWall(a.x, a.y, b.x, b.y, x, y);
      if ((cx - x) * (cx - x) + (cy - y) * (cy - y) < reach * reach) UseDoor(doorIdx, line.lineType);
    }
  }
}
