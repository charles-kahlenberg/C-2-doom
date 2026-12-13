// ============================================================================
// BackgroundMusic.cs — background music.
//
// Cute world: a playlist on shuffle. Every song (.ogg, .mp3, .wav or .flac) in
// art/sounds/ or art/music/cute/ is in it, plus art/music/cute.* if there is
// one. Files named like a Doom sound (DSSTEP.wav and the like) are sound
// effects, not songs, so they're left out. A song can't come back until two
// others have played (with only two songs they take turns).
//
// Real world: one track that loops, art/music/real.* (or art/music/music.*,
// which also plays in the cute world if it has no songs of its own).
//
// Title screen: once it turns to its real picture (TitleScreen.cs), the track
// "No Return to Light" plays alone, from art/sounds_real/, art/music/ or
// art/music/real/ (art/sounds_real/No Return to Light.mp3, or .ogg/.wav/.flac;
// case and underscores for spaces don't matter). It is only for the title:
// it is never put in the cute playlist or used as the real track, and it
// stops when the game starts.
//
// The volume is the title screen's MUSIC setting (GameSettings.cs).
//
// With no files, the game is just quiet. The real track keeps going under the
// cute music (turned down), so a slip lets you hear it straight away; the cute
// song pauses during the slip and carries on where it was after.
// ============================================================================
using System.IO;
using System.Text.RegularExpressions;
using Raylib_cs;

static class BackgroundMusic {
  public static float Volume => GameSettings.MusicVolume;   // 0 = silent, 1 = full
  static readonly string[] Extensions = ["ogg", "mp3", "wav", "flac"];

  static Music? real;                 // the real world's track (null = none)
  static bool shared;                 // that track plays in the cute world too
  static List<string> playlist = [];  // the cute world's songs (file paths)
  static List<int> recent = [];       // the last songs played, newest last
  static Music? cute;                 // the cute song playing now
  static bool cutePaused;             // paused for a slip (or a V switch)
  public static bool titleReal;       // the title's real picture shows: play its song
  static string titleSongPath;             // the title's track (null = none)
  static Music? titleSong;                 // ...while it plays

  // findArtFile turns "music/real.ogg" into its path (or null); findArtFolder
  // does the same for a folder such as "sounds".
  public static void Init(Func<string, string> findArtFile, Func<string, string> findArtFolder) {
    string find(string name) => Extensions
      .Select(ext => findArtFile($"music/{name}.{ext}")).FirstOrDefault(path => path != null);
    string both = find("music");
    string realPath = find("real") ?? both;

    foreach (string folder in new[] { "sounds_real", "music", "music/real" }) {
      if (titleSongPath == null && findArtFolder(folder) is string dir)
        titleSongPath = Directory.GetFiles(dir).Order().FirstOrDefault(path => IsSongFile(path) && IsTitleSong(path));
    }
    if (find("cute") is string cuteTrack) playlist.Add(cuteTrack);
    foreach (string folder in new[] { "sounds", "music/cute" }) {
      if (findArtFolder(folder) is string dir)
        playlist.AddRange(Directory.GetFiles(dir).Where(IsSong).Order());
    }
    if (playlist.Count == 0 && both != null) {
      if (realPath == both) shared = true; else playlist.Add(both);
    }

    if (realPath != null) {
      var track = Raylib.LoadMusicStream(realPath);
      if (Raylib.IsMusicReady(track)) { Raylib.PlayMusicStream(track); real = track; }
    }
    if (playlist.Count > 0) PlayNextCute();
  }

  // A song file, not a Doom sound effect like DSSTEP.wav, and not the title's song.
  static bool IsSong(string path) => IsSongFile(path) && !IsTitleSong(path)
    && !Regex.IsMatch(Path.GetFileNameWithoutExtension(path), "^DS[A-Z0-9]{1,6}$", RegexOptions.IgnoreCase);
  static bool IsSongFile(string path) =>
    Extensions.Contains(Path.GetExtension(path).TrimStart('.').ToLowerInvariant());
  public static bool IsTitleSong(string path) => Regex.Replace(
    Path.GetFileNameWithoutExtension(path).ToLowerInvariant(), "[ _-]+", " ").Trim() == "no return to light";

  // Picks the next song out of `count`: never one of the last two played (the
  // last one, with only two songs). `recent` is updated with the pick.
  public static int PickNext(int count, List<int> recent, Random random) {
    int keep = Math.Min(2, count - 1);
    while (recent.Count > keep) recent.RemoveAt(0);
    var choices = Enumerable.Range(0, count).Where(i => !recent.Contains(i)).ToList();
    int pick = choices[random.Next(choices.Count)];
    recent.Add(pick);
    while (recent.Count > keep) recent.RemoveAt(0);
    return pick;
  }

  static void PlayNextCute() {
    if (cute is Music old) Raylib.UnloadMusicStream(old);
    cute = null;
    while (playlist.Count > 0) {
      int i = PickNext(playlist.Count, recent, Random.Shared);
      var track = Raylib.LoadMusicStream(playlist[i]);
      if (Raylib.IsMusicReady(track)) {
        track.Looping = false;   // play once, then Update moves on
        Raylib.PlayMusicStream(track);
        cute = track;
        return;
      }
      playlist.RemoveAt(i);   // a file raylib can't read: drop it
      recent.Clear();
    }
  }

  // Once a frame: keeps the music streaming, the showing world's turned up.
  public static void Update() {
    if (titleReal && titleSong == null && titleSongPath != null) {
      var track = Raylib.LoadMusicStream(titleSongPath);
      if (Raylib.IsMusicReady(track)) { Raylib.PlayMusicStream(track); titleSong = track; }
      else titleSongPath = null;   // a file raylib can't read: stay quiet
    }
    if (titleSong is Music t) {
      if (titleReal) {
        Raylib.SetMusicVolume(t, Volume);
        Raylib.UpdateMusicStream(t);
      } else {
        Raylib.UnloadMusicStream(t);   // the game started: the title song is title-only
        titleSong = null;
      }
    }
    if (real is Music r) {
      Raylib.UpdateMusicStream(r);
      Raylib.SetMusicVolume(r, !titleReal && (shared || !Scene.cute) ? Volume : 0);
    }
    if (cute is not Music c) return;
    if (titleReal || !Scene.cute) {
      if (!cutePaused) { Raylib.PauseMusicStream(c); cutePaused = true; }
      return;
    }
    if (cutePaused) { Raylib.ResumeMusicStream(c); cutePaused = false; }
    Raylib.SetMusicVolume(c, Volume);
    Raylib.UpdateMusicStream(c);
    if (!Raylib.IsMusicStreamPlaying(c)) PlayNextCute();   // the song ended
  }

  public static void Close() {
    if (real is Music r) Raylib.UnloadMusicStream(r);
    if (cute is Music c) Raylib.UnloadMusicStream(c);
    if (titleSong is Music t) Raylib.UnloadMusicStream(t);
  }
}
