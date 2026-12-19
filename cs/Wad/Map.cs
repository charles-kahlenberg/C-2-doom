// ============================================================================
// Wad/Map.cs — the pieces a Doom map is made of, and how each is read from the
// WAD file. Scene.cs holds one array of each. See the top of Scene.cs for how
// they fit together.
//
// Each type reads itself from a "lump" (a named chunk of the WAD file, like
// LINEDEFS) in Init(), one fixed-size record at a time. Fields declared AFTER
// Init() aren't in the file; Scene fills them in later.
//
// C#: `record struct` = a small value type. Assigning one COPIES it (unlike a
// class, where both variables point at the same object). That's why the code
// uses `ref var x = ref array[i]` when it wants to change an element in place.
// Indexes of -1 mean "none" (e.g. backSidedefIdx == -1 → one-sided, solid wall).
//
// ----------------------------------------------------------------------------
// ORIGIN AND CHANGES
// Started from Wad/Map.cs in kfdf/fake-doom (MIT, https://github.com/kfdf/fake-doom).
// Added for C^2 Doom: more runtime fields on Thing (hidden, hasZ, z, anim,
// animFrame, flashUntil).
// Major changes below are marked "C2 NEW:" (code added for C^2 Doom) or
// "C2 CHANGE:" (original code that was changed). Search for "C2 " to find them.
// ----------------------------------------------------------------------------
// ============================================================================

// C#: an interface is a promise: "every type that says `: IMapComponent` has an
// Info property and an Init method". WadReader.ReadMap<T> relies on that promise
// to read any of these types with the same code.
interface IMapComponent {
  static abstract (string lumpName, int recordSize) Info { get; }
  void Init(Lump lump);
}
// Same, for the "extended" format used by newer (ZDoom) maps.
interface IMapComponentExt {
  void InitExtended(Lump lump);
}
// A wall line from one vertex to another. Its front side is on the RIGHT when
// walking from start to end. One-sided (backSidedefIdx == -1) = solid wall the
// player must not cross; two-sided = an opening between two sectors, which is
// only blocked if the step up is too high or the gap too low.
// lineType = special behavior (door, switch, exit...); sectorTag = which
// sectors it affects. These are what you'll use for doors and level exits.
record struct Linedef : IMapComponent {
  public static (string, int) Info => ("LINEDEFS", 14);
  public int startVertexIdx, endVertexIdx, frontSidedefIdx, backSidedefIdx;
  public short flags, lineType, sectorTag;
  public bool upperUnpegged, lowerUnpegged;
  public void Init(Lump lump) {
    startVertexIdx = lump.ReadReference();
    endVertexIdx = lump.ReadReference();
    flags = lump.ReadShort();
    lineType = lump.ReadShort();
    sectorTag = lump.ReadShort();
    frontSidedefIdx = lump.ReadReference();
    backSidedefIdx = lump.ReadReference();
    upperUnpegged = (flags & 0b01000) != 0;
    lowerUnpegged = (flags & 0b10000) != 0;
  }
}
// A point on the 2D map.
record struct Vertex : IMapComponent, IMapComponentExt {
  public static (string, int) Info => ("VERTEXES", 4);
  public double x, y;
  public void Init(Lump lump) {
    x = lump.ReadShort();
    y = lump.ReadShort();
  }
  public void InitExtended(Lump lump) {
    x = lump.ReadInt() / 65536.0;
    y = lump.ReadInt() / 65536.0;
  }
}
// One split in the BSP tree: a line through (x, y) going in direction (dx, dy).
// Everything on its right goes to rightRef, everything on its left to leftRef.
// Each child is either another Node or a Subsector (isNode says which).
// The boxes are bounding boxes of each side, so the renderer can skip a whole
// half of the map that's off-screen.
record struct Node : IMapComponent, IMapComponentExt {
  public static (string lumpName, int recordSize) Info => ("NODES", 28);
  public record struct ChildBox {
    public double top, bottom, left, right;
    public void Init(Lump lump) {
      top = lump.ReadShort();
      bottom = lump.ReadShort();
      left = lump.ReadShort();
      right = lump.ReadShort();
    }
  }
  public record struct ChildRef {
    public int childIdx;
    public bool isNode;
    public void Init(Lump lump) {
      childIdx = lump.ReadShort();
      isNode = childIdx >= 0;
      if (!isNode) childIdx &= 0x7fff;
    }
    public void InitExtended(Lump lump) {
      childIdx = lump.ReadInt();
      isNode = childIdx >= 0;
      if (!isNode) childIdx &= 0xfffffff;
    }
  }
  public double x, y, dx, dy; 
  public ChildBox leftBox, rightBox;
  public ChildRef leftRef, rightRef;
  void InitMain(Lump lump) {
    x = lump.ReadShort();
    y = lump.ReadShort();
    dx = lump.ReadShort();
    dy = lump.ReadShort();
    double len = Math.Sqrt(dx * dx + dy * dy);
    dx /= len;
    dy /= len;
    firstThingIdx = -1;
  }
  public void Init(Lump lump) {
    InitMain(lump);
    rightBox.Init(lump);
    leftBox.Init(lump);
    rightRef.Init(lump);
    leftRef.Init(lump);
  }
  public void InitExtended(Lump lump) {
    InitMain(lump);
    rightBox.Init(lump);
    leftBox.Init(lump);
    rightRef.InitExtended(lump);
    leftRef.InitExtended(lump);
  }
  public int firstThingIdx;
}
// A leaf of the BSP tree: a small convex area, made of `segmentCount`
// segments starting at segments[firstSegIdx]. Always inside one sector.
record struct Subsector: IMapComponent, IMapComponentExt {
  public static (string, int) Info => ("SSECTORS", 4);
  public int firstSegIdx, segmentCount;
  public void Init(Lump lump) {
    segmentCount = lump.ReadReference();
    firstSegIdx = lump.ReadReference();
    firstThingIdx = -1;
  }
  public void InitExtended(Lump lump) {
    segmentCount = lump.ReadInt();
    firstThingIdx = -1;
  }

