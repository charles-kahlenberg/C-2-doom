// ============================================================================
// Scene.cs — one loaded map: its geometry, textures and "things", plus the
// per-frame world updates (doors, flickering lights, animated textures).
//
// How a Doom map is built (the types are defined in Wad/Map.cs):
//   Vertex   — a point (x, y) on the 2D map
//   Linedef  — a wall line between two vertexes. One-sided = solid wall;
//              two-sided = an opening between two rooms (window, step, doorway)
//   Sidedef  — one side of a linedef: which textures it shows and which sector it faces
//   Sector   — a room: an area with one floor height, ceiling height, light level
//   Thing    — something placed on the map: player start, monster, item, decoration
//   Node / Subsector / Segment — the BSP tree (see FindSectorIdx below). Doom maps
//              are pre-split into convex pieces (subsectors) made of segments
//              (pieces of linedefs), so the renderer can draw front-to-back fast.
//
// Doom maps are 2D with heights: there are no rooms on top of rooms.
//
// ----------------------------------------------------------------------------
// ORIGIN AND CHANGES
// Started from Scene.cs in kfdf/fake-doom (MIT, https://github.com/kfdf/fake-doom).
// Kept from the original: reading the map, the BSP setup (extended nodes,
// adjacent sectors, segment precompute), texture loading, light effects,
// scrolling and animated textures, FindSectorIdx, and the debug toggle that
// opens every door.
// Changed or added for C^2 Doom:
//   - two sets of art per map, real and cute (class ArtSet), picked by
//     Scene.cute
//   - linking things into the BSP tree moved into LinkThings() and runs
//     every frame, since monsters and projectiles move; extra thing slots
//     for projectiles, sleep Z's and blood piles
//   - monsters, projectiles, movers (doors and lifts) and the boss win
//   - floor 1's fists-only opening (locked doors, slingshot drop)
//   - line, path and sight checks: Crosses, LineBlocks, PathBlocked, CanSee,
//     LowestAdjacentCeiling/Floor
//   - sprite sizes and animations (SpriteRadius, DrawnSize, Anim), the hit
//     flash colormap; Update() takes the player
// Major changes below are marked "C2 NEW:" (code added for C^2 Doom) or
// "C2 CHANGE:" (original code that was changed). Search for "C2 " to find them.
// ----------------------------------------------------------------------------
// ============================================================================
class Scene {
  // C#: `Vertex[]` is an array — a fixed-size list. The code refers to map
  // pieces by their index in these arrays (e.g. linedef.startVertexIdx).
  public Vertex[] vertexes;
  public Linedef[] linedefs;
  public Sidedef[] sidedefs;
  public Node[] nodes;
  public Subsector[] subsectors;
  public Sector[] sectors;
  public Segment[] segments;
  public Thing[] things;
  // C2 CHANGE: the original had one set of these image dictionaries; now there are two
  //   ArtSets (real and cute) and these properties pick one.
  // Images used by this map, looked up by their 8-letter name. Every image is
  // loaded twice, once per world (see ArtSet at the bottom of this file):
  // `real` (Doom's own art: what's really there) and `cuteArt` (the kid's
  // drawing the player's brain shows them, from cute.wad).
  // `Scene.cute` picks which one gets drawn; the renderer just asks for
  // scene.wallTexs etc. and never knows there are two.
  // C#: `=>` here makes a read-only "property": it looks like a field, but runs
  // that expression every time it's read.
  public static bool cute = true;   // you start in the drawing; Slips.cs sets it
  // every frame (V picks the world, slips flash the real one in for a few frames).
  public ArtSet real, cuteArt;
  ArtSet art => cute ? cuteArt : real;
  public Dictionary<ShortString, Picture> floaters => art.floaters;
  public Dictionary<ShortString, Picture> sprites => art.sprites;
  public Dictionary<ShortString, byte[]> flatTexs => art.flatTexs;
  public Dictionary<ShortString, Texture> wallTexs => art.wallTexs;
  public Texture skyTexture => art.skyTexture;
  enum TextureLocation { Upper, Lower, Middle }
  record struct TextureReference(int index, TextureLocation location);
  HashSet<TextureReference> animatedWalls = [], animatedFlats = [];
  HashSet<int> scrollingWalls = [];
  // Lighting: colormaps[0] is full brightness ... colormaps[31] is darkest.
  // Each one maps a palette index to a darker palette index. This is how Doom
  // darkens things with only 256 colors.
  public byte[][] colormaps;
  public byte[] spectreColormap;
  public byte[] hitFlashColormap;
  Dictionary<int, double> doorSectors = null;
  Dictionary<int, (short origIdx, short maxIdx)> dynamicLightSectors = [];
  (int sectorIdx1, int sectorIdx2, int sidedefIdx)[] adjSectors;
  public int frameCount;   // frames since the map loaded; drives animations
  // C2 NEW (down to DoorLocked): projectiles, monsters, extra thing slots and floor 1's
  //   opening.
  // Candies currently flying (see Projectile.cs). A List, not an array, because
  // it grows and shrinks as you fire and they hit walls. Loading a new map makes
  // a new Scene, so leftover projectiles vanish with the old map.
  public List<Projectile> projectiles = [];
  // Monsters on this map, alive or dead (see Monster.cs).
  public List<Monster> monsters = [];
  // things[0 .. mapThingCount) come from the map file. After them come
  // projectileSlots empty slots that LinkThings fills with the flying projectiles.
  // ponytail: at most 64 projectiles are drawn at once; raise it if a fight ever needs more.
  public int mapThingCount;
  const int projectileSlots = 64;
  // After the projectile slots: Z's over sleeping monsters in the cute world.
  // ponytail: at most 48 sleepers show their Z's at once.
  const int sleepSlots = 48;
  // The Z's animation (SLPZ in art/cute-art.wad, cute world only), or null if
  // that art isn't there.
  ThingType.DataEntry sleepAnim;
  // After the Z's: blood piles under the bodies in the real world (FSZS in
  // art/real-art.wad, real world only), or null if that art isn't there.
  // ponytail: at most 48 bodies get a pile at once.
  const int bloodSlots = 48;
  ThingType.DataEntry bloodAnim;
  // Where the player stood last frame, so a blood pile can be drawn just
  // behind its body (see LinkThings).
  double viewX, viewY;

