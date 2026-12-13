// Slips: the real world flashing through the kid's drawing for a couple of
// frames, then snapping back to cute (ROADMAP "Two art styles").
//
//   Floor 1      none (you're still learning the game)
//   Floor 2      start, rare: about one every 20 seconds
//   Floor 3      about one every 12 seconds (the boss is the first big crack)
//   Floor 4      about one every 8 seconds
//   Floor 5      about one every 5 seconds; while the boss fights you about one
//                every 3 seconds, each lasting over half a second so you can follow it
//   Floor 6      reality: slips come about twice a second until the dean wakes up,
//                then the drawing is gone for good
//
// A slip lasts about a third of a second (8-12 frames), the boss fight's a
// little over half a second (18-26). Until Dec 13 slips started on floor 4,
// were rarer (25 s on floor 4, 10 s on floor 5) and lasted 2 or 3 frames
// (10-14 in the boss fight).
//
// V still switches worlds by hand (chosenCute). Slips only ever show the real
// world for a moment; when you picked the real world, they do nothing.
// The game loop calls Update once per frame (35 frames a second), before the
// scene is updated, and the renderer reads Scene.cute as usual.
static class Slips {
  public static bool chosenCute = true;   // the world picked with V
  static int slipFrames;                  // > 0 while a slip is showing
  static bool reality;                    // floor 6's final boss fight started

  public static void Update(int floor, Scene scene) {
    if (floor != 6) reality = false;
    bool bossFighting = false;
    foreach (var monster in scene.monsters) {
      if (!monster.BossFighting) continue;
      bossFighting = true;
      if (floor == 6 && monster.IsFinalBoss) reality = true;
    }
    // Chance of a new slip this frame, out of 10000. One every N seconds is
    // about 10000 / (N * 35): 20 s = 14, 12 s = 24, 8 s = 36, 5 s = 57, 3 s = 100.
    bool bossSlips = floor == 5 && bossFighting;
    int chance = floor switch {
      2 => 14,
      3 => 24,
      4 => 36,
      5 => bossSlips ? 100 : 57,
      6 => 600,
      _ => 0,
    };
    if (slipFrames > 0) {
      slipFrames--;
    } else if (Random.Shared.Next(10000) < chance) {
      slipFrames = bossSlips ? Random.Shared.Next(18, 27) : Random.Shared.Next(8, 13);
    }
    Scene.cute = chosenCute && !reality && slipFrames == 0;
  }
}
