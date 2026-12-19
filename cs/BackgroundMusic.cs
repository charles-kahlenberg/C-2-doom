// ============================================================================
// BackgroundMusic.cs — background music.
//
// Each world has a playlist on shuffle. A song can't come back until two
// others have played (with only two songs they take turns; one song loops).
//
// Cute world: every song (.ogg, .mp3, .wav or .flac) in art/sounds/ or
// art/music/cute/, plus art/music/cute.* if there is one.
//
// Real world: every song in art/sounds_real/ or art/music/real/, plus
// art/music/real.* if there is one. (art/music/music.* plays in whichever
// world has no songs of its own, both if neither has any.)
//
// Files named like a Doom sound (DSSTEP.wav and the like) are sound effects,
// not songs, so they're left out of both.
//
// Title screen: once it turns to its real picture (TitleScreen.cs), "No Return
// to Light" plays alone (art/sounds_real/No Return to Light.mp3, or .ogg/.wav/
// .flac, also found in art/music/ or art/music/real/; case and underscores for
// spaces don't matter). It is only for the title: it is never in either
// playlist, and it stops when the game starts.
//
// The volume is the title screen's MUSIC setting (GameSettings.cs).
//
// With no files, the game is just quiet. The real song keeps going under the
// cute music (turned down), so a slip lets you hear it straight away; the cute
// song pauses during the slip and carries on where it was after.
//
// ----------------------------------------------------------------------------
// NEW FILE for C^2 Doom: not part of kfdf/fake-doom (MIT, https://github.com/kfdf/fake-doom).
// ----------------------------------------------------------------------------
// ============================================================================
using System.IO;
using System.Text.RegularExpressions;
using Raylib_cs;

static class BackgroundMusic {
  public static float Volume => GameSettings.MusicVolume;   // 0 = silent, 1 = full
  static readonly string[] Extensions = ["ogg", "mp3", "wav", "flac"];

  // One world's songs on shuffle.
  class Playlist {
    public List<string> songs = [];   // file paths
    List<int> recent = [];            // the last songs played, newest last
    public Music? now;                // the song playing now
    public bool paused;

    public void PlayNext() {
      if (now is Music old) Raylib.UnloadMusicStream(old);
      now = null;
      paused = false;
      while (songs.Count > 0) {
        int i = PickNext(songs.Count, recent, Random.Shared);
        var track = Raylib.LoadMusicStream(songs[i]);
        if (Raylib.IsMusicReady(track)) {
          track.Looping = false;   // play once, then Update moves on
          Raylib.PlayMusicStream(track);
          now = track;
          return;
        }
        songs.RemoveAt(i);   // a file raylib can't read: drop it
        recent.Clear();
      }
    }

    // Keeps it streaming at `volume`, moving on when a song ends. pause = hold
    // the song where it is (the cute one during a slip).
    public void Update(float volume, bool pause) {
      if (now is not Music m) return;
      if (pause) {
        if (!paused) { Raylib.PauseMusicStream(m); paused = true; }
        return;
      }
      if (paused) { Raylib.ResumeMusicStream(m); paused = false; }
      Raylib.SetMusicVolume(m, volume);
      Raylib.UpdateMusicStream(m);
      if (!Raylib.IsMusicStreamPlaying(m)) PlayNext();   // the song ended
    }

    public void Close() {
      if (now is Music m) Raylib.UnloadMusicStream(m);
    }
  }

  static Playlist cute = new(), real = new();
  public static bool titleReal;       // the title's real picture shows: play its song
  static string titleSongPath;        // the title's song (null = none)
  static Music? titleSong;            // ...while it plays

  // findArtFile turns "music/real.ogg" into its path (or null); findArtFolder
  // does the same for a folder such as "sounds".
  public static void Init(Func<string, string> findArtFile, Func<string, string> findArtFolder) {
    string find(string name) => Extensions
      .Select(ext => findArtFile($"music/{name}.{ext}")).FirstOrDefault(path => path != null);
    void add(Playlist list, string single, params string[] folders) {
      if (find(single) is string track) list.songs.Add(track);
      foreach (string folder in folders) {
        if (findArtFolder(folder) is string dir)
          list.songs.AddRange(Directory.GetFiles(dir).Where(IsSong).Order());
      }
    }
    add(cute, "cute", "sounds", "music/cute");
    add(real, "real", "sounds_real", "music/real");
    if (find("music") is string both) {
      if (cute.songs.Count == 0) cute.songs.Add(both);
      if (real.songs.Count == 0) real.songs.Add(both);
    }
    foreach (string folder in new[] { "sounds_real", "music", "music/real" }) {
      if (titleSongPath == null && findArtFolder(folder) is string dir)
        titleSongPath = Directory.GetFiles(dir).Order().FirstOrDefault(path => IsSongFile(path) && IsTitleSong(path));
    }
    cute.PlayNext();
    real.PlayNext();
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
    // The real song never pauses, it just goes quiet while the cute world shows.
    real.Update(!titleReal && !Scene.cute ? Volume : 0, pause: false);
    cute.Update(Volume, pause: titleReal || !Scene.cute);
  }

  public static void Close() {
    real.Close();
    cute.Close();
    if (titleSong is Music t) Raylib.UnloadMusicStream(t);
  }
}