  public int firstThingIdx;
}
// A piece of a linedef (the BSP builder cuts linedefs where they cross node
// lines). This is what the renderer actually draws. isBackside = this segment
// runs along the linedef's back side.
record struct Segment: IMapComponent, IMapComponentExt {
  public static (string, int) Info => ("SEGS", 12);
  public int startVertexIdx, endVertexIdx, linedefIdx;
  public double offset;
  public bool isBackside;
  public void Init(Lump lump) {
    startVertexIdx = lump.ReadReference();
    endVertexIdx = lump.ReadReference();
    lump.offset += 2;
    linedefIdx = lump.ReadReference();
    isBackside = lump.ReadShort() != 0;
    offset = lump.ReadShort();
  }
  public void InitExtended(Lump lump) {
    startVertexIdx = lump.ReadInt();
    endVertexIdx = lump.ReadInt();
    linedefIdx = lump.ReadReference();
    isBackside = lump.ReadByte() != 0;
  }  
  public double dx, dy, invLength;
  public int frontSidedefIdx, backSidedefIdx, frontSectorIdx, backSectorIdx;
}
// Something placed on the map: type 1 = player start, other types = monsters,
// items, decorations (the full list is in Wad/Animations.cs, ThingType).
// `cached` holds renderer results so a thing isn't measured twice per frame.
record struct Thing: IMapComponent {
  public static (string, int) Info => ("THINGS", 10);
  public short angle, type, flags;
  public double x, y;
  public void Init(Lump lump) {
    x = lump.ReadShort();
    y = lump.ReadShort();
    angle = lump.ReadShort();
    type = lump.ReadShort();
    flags = lump.ReadShort();
  }
  public int sectorIdx, nextThingIdx;
  // C2 NEW: hidden, hasZ, flashUntil, anim, animFrame and z. (sectorIdx, nextThingIdx
  //   and the render cache below are from the original.)
  // Set by the game, not the file:
  //   hidden    — not drawn (a picked-up item, an unused projectile slot)
  //   anim      — if set, draw this animation instead of the type's own one,
  //               showing picture number animFrame (monsters walking, dying...)
  //   hasZ, z   — if hasZ, the sprite's middle floats at height z instead of
  //               standing on the floor (projectiles)
  //   flashUntil — drawn bright until this frame (a monster that just got hit)
  public bool hidden, hasZ;
  public int flashUntil;
  public ThingType.DataEntry anim;
  public int animFrame;
  public double z;
  public (
    bool mirror, bool transparent, bool hanging, double dist,
    ShortString spriteName, double canvasLeft, double canvasRight, double scale
  ) cached;
  public long cacheFrameCount;
}
// A room: floor/ceiling heights and textures, and a light level.
// type = special effect (blinking light, damaging floor, secret...);
// tag = links it to linedefs with the same sectorTag (e.g. the door a switch opens).
record struct Sector: IMapComponent {
  public static (string, int) Info => ("SECTORS", 26);
  public double floorHeight, ceilingHeight;
  public ShortString floorTexture, ceilingTexture;
  public short lightLevel, colormapIndex, type, tag;
  public void Init(Lump lump) {
    floorHeight = lump.ReadShort();
    ceilingHeight = lump.ReadShort();
    floorTexture = lump.ReadString().ToUppercase();
    ceilingTexture = lump.ReadString().ToUppercase();
    lightLevel = lump.ReadShort();
    type = lump.ReadShort();
    tag = lump.ReadShort();
  }
  public int adjSectorFrom, adjSectorUpto;
}
// One side of a linedef: which sector it faces and which textures it shows.
// upper = above an opening, lower = below it (a step), middle = the wall itself
// (or a see-through grate on a two-sided line). Offsets shift the texture.
record struct Sidedef: IMapComponent {
  public static (string, int) Info => ("SIDEDEFS", 30);
  public double xOffset, yOffset;
  public ShortString upperTexture, middleTexture, lowerTexture;
  public int sectorIdx;
  public void Init(Lump lump) {
    xOffset = lump.ReadShort();
    yOffset = lump.ReadShort();
    upperTexture = lump.ReadString().ToUppercase();
    lowerTexture = lump.ReadString().ToUppercase();
    middleTexture = lump.ReadString().ToUppercase();
    sectorIdx = lump.ReadReference();
  }
}
