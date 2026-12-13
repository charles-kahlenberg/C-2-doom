// ============================================================================
// BackgroundMusic.cs — background music, looping. Drop a track into art/music/:
//
//   cute.ogg   plays in the cute world
//   real.ogg   plays in the real world
//   music.ogg  plays in both, if a world has no track of its own
//
// .ogg, .mp3, .wav and .flac all work (the first one found is used). With no
// file there, the game is just quiet. Both tracks play the whole time, and
// only the one for the world that's showing is turned up, so a slip lets you
// hear the real world's music for a moment too.
// ============================================================================
using Raylib_cs;

static class BackgroundMusic {
  public const float Volume = 0.4f;   // 0 = silent, 1 = full
  // [0] = real, [1] = cute; null = no track.
  static Music?[] tracks = new Music?[2];
  static bool shared;   // the same file plays in both worlds (tracks[0])

  public static void Init(Func<string, string> findArtFile) {
    string find(string name) => new[] { "ogg", "mp3", "wav", "flac" }
      .Select(ext => findArtFile($"music/{name}.{ext}")).FirstOrDefault(path => path != null);
    string both = find("music");
    string[] paths = [find("real") ?? both, find("cute") ?? both];
    for (int i = 0; i < 2; i++) {
      if (paths[i] == null) continue;
      if (i == 1 && paths[1] == paths[0]) { shared = true; continue; }   // one track for both worlds
      var track = Raylib.LoadMusicStream(paths[i]);
      if (!Raylib.IsMusicReady(track)) continue;   // a file raylib can't read: stay quiet
      Raylib.PlayMusicStream(track);
      tracks[i] = track;
    }
  }

  // Once a frame: keeps the music streaming and turns up the showing world's.
  public static void Update() {
    if (shared) {
      if (tracks[0] is Music track) { Raylib.UpdateMusicStream(track); Raylib.SetMusicVolume(track, Volume); }
      return;
    }
    for (int i = 0; i < 2; i++) {
      if (tracks[i] is not Music track) continue;
      Raylib.UpdateMusicStream(track);
      Raylib.SetMusicVolume(track, i == (Scene.cute ? 1 : 0) ? Volume : 0);
    }
  }

  public static void Close() {
    foreach (var t in tracks) if (t is Music track) Raylib.UnloadMusicStream(track);
  }
}