  // The fists-only opening (floor 1): you start with only your hands, the
  // map's doors stay shut until you've beaten the guard nearest the start
  // (all but the first door, out of the start room), and that guard drops
  // the slingshot. Program.cs sets openingMap to floor 1 when our floors are
  // loaded; on any other map fistsOpening is false and you start with the
  // slingshot as before.
  public static string openingMap;
  public bool fistsOpening;
  public Monster openingGuard;
  int slingshotDropIdx = -1;   // the hidden slingshot pickup in things[]
  int startDoorSector = -1;    // the door out of the start room, never locked
  public const short SlingshotPickup = 5001;   // our own thing type (SLNG)
  // Doors open only once the opening guard is down.
  public bool DoorLocked(int sectorIdx) =>
    fistsOpening && openingGuard != null && openingGuard.Solid && sectorIdx != startDoorSector;
  public static ShortString NO_TEXTURE = "-";
  public static ShortString SKY_TEXTURE = "F_SKY1";
  // Sins[a] = sin(a degrees), precomputed once. Has 450 entries so that
  // Sins[angle + 90] (= cos(angle)) works for any angle 0..359.
  // C#: `static` means it belongs to the class itself, shared by all Scenes.
  // That's why Player writes Scene.Sins and not scene.Sins.
  public static double[] Sins = new double[360 + 90];
  // C#: a static constructor runs once, before Scene is first used.
  static Scene() {
    for (int ang = 0; ang < Sins.Length; ang++) {
      Sins[ang] = Math.Sin(ang * Math.PI / 180);
    }
  }
  // Loads map `mapName` from the WAD and precomputes everything the renderer needs.
  // The map itself always comes from `wad`; `cuteWad` only supplies the cute art.
  public Scene(WadReader wad, WadReader cuteWad, ShortString mapName, ShortString skyTexture) {
    // Read each map list from the WAD.
    // C#: ReadMap<Vertex> is a "generic" method: the <Vertex> part tells one
    // method which type to read, so it doesn't need a separate copy per type.
    // C2 CHANGE: two art sets, one per world.
    real = new ArtSet(wad);
    cuteArt = new ArtSet(cuteWad);
    vertexes = wad.ReadMap<Vertex>(mapName);
    linedefs = wad.ReadMap<Linedef>(mapName);
    sidedefs = wad.ReadMap<Sidedef>(mapName);
    sectors = wad.ReadMap<Sector>(mapName);
    things = wad.ReadMap<Thing>(mapName);
    subsectors = wad.ReadMap<Subsector>(mapName);
    if (subsectors.Length != 0) {
      nodes = wad.ReadMap<Node>(mapName);
      segments = wad.ReadMap<Segment>(mapName);
    } else {
      // Newer maps store the BSP tree in an "extended" format (ZDoom); read that instead.
      (var extraVertexes, subsectors, segments, nodes) = wad.ReadExtended(mapName);
      int firstSegIdx = 0;
      for (int i = 0; i < subsectors.Length; i++) {
        subsectors[i].firstSegIdx = firstSegIdx;
        firstSegIdx += subsectors[i].segmentCount;
      }

      int origLength = vertexes.Length;
      Array.Resize(ref vertexes, vertexes.Length + extraVertexes.Length);
      extraVertexes.CopyTo(vertexes, origLength);

      for (int i = 0; i < segments.Length; i++) {
        ref var segment = ref segments[i];
        ref var linedef =  ref linedefs[segment.linedefIdx];
        var segmentStart = vertexes[segment.startVertexIdx];
        var lineStart = vertexes[segment.isBackside ? linedef.endVertexIdx : linedef.startVertexIdx];
        double dx = segmentStart.x - lineStart.x;
        double dy = segmentStart.y - lineStart.y;
        segment.offset = Math.Sqrt(dx * dx + dy * dy);
      }
    }
    // Build a sorted list of "sector A touches sector B through sidedef S", so
    // doors and lights can quickly find their neighboring rooms. Each sector
    // stores where its entries start/end in the list (adjSectorFrom/Upto).
    adjSectors = new (int, int, int)[
      linedefs.Count(ld => ld.backSidedefIdx != -1) * 2
    ];
    if (adjSectors.Length > 0) {
      int idx = 0;
      for (int i = 0; i < linedefs.Length; i++) {
        ref var linedef = ref linedefs[i];
        if (linedef.backSidedefIdx == -1) continue;
        int frontSectorIdx = sidedefs[linedef.frontSidedefIdx].sectorIdx;
        int backSectorIdx = sidedefs[linedef.backSidedefIdx].sectorIdx;
        adjSectors[idx++] = new(frontSectorIdx, backSectorIdx, linedef.frontSidedefIdx);
        adjSectors[idx++] = new(backSectorIdx, frontSectorIdx, linedef.backSidedefIdx);
      }
      Array.Sort(adjSectors);
      int j = 0;
      foreach (var adjSector in adjSectors) {
        if (adjSector != adjSectors[j]) adjSectors[++j] = adjSector;
      }
      adjSectors = adjSectors[..(j + 1)];
      for (int i = 1; i < adjSectors.Length; i++) {
        if (adjSectors[i].sectorIdx1 == adjSectors[i - 1].sectorIdx1) continue;
        sectors[adjSectors[i - 1].sectorIdx1].adjSectorUpto = i;
        sectors[adjSectors[i].sectorIdx1].adjSectorFrom = i;
      }
      sectors[adjSectors[^1].sectorIdx1].adjSectorUpto = adjSectors.Length;
    }
    // For every segment, look up its sides/sectors once and precompute its
    // direction (dx, dy, length 1), so the renderer doesn't redo it every frame.
    for (int i = 0; i < segments.Length; i++) {
      ref var segment = ref segments[i];
      ref var linedef = ref linedefs[segment.linedefIdx];
      segment.frontSidedefIdx = segment.isBackside ? linedef.backSidedefIdx : linedef.frontSidedefIdx;
      segment.backSidedefIdx = segment.isBackside ? linedef.frontSidedefIdx : linedef.backSidedefIdx;
      segment.frontSectorIdx = sidedefs[segment.frontSidedefIdx].sectorIdx;
      segment.backSectorIdx = segment.backSidedefIdx == -1 ? 
        -1 : sidedefs[segment.backSidedefIdx].sectorIdx;
      ref var start = ref vertexes[segment.startVertexIdx];
      ref var end = ref vertexes[segment.endVertexIdx];
      double dx = end.x - start.x;
      double dy = end.y - start.y;
      double invLength = 1 / Math.Sqrt(dx * dx + dy * dy);
      segment.dx = dx * invLength;
      segment.dy = dy * invLength;
      segment.invLength = invLength;
    }

    // C2 CHANGE: the original skipped these things while linking them; now they're
    //   marked hidden once. The rest of the constructor down to LinkThings() is new:
    //   the opening, monsters, movers and the extra slots.
    // Hide things that aren't on the hardest difficulty, or are only in
    // multiplayer, plus the player starts (types 1-4: that's you, not a sprite).
    // C#: `0b10100` is a number written in binary; `&` keeps only those bits.
    for (int i = 0; i < things.Length; i++) {
      ref var thing = ref things[i];
      thing.hidden = (thing.flags & 0b10100) != 0b00100 || thing.type <= 4;
    }
    // The fists-only opening: a hidden slingshot pickup is added to the map's
    // things; it appears where the first guard falls.
    int guardThing = -1;
    if (openingMap != null && mapName == openingMap) {
      var start = Array.FindLast(things, t => t.type == 1);
      double best = double.MaxValue;
      for (int i = 0; i < things.Length; i++) {
        if (things[i].hidden || things[i].type != 3004) continue;
        double d = (things[i].x - start.x) * (things[i].x - start.x) + (things[i].y - start.y) * (things[i].y - start.y);
        if (d < best) { best = d; guardThing = i; }
      }
      if (guardThing != -1) {
        fistsOpening = true;
        slingshotDropIdx = things.Length;
        Array.Resize(ref things, things.Length + 1);
        things[slingshotDropIdx] = new Thing { type = SlingshotPickup, x = things[guardThing].x, y = things[guardThing].y, hidden = true };
        // The start room's door: the door line closest to the player start.
        best = double.MaxValue;
        foreach (var line in linedefs) {
          if (!Movers.IsDoor(line.lineType) || line.backSidedefIdx == -1) continue;
          var (a, b) = (vertexes[line.startVertexIdx], vertexes[line.endVertexIdx]);
          double mx = (a.x + b.x) / 2 - start.x, my = (a.y + b.y) / 2 - start.y;
          if (mx * mx + my * my < best) { best = mx * mx + my * my; startDoorSector = sidedefs[line.backSidedefIdx].sectorIdx; }
        }
      }
    }
    // Every monster on the map gets a Monster object that moves its thing (Monster.cs).
    for (int i = 0; i < things.Length; i++) {
      if (things[i].hidden || !Monster.Kinds.TryGetValue(things[i].type, out var kind)) continue;
      monsters.Add(new Monster(this, i, kind));
    }
    if (guardThing != -1) openingGuard = monsters.Find(m => m.thingIdx == guardThing);
    // Spare thing slots at the end of the array for projectiles, so the
    // renderer can draw them like any other sprite (see LinkThings).
    mapThingCount = things.Length;
    movers = new Movers(this);
    Array.Resize(ref things, mapThingCount + projectileSlots + sleepSlots + bloodSlots);
    if (cuteArt.wad.HasSprite("SLPZA0")) sleepAnim = ThingType.Frames(cuteArt.wad, "SLPZ", "ABCD");
    if (real.wad.HasSprite("FSZSW0")) bloodAnim = ThingType.Frames(real.wad, "FSZS", "W");
    LinkThings();
    // Load every wall texture this map uses (plus every frame of animated ones).
    // Line type 48 = a wall that scrolls sideways.
    for (int i = 0; i < linedefs.Length; i++) {
      ref var linedef = ref linedefs[i];
      if (linedef.lineType == 48) {
        scrollingWalls.Add(linedef.frontSidedefIdx);
      }
      int backSidedefIdx = linedef.backSidedefIdx;
      int frontSidedefIdx = linedef.frontSidedefIdx;
      if (backSidedefIdx == -1) {
        if (frontSidedefIdx == -1) continue;
        readWallTexture(frontSidedefIdx, TextureLocation.Middle);
      } else {
        readWallTexture(frontSidedefIdx, TextureLocation.Lower);
        readWallTexture(frontSidedefIdx, TextureLocation.Upper);
        readWallTexture(frontSidedefIdx, TextureLocation.Middle, true);
        readWallTexture(backSidedefIdx, TextureLocation.Lower);
        readWallTexture(backSidedefIdx, TextureLocation.Upper);
        readWallTexture(backSidedefIdx, TextureLocation.Middle, true);
      }
    }
    void readWallTexture(int sidedefIdx, TextureLocation location, bool isFloater = false) {
      var name = location switch {
        TextureLocation.Upper => sidedefs[sidedefIdx].upperTexture,
        TextureLocation.Middle => sidedefs[sidedefIdx].middleTexture,
        TextureLocation.Lower or _ => sidedefs[sidedefIdx].lowerTexture,
      };
      if (name == NO_TEXTURE) return;
      if (AnimatedTextures.Walls.ContainsKey(name)) {
        animatedWalls.Add(new(sidedefIdx, location));
      }
      do {
        if (isFloater) {
          if (real.floaters.ContainsKey(name)) break;
          real.floaters[name] = real.wad.ReadFloater(name);
          cuteArt.floaters[name] = cuteArt.wad.ReadFloater(name);
        } else {
          if (real.wallTexs.ContainsKey(name)) break;
          real.wallTexs[name] = real.wad.ReadTexture(name);
          cuteArt.wallTexs[name] = cuteArt.wad.ReadTexture(name);
        }
      } while (AnimatedTextures.Walls.TryGetValue(name, out name));
    }
    // Load floor/ceiling textures ("flats", always 64×64) and turn each room's
    // light level (0–255) into a colormap index (31 = darkest ... 0 = brightest).
    for (int i = 0; i < sectors.Length; i++) {
      ref var sector = ref sectors[i];
      readFlatTexture(sector.ceilingTexture, i, TextureLocation.Upper);
      readFlatTexture(sector.floorTexture, i, TextureLocation.Lower);
      sector.colormapIndex = (short)(~(sector.lightLevel >> 3) & 0x1f);
    }
    void readFlatTexture(ShortString name, int sectorIdx, TextureLocation location) {
      if (AnimatedTextures.Flats.ContainsKey(name)) {
        animatedFlats.Add(new(sectorIdx, location));
      }
      do {
        if (real.flatTexs.ContainsKey(name)) break;
        real.flatTexs[name] = name != NO_TEXTURE ? real.wad.ReadFlat(name) : new byte[64 * 64];
        cuteArt.flatTexs[name] = name != NO_TEXTURE ? cuteArt.wad.ReadFlat(name) : new byte[64 * 64];
      } while (AnimatedTextures.Flats.TryGetValue(name, out name));
    }

    // Sector types with blinking/glowing/flickering lights. Remember each one's
    // normal light and the brightest neighbor's light, to animate between them.
    Span<short> types = [1, 2, 3, 4, 8, 12, 13, 17];
    for (int i = 0; i < sectors.Length; i++) {
      ref var sector = ref sectors[i];
      if (!types.Contains(sector.type)) continue;
      short maxColormapIdx = 0;
      for (int j = sector.adjSectorFrom; j < sector.adjSectorUpto; j++) {
        var adjSectorIdx = adjSectors[j].sectorIdx2;
        short adjColormapIdx = sectors[adjSectorIdx].colormapIndex;
        maxColormapIdx = Math.Max(adjColormapIdx, maxColormapIdx);
      }
      dynamicLightSectors[i] = (sector.colormapIndex, maxColormapIdx);
    }

    // C2 CHANGE: textures, flats and the sky are loaded for both worlds (here and in
    //   readWallTexture and readFlatTexture above).
    // Sky, lighting tables, and a special colormap for the see-through Spectre monster.
    // Both worlds share the palette and lighting tables (art/palette/), so the
    // colormaps come from the real WAD only.
    real.skyTexture = real.wad.ReadTexture(skyTexture);
    cuteArt.skyTexture = cuteArt.wad.ReadTexture(skyTexture);
    colormaps = wad.ReadColormaps();
    real.wad.Cleanup();
    cuteArt.wad.Cleanup();
    spectreColormap = new byte[0x400];
    colormaps[4].CopyTo(spectreColormap, 0);
    colormaps[8].CopyTo(spectreColormap, 0x100);
    colormaps[12].CopyTo(spectreColormap, 0x200);
    colormaps[16].CopyTo(spectreColormap, 0x300);
    // C2 NEW: the hit flash colormap.
    // A monster you just hit is drawn through this for a few frames: every
    // color pushed over half way to bright red (the nearest palette color).
    // Red, not white, so it still shows against the cute world's white paper.
    var palette = wad.ReadPalette(0);
    hitFlashColormap = new byte[0x100];
    for (int i = 0; i < 256; i++) {
      double r = (palette[i] & 0xff) * 0.4 + 255 * 0.6;
      double g = (palette[i] >> 8 & 0xff) * 0.4 + 40 * 0.6;
      double b = (palette[i] >> 16 & 0xff) * 0.4 + 40 * 0.6;
      double best = double.MaxValue;
      for (int j = 0; j < 256; j++) {
        double dr = (palette[j] & 0xff) - r, dg = (palette[j] >> 8 & 0xff) - g, db = (palette[j] >> 16 & 0xff) - b;
        double d = dr * dr + dg * dg + db * db;
        if (d < best) { best = d; hitFlashColormap[i] = (byte)j; }
      }
    }
  }
  // C2 CHANGE: this was a loop in the original constructor and ran once. It moved here
  //   to run every frame; the projectile, sleep Z and blood pile slots are new.
  // Puts every visible thing into the BSP tree, in the smallest node or
  // subsector that fully contains its sprite, so the renderer finds things
  // while walking the tree. Things are stored as linked lists
  // (firstThingIdx → nextThingIdx → ...).
  // Runs once when the map loads and again every frame (from Update), because
  // monsters and projectiles move: clearing every list and putting all ~150
  // things back costs much less than drawing one frame.
  void LinkThings() {
    for (int i = 0; i < nodes.Length; i++) nodes[i].firstThingIdx = -1;
    for (int i = 0; i < subsectors.Length; i++) subsectors[i].firstThingIdx = -1;
    // Copy the flying projectiles into the spare slots; unused slots are hidden.
    for (int i = 0; i < projectileSlots; i++) {
      ref var slot = ref things[mapThingCount + i];
      slot.hidden = i >= projectiles.Count;
      if (slot.hidden) continue;
      var p = projectiles[i];
      var look = !cute && p.realSprite != null ? p.realSprite : p.sprite;
      (slot.x, slot.y, slot.z, slot.hasZ, slot.anim) = (p.x, p.y, p.z, true, look);
      slot.animFrame = frameCount / 4 % look.sprites.Length;
    }
    // In the cute world defeated monsters are only asleep: Z's float over
    // each one, bobbing a little. Each sleeper starts at its own point in the
    // animation so a room full of them doesn't snore in step.
    int sleeper = 0;
    for (int i = 0; i < sleepSlots; i++) {
      ref var slot = ref things[mapThingCount + projectileSlots + i];
      slot.hidden = true;
      if (!cute || sleepAnim == null) continue;
      while (sleeper < monsters.Count && !monsters[sleeper].Asleep) sleeper++;
      if (sleeper >= monsters.Count) continue;
      var m = monsters[sleeper];
      int t = frameCount + sleeper * 23;
      (slot.x, slot.y, slot.hasZ, slot.anim, slot.hidden) = (m.X, m.Y, true, sleepAnim, false);
      slot.z = m.Floor + 70 + 3 * Sins[t * 4 % 360];
      slot.animFrame = t / 12 % sleepAnim.sprites.Length;
      sleeper++;
    }
    // In the real world each body lies on its own blood pile once it has
    // fallen. The pile stands 2 units further from you than the body, so it's
    // drawn behind it.
    int bleeder = 0;
    for (int i = 0; i < bloodSlots; i++) {
      ref var slot = ref things[mapThingCount + projectileSlots + sleepSlots + i];
      slot.hidden = true;
      if (cute || bloodAnim == null) continue;
      while (bleeder < monsters.Count && !monsters[bleeder].Asleep) bleeder++;
      if (bleeder >= monsters.Count) continue;
      var m = monsters[bleeder];
      double dx = m.X - viewX, dy = m.Y - viewY, len = Math.Sqrt(dx * dx + dy * dy);
      if (len > 0.001) { dx = dx / len * 2; dy = dy / len * 2; } else (dx, dy) = (0, 0);
      (slot.x, slot.y, slot.hasZ, slot.anim, slot.animFrame, slot.hidden) = (m.X + dx, m.Y + dy, false, bloodAnim, 0, false);
      bleeder++;
    }
    for (int i = 0; i < things.Length; i++) {
      ref var thing = ref things[i];
      if (thing.hidden) continue;
      // C#: `a ?? b` = a, unless a is null, then b.
      var typeData = thing.anim ?? ThingType.Data.GetValueOrDefault(thing.type);
      if (typeData == null) continue;
      thing.sectorIdx = FindSectorIdx(thing.x, thing.y);
      double radius = SpriteRadius(typeData);
      int nodeIdx = nodes.Length - 1;
      while (true) {
        ref var node = ref nodes[nodeIdx];
        double dist = (thing.x - node.x) * node.dy - (thing.y - node.y) * node.dx;
        bool fullyInsideChildBox = Math.Abs(dist) >= radius;
        if (fullyInsideChildBox) {
          var childBox = dist > 0 ? node.rightBox : node.leftBox;
          fullyInsideChildBox =
            thing.y <= childBox.top - radius &&
            thing.y >= childBox.bottom + radius &&
            thing.x <= childBox.right - radius &&
            thing.x >= childBox.left + radius;
        }
        if (!fullyInsideChildBox) {
          thing.nextThingIdx = node.firstThingIdx;
          node.firstThingIdx = i;
          break;
        }
        var childRef = dist > 0 ? node.rightRef : node.leftRef;
        if (!childRef.isNode) {
          ref var subsector = ref subsectors[childRef.childIdx];
          thing.nextThingIdx = subsector.firstThingIdx;
          subsector.firstThingIdx = i;
          break;
        }
        nodeIdx = childRef.childIdx;
      }
    }
  }
  // C2 NEW (down to FindSectorIdx): sprite sizes and animations, and the line, path and
  //   sight checks used for collision, monsters and doors.
  // Half the width of the widest picture in an animation, loading the pictures
  // the first time an animation is seen. Remembered per animation.
  Dictionary<ThingType.DataEntry, double> spriteRadii = [];
  // Pictures the cute world shows from every angle (see SpriteRadius); the
  // renderer never mirrors these.
  public HashSet<ShortString> cuteFacingOnly = [];
  double SpriteRadius(ThingType.DataEntry typeData) {
    if (spriteRadii.TryGetValue(typeData, out double radius)) return radius;
    foreach (var spritesForAngle in typeData.sprites) {
      foreach (var (spriteName, _) in spritesForAngle) {
        if (spriteName.value == 0) continue;   // an angle with no picture
        if (!real.sprites.ContainsKey(spriteName)) {
          // A picture only one world has (the Z's are cute-only) stands in
          // for itself in the other, so a missing lump never crashes a frame.
          var picture = real.wad.HasSprite(spriteName) ? real.wad.ReadSprite(spriteName) : cuteArt.wad.ReadSprite(spriteName);
          real.sprites[spriteName] = picture;
          // Doom's monsters have a picture per angle (POSSA1, POSSA2A8...), but
          // the cute ones are drawn facing you only (POSSA0). Then the cute
          // world shows that one picture from every angle, never mirrored.
          string n = spriteName.ToString();
          string facing = n.Length >= 5 ? n[..5] + "0" : null;
          if (facing != null && !n.EndsWith('0') && !real.wad.HasSprite(facing) && cuteArt.wad.HasSprite(facing)) {
            cuteArt.sprites[spriteName] = cuteArt.wad.ReadSprite(facing);
            cuteFacingOnly.Add(spriteName);
          } else {
            cuteArt.sprites[spriteName] = cuteArt.wad.HasSprite(spriteName) ? cuteArt.wad.ReadSprite(spriteName) : picture;
          }
        }
        // The wider of the two looks, so neither gets cut off at a BSP edge.
        radius = Math.Max(radius, Math.Max(real.sprites[spriteName].width, cuteArt.sprites[spriteName].width));
      }
    }
    return spriteRadii[typeData] = radius / 2;
  }
  // An animation by sprite name and frame letters: Anim("TROO", "ABCD") is the
  // imp walking. Built once per map and reused (see ThingType.Frames).
  Dictionary<string, ThingType.DataEntry> anims = [];
  public bool HasSprite(string name) => real.wad.HasSprite(name);
  // Picture number `frame` (first angle) of an animation, in the world that's
  // showing, loaded the first time it's asked for.
  // How far the drawn picture reaches from the thing's middle, and how tall it
  // is, at its widest across every frame and angle of an animation, in the
  // world that's showing. A picture is drawn leftOffset to the left of the
  // middle and the rest to the right, so the reach is the larger side.
  Dictionary<(ThingType.DataEntry, bool), (double reach, double height)> drawnSizes = [];
  public (double reach, double height) DrawnSize(ThingType.DataEntry anim) {
    if (drawnSizes.TryGetValue((anim, cute), out var size)) return size;
    SpriteRadius(anim);
    double reach = 0, height = 0;
    foreach (var row in anim.sprites) {
      foreach (var (name, _) in row) {
        if (name.value == 0) continue;
        var p = sprites[name];
        reach = Math.Max(reach, Math.Max(p.leftOffset, p.width - p.leftOffset));
        height = Math.Max(height, p.height);
      }
    }
    return drawnSizes[(anim, cute)] = (reach, height);
  }
  public Picture Picture(ThingType.DataEntry anim, int frame) {
    SpriteRadius(anim);
    var row = anim.sprites[frame];
    var name = Array.Find(row, s => s.Item1.value != 0).Item1;
    return sprites[name];
  }
  public ThingType.DataEntry Anim(string prefix, string frames, bool transparent = false) {
    string key = prefix + frames + transparent;
    if (!anims.TryGetValue(key, out var anim)) {
      anims[key] = anim = ThingType.Frames(real.wad, prefix, frames, transparent);
    }
    return anim;
  }
  // Does the path from (x1, y1) to (x2, y2) cross this linedef? If so, t says
  // where: 0 = at the start of the path, 1 = at the end.
  // Same cross-product trick as FindSectorIdx below: solve
  // "start + t·path = a + u·wall" for t and u. Both between 0 and 1 = they cross.
  public bool Crosses(in Linedef line, double x1, double y1, double x2, double y2, out double t) {
    var a = vertexes[line.startVertexIdx];
    var b = vertexes[line.endVertexIdx];
    double dx = x2 - x1, dy = y2 - y1;
    double ex = b.x - a.x, ey = b.y - a.y;
    double denom = dx * ey - dy * ex;
    t = ((a.x - x1) * ey - (a.y - y1) * ex) / denom;
    double u = ((a.x - x1) * dy - (a.y - y1) * dx) / denom;
    // denom == 0 means the lines are parallel; then t and u come out NaN or
    // infinite and these comparisons are all false.
    return t >= 0 && t <= 1 && u >= 0 && u <= 1;
  }
  // Line of sight: true if nothing blocks the straight line from point 1 to
  // point 2 (z = height). Solid walls always block. An opening blocks if the
  // line passes it below the higher floor or above the lower ceiling.
  // Monsters use it to spot you and to aim.
  // Doors and lifts that move when used or walked over (see Movers.cs).
  public Movers movers;
  // Counts up once the final boss is dead; a couple of seconds later you win.
  public int bossDefeatedTimer;

