// Slips: the real world flashing through the kid's drawing for a couple of
// frames, then snapping back to cute (ROADMAP "Two art styles").
//
// How often (Dec 13, second round): after a slip there is a quiet gap of
// minGap seconds with no chance at all. After that the chance grows every
// second without a slip, and once maxGap seconds pass a slip is certain.
// The chance per second is x^curve, where x goes from 0 at minGap to 1 at
// maxGap, so a higher curve keeps it low for longer. Typical gaps with these
// numbers: floor 2 about 50 s, floor 3 about 35 s, floor 4 about 27 s,
// floor 5 about 20 s (about 8 s while its boss fights you), floor 6 about 5 s
// until the dean wakes up, then the drawing is gone for good. Floor 1 has none.
// Before this, slips came at a flat rate: one every 20 s on floor 2, 12 s on
// floor 3, 8 s on floor 4, 5 s on floor 5 (3 s in the boss fight), twice a
// second on floor 6.
//
// A slip lasts about a third of a second on floors 2 and 3, and 5 to 10
// seconds from floor 4 on (Dec 13), boss fights included (Length below). The
// quiet gap only starts counting once a slip is over. Before Dec 13 slips
// lasted 8-12 frames everywhere (18-26 in the floor 5 boss fight).
//
// V still switches worlds by hand (chosenCute). Slips only ever show the real
// world for a moment; when you picked the real world, they do nothing.
// The game loop calls Update once per frame (35 frames a second), before the
// scene is updated, and the renderer reads Scene.cute as usual.
// ----------------------------------------------------------------------------
// NEW FILE for C^2 Doom: not part of kfdf/fake-doom (MIT, https://github.com/kfdf/fake-doom).
// ----------------------------------------------------------------------------

static class Slips {
  // Per-floor settings in seconds: (minGap, maxGap, curve). Index = floor.
  static readonly (double minGap, double maxGap, double curve)[] Settings = [
    (0, 0, 0),      // floor 0: not one of our floors
    (0, 0, 0),      // floor 1: no slips
    (30, 90, 2),    // floor 2
    (20, 60, 2),    // floor 3
    (15, 45, 2),    // floor 4
    (10, 30, 2),    // floor 5
    (2, 6, 2),      // floor 6, before the dean wakes up
  ];
  static readonly (double minGap, double maxGap, double curve) Floor5Boss = (4, 10, 2);
  // How long a slip lasts, in seconds (random in the range). Index = floor.
  // Floors 2 and 3 are quick flashes; from floor 4 on, reality stays for a while.
  static readonly (double min, double max)[] Length = [
    (0, 0), (0, 0),
    (0.23, 0.34),   // floor 2: 8-12 frames
    (0.23, 0.34),   // floor 3
    (5, 10),        // floor 4
    (5, 10),        // floor 5, its boss fight too
    (5, 10),        // floor 6
  ];

  public static bool chosenCute = true;   // the world picked with V
  static int slipFrames;                  // > 0 while a slip is showing
  static int quietFrames;                 // frames since the last slip ended
  static int lastFloor = -1;
  static bool reality;                    // floor 6's final boss fight started

  public static void Update(int floor, Scene scene) {
    if (floor != lastFloor) { lastFloor = floor; quietFrames = 0; slipFrames = 0; }
    if (floor != 6) reality = false;
    bool bossFighting = false;
    foreach (var monster in scene.monsters) {
      if (!monster.BossFighting) continue;
      bossFighting = true;
      if (floor == 6 && monster.IsFinalBoss) reality = true;
    }
    bool bossSlips = floor == 5 && bossFighting;
    var (minGap, maxGap, curve) = bossSlips ? Floor5Boss :
      floor >= 0 && floor < Settings.Length ? Settings[floor] : Settings[0];
    if (slipFrames > 0) {
      slipFrames--;
    } else if (maxGap > 0 && chosenCute && !reality) {
      // The clock only runs while you're in the drawing.
      quietFrames++;
      double seconds = quietFrames / 35.0;
      bool slip = seconds >= maxGap;
      if (!slip && seconds > minGap) {
        double perSecond = Math.Pow((seconds - minGap) / (maxGap - minGap), curve);
        double perFrame = 1 - Math.Pow(1 - perSecond, 1 / 35.0);
        slip = Random.Shared.NextDouble() < perFrame;
      }
      if (slip) {
        var (shortest, longest) = Length[Math.Clamp(floor, 0, Length.Length - 1)];
        slipFrames = Random.Shared.Next((int)(shortest * 35), (int)(longest * 35) + 1);
        quietFrames = 0;   // the quiet gap counts from when this slip ends
      }
    }
    Scene.cute = chosenCute && !reality && slipFrames == 0;
  }
}
