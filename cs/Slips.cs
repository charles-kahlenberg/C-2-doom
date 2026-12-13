// Slips: the real world flashing through the kid's drawing for a couple of
// frames, then snapping back to cute (ROADMAP "Two art styles").
//
//   Floors 1-3   none (floor 3's boss is the crack in the illusion)
//   Floor 4      start, rare: about one every 25 seconds
//   Floor 5      more: about one every 10 seconds; while the boss fights you about one
//                every 3 seconds, each lasting a third of a second so you can follow it
//   Floor 6      reality: slips keep coming faster until the dean wakes up,
//                then the drawing is gone for good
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
    // Chance of a new slip this frame, out of 1000.
    // 25 seconds = 875 frames ≈ 1 in 875; 10 s ≈ 1 in 350; twice a second ≈ 1 in 17.
    int chance = floor switch {
      4 => 1,
      5 => bossFighting ? 10 : 3,
      6 => 60,
      _ => 0,
    };
    // Floor 5's boss fight: fewer slips (about one every 3 seconds) that
    // last long enough to see what changed, a third of a second or so.
    // (Before: 45 in 1000, as short as everywhere else, which made the fight
    // flicker.)
    bool bossSlips = floor == 5 && bossFighting;
    if (slipFrames > 0) {
      slipFrames--;
    } else if (Random.Shared.Next(1000) < chance) {
      slipFrames = bossSlips ? Random.Shared.Next(10, 15) : Random.Shared.Next(2, 4);   // 10-14 frames, else 2 or 3
    }
    Scene.cute = chosenCute && !reality && slipFrames == 0;
  }
}