  // Does this line stop something standing on a floor at height `myFloor`?
  // Solid walls always do. A two-sided line does if the step up is over 24
  // units or the opening is shorter than 56 (a person won't fit), which is
  // also how a closed door (floor == ceiling) blocks you.
  public bool LineBlocks(in Linedef line, double myFloor) {
    if (line.backSidedefIdx == -1) return true;
    var front = sectors[sidedefs[line.frontSidedefIdx].sectorIdx];
    var back  = sectors[sidedefs[line.backSidedefIdx].sectorIdx];
    double openBottom = Math.Max(front.floorHeight, back.floorHeight);
    double openTop    = Math.Min(front.ceilingHeight, back.ceilingHeight);
    return openBottom - myFloor > 24 || openTop - openBottom < 56;
  }
  // Would walking in a straight line from (x1, y1) to (x2, y2) hit a wall?
  // Monsters use this to look for a way around (see Monster.Steer).
  public bool PathBlocked(double x1, double y1, double x2, double y2, double myFloor) {
    foreach (var line in linedefs) {
      if (LineBlocks(line, myFloor) && Crosses(line, x1, y1, x2, y2, out _)) return true;
    }
    return false;
  }
  // The lowest ceiling / floor among the rooms next to a sector: how far a
  // door opens (Doom stops it 4 below) and how far a lift goes down.
  public double LowestAdjacentCeiling(int sectorIdx) {
    ref var sector = ref sectors[sectorIdx];
    double lowest = double.MaxValue;
    for (int j = sector.adjSectorFrom; j < sector.adjSectorUpto; j++) {
      lowest = Math.Min(lowest, sectors[adjSectors[j].sectorIdx2].ceilingHeight);
    }
    return lowest == double.MaxValue ? sector.ceilingHeight : lowest;
  }
  public double LowestAdjacentFloor(int sectorIdx) {
    ref var sector = ref sectors[sectorIdx];
    double lowest = sector.floorHeight;
    for (int j = sector.adjSectorFrom; j < sector.adjSectorUpto; j++) {
      lowest = Math.Min(lowest, sectors[adjSectors[j].sectorIdx2].floorHeight);
    }
    return lowest;
  }

