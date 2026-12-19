// ============================================================================
// GameSettings.cs — the title screen's SETTINGS page, saved between runs.
//
// Three numbers, each 0..10, kept in settings.txt next to the game's WAD
// (one "name=value" line each; a missing or broken file just means defaults).
// The defaults match how the game sounded and turned before there was a menu.
//
// ----------------------------------------------------------------------------
// NEW FILE for C^2 Doom: not part of kfdf/fake-doom (MIT, https://github.com/kfdf/fake-doom).
// ----------------------------------------------------------------------------
// ============================================================================
using System.IO;

static class GameSettings {
  public const int Max = 10;
  public static int music = 4;   // 4 = the old fixed music volume (0.4)
  public static int sound = 10;  // 10 = sound effects at full volume
  public static int mouse = 5;   // 5 = the old mouse speed (0.2 degrees per pixel)

  public static float MusicVolume => music / 10f;
  public static double SoundVolume => sound / 10.0;
  public static double MouseSpeed => mouse * 0.04;

  static string file;

  public static void Load(string path) {
    file = path;
    if (path == null || !File.Exists(path)) return;
    foreach (string line in File.ReadAllLines(path)) {
      string[] parts = line.Split('=', 2);
      if (parts.Length != 2 || !int.TryParse(parts[1].Trim(), out int value)) continue;
      value = Math.Clamp(value, 0, Max);
      switch (parts[0].Trim()) {
        case "music": music = value; break;
        case "sound": sound = value; break;
        case "mouse": mouse = Math.Max(1, value); break;
      }
    }
  }

  public static void Save() {
    if (file == null) return;
    try {
      File.WriteAllLines(file, [$"music={music}", $"sound={sound}", $"mouse={mouse}"]);
    } catch (IOException) {
      // A read-only folder: the settings still hold until the game closes.
    } catch (UnauthorizedAccessException) {
    }
  }
}