  public bool CanSee(double x1, double y1, double z1, double x2, double y2, double z2) {
    foreach (var line in linedefs) {
      if (!Crosses(line, x1, y1, x2, y2, out double t)) continue;
      if (line.backSidedefIdx == -1) return false;
      var front = sectors[sidedefs[line.frontSidedefIdx].sectorIdx];
      var back  = sectors[sidedefs[line.backSidedefIdx].sectorIdx];
      double z = z1 + t * (z2 - z1);   // height of the sight line where it crosses
      if (z <= Math.Max(front.floorHeight, back.floorHeight)) return false;
      if (z >= Math.Min(front.ceilingHeight, back.ceilingHeight)) return false;
    }
    return true;
  }
  // Returns the index of the sector (room) containing point (x, y).
  // The BSP tree splits the map in two with a line at every node. Starting at
  // the root (the last node), check which side of the node's line the point is
  // on and go that way, until reaching a subsector (a leaf). Its first segment
  // says which sector it's in. Takes ~log2(nodes) steps instead of checking
  // every room.
  // The `(x - node.x) * node.dy - (y - node.y) * node.dx` part is a 2D cross
  // product: its sign says which side of the line the point is on.
  // You'll use the same trick for wall collision.
  public int FindSectorIdx(double x, double y) {
    int childIdx = nodes.Length - 1;
    while (true) {
      ref var node = ref nodes[childIdx];
      var rightSide = (x - node.x) * node.dy - (y - node.y) * node.dx >= 0;
      var childRef = rightSide ? node.rightRef : node.leftRef;
      childIdx = childRef.childIdx;
      if (!childRef.isNode) break;
    }
    int segmentIdx = subsectors[childIdx].firstSegIdx;
    return segments[segmentIdx].frontSectorIdx;
  }  
  // C2 CHANGE: Update takes the player too.
  // Called once per frame: monsters, projectiles, doors (the E key), light
  // effects, scrolling walls and animated textures.
  public void Update(InputState input, Player player) {
    // Doors: a closed door is a sector whose floor == ceiling. E opens all of
    // them at once (and lowers lifts); pressing E
    // again puts them back.
    // doorSectors remembers each changed sector's original height.
    // Real doors that open when you walk up and press "use" will replace this.
    frameCount++;
    // C2 NEW (down to the doors toggle): monsters, the slingshot drop, projectiles,
    //   movers and the boss win.
    // Move every projectile one frame; drop the ones that hit something.
    // C#: RemoveAll calls the lambda on each item and removes it when the lambda
    // returns true. `!p.Update(this)` is true once Update says "I'm done".
    // `this` = this Scene.
    foreach (var monster in monsters) monster.Update(player);
    (viewX, viewY) = (player.x, player.y);
    // The opening guard is down: its slingshot drops by the body, 24 units
    // toward you so the body doesn't hide it.
    if (slingshotDropIdx != -1 && openingGuard != null && !openingGuard.Solid) {
      ref var drop = ref things[slingshotDropIdx];
      double dx = player.x - openingGuard.X, dy = player.y - openingGuard.Y, len = Math.Sqrt(dx * dx + dy * dy);
      double step = Math.Min(24, len / 2) / Math.Max(len, 0.001);
      (drop.x, drop.y, drop.hidden) = (openingGuard.X + dx * step, openingGuard.Y + dy * step, false);
      slingshotDropIdx = -1;
    }
    projectiles.RemoveAll(p => !p.Update(this, player));
    movers.Update(player);
    // The final boss went down: give the death a couple of seconds, then win
    // (Program.cs sees player.exited on the last floor and shows YOU WIN).
    if (bossDefeatedTimer > 0 && ++bossDefeatedTimer > 70) player.exited = true;
    if (doorSectors != null && !input.doorsOpen) {
      foreach (var (liftIdx, initialHeight) in doorSectors) {
        ref var sector = ref sectors[liftIdx];
        if (initialHeight != sector.floorHeight) {
          sector.floorHeight = initialHeight;
        } else {
          sector.ceilingHeight = initialHeight;
        }
      }
      doorSectors = null;
    } else if (doorSectors == null && input.doorsOpen) {
      doorSectors = [];
      for (int i = 0; i < sectors.Length; i++) {
        ref var sector = ref sectors[i];
        if (sector.adjSectorUpto == 0) continue;
        if (sector.floorHeight == sector.ceilingHeight) {
          double highestFloor = -100000, lowestCeiling = 100000;
          for (int j = sector.adjSectorFrom; j < sector.adjSectorUpto; j++) {
            int adjSectorIdx = adjSectors[j].sectorIdx2;
            highestFloor = Math.Max(highestFloor, sectors[adjSectorIdx].floorHeight);
            lowestCeiling = Math.Min(lowestCeiling, sectors[adjSectorIdx].ceilingHeight);
          }
          doorSectors[i] = sector.floorHeight;
          if (sector.floorHeight > (highestFloor + lowestCeiling) / 2) {
            sector.floorHeight = highestFloor;
          } else {
            sector.ceilingHeight = lowestCeiling;
          }
        } else {
          double adjFloorHeight = 0;
          int j = sector.adjSectorFrom - 1;
          while (++j < sector.adjSectorUpto) {
            var (_, adjSectorIdx, sidedefIdx) = adjSectors[j];
            if (sidedefs[sidedefIdx].lowerTexture != NO_TEXTURE) break;
            adjFloorHeight = sectors[adjSectorIdx].floorHeight;
            if (adjFloorHeight <= sector.floorHeight) break;
          }
          if (j != sector.adjSectorUpto) continue;
          doorSectors[i] = sector.floorHeight;
          sector.floorHeight = adjFloorHeight;
        }
      }
    }
    // Light effects, by sector type: 1 = random blink, 8 = smooth glow,
    // 17 = flicker, the rest = regular strobe. They all just pick a colormap index.
    foreach (var (sectorIdx, (origColormapIdx, maxColormapIdx)) in dynamicLightSectors) {
      ref var sector = ref sectors[sectorIdx];
      if (sector.type == 1) {
        if (origColormapIdx < maxColormapIdx && (frameCount + sectorIdx & 0b1111110) == 0) {
          sector.colormapIndex = maxColormapIdx;
        } else {
          sector.colormapIndex = origColormapIdx;
        }
      } else if (sector.type == 8) {
        if (origColormapIdx < maxColormapIdx) {
          int range = maxColormapIdx - origColormapIdx;
          int zigzag = Math.Abs(frameCount % (range * 2) - range);
          sector.colormapIndex = (short)(origColormapIdx + zigzag);
        }
      } else if (sector.type == 17) {
        if (origColormapIdx < maxColormapIdx && (frameCount & 3) == 0) {
          int range = maxColormapIdx - origColormapIdx;
          int random = 4441 * ((frameCount >> 2) + sectorIdx) % 997 % range;
          sector.colormapIndex = (short)(origColormapIdx + random);
        }
      } else {
        int shiftedFrameCount = frameCount + (sector.type <= 4 ? sectorIdx : 0);
        int mask = sector.type == 3 || sector.type == 12 ? 0b111100 : 0b11100;
        if ((shiftedFrameCount & mask) != 0) {
          sector.colormapIndex = maxColormapIdx;
        } else {
          sector.colormapIndex = maxColormapIdx > origColormapIdx ? origColormapIdx : (short)0;
        }
      }
    }
    foreach (int sidedefIdx in scrollingWalls) {
      sidedefs[sidedefIdx].xOffset += 1;
    }
    // Every 12 frames, advance animated textures (water, lava, slime) to their next frame.
    if (frameCount % 12 == 0) {
      foreach (var (sectorIdx, location) in animatedFlats) {
        ref var sector = ref sectors[sectorIdx];
        if (location == TextureLocation.Upper) {
          sector.ceilingTexture = AnimatedTextures.Flats[sector.ceilingTexture];
        } else {
          sector.floorTexture = AnimatedTextures.Flats[sector.floorTexture];
        }
      }
      foreach (var (sidedefIdx, location) in animatedWalls) {
        ref var sidedef = ref sidedefs[sidedefIdx];
        if (location == TextureLocation.Upper) {
          sidedef.upperTexture = AnimatedTextures.Walls[sidedef.upperTexture];
        } else if (location == TextureLocation.Middle) {
          sidedef.middleTexture = AnimatedTextures.Walls[sidedef.middleTexture];
        } else {
          sidedef.lowerTexture = AnimatedTextures.Walls[sidedef.lowerTexture];
        }
      }
    }
    // Things moved: put them back in the BSP tree for this frame's drawing.
    LinkThings();
  }
}
// C2 NEW: ArtSet.
// One world's full set of images for a map: every wall, floor, sprite and the
// sky. The real and cute sets use the same names (cute.wad replaces lumps by
// name), so swapping sets swaps every image at once.
class ArtSet(WadReader wad) {
  public WadReader wad = wad;
  public Dictionary<ShortString, Picture> floaters = [];
  public Dictionary<ShortString, Picture> sprites = [];
  public Dictionary<ShortString, byte[]> flatTexs = [];
  public Dictionary<ShortString, Texture> wallTexs = [];
  public Texture skyTexture;
}
