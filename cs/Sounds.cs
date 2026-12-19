// ============================================================================
// Sounds.cs — plays sound effects stored in the WAD (lumps named DS..., like
// DSPISTOL). Doom's sounds are placeholders until we have our own: a PWAD
// with lumps of the same names replaces them with no code change.
// Like the art, every sound has a real and a cute version: while Scene.cute
// is on, the same name is read from cute.wad instead.
//
// Doom stores a sound as an 8-byte header (format 3, sample rate, sample count)
// followed by the raw samples: one byte each, 0-255, silence = 128. Raylib
// can't read that, but it can read a .wav file, and a .wav is just a 44-byte
// header in front of exactly those same bytes. So we write the header
// ourselves, in memory, and hand Raylib the result.
//
// ----------------------------------------------------------------------------
// NEW FILE for C^2 Doom: not part of kfdf/fake-doom (MIT, https://github.com/kfdf/fake-doom).
// ----------------------------------------------------------------------------
// ============================================================================
using System.IO;
using Raylib_cs;

static class Sounds {
  static WadReader wad, cuteWad;   // null until Init: then Play does nothing (no audio)
  static Func<string, string> findFile;   // finds a file under art/ (or null)
  // The footstep sound (Player.cs plays it). There's no Doom footstep, so it's
  // only a file: art/sounds/DSSTEP.wav (cute) and art/sounds_real/DSSTEP.wav.
  public const string Step = "DSSTEP";
  // Each sound is loaded the first time it's played, then reused.
  // `Sound?` can also be null: the WAD has no sound by that name.
  // The key is (name, cute) so the real and cute versions are kept apart.
  static Dictionary<(string, bool), Sound?> loaded = [];

  // findArtFile turns "sounds/DSSTEP.wav" into its path under art/, or null.
  public static void Init(WadReader realWadReader, WadReader cuteWadReader, Func<string, string> findArtFile) {
    wad = realWadReader;
    cuteWad = cuteWadReader;
    findFile = findArtFile;
    Raylib.InitAudioDevice();
  }

  // Where you're standing and facing (your line of sight, losDx/losDy), for
  // sounds that come from a spot in the map. The game loop sets it every frame.
  static double listenerX, listenerY, listenerDx = 1, listenerDy;
  public static void Listen(double x, double y, double losDx, double losDy) {
    (listenerX, listenerY, listenerDx, listenerDy) = (x, y, losDx, losDy);
  }

  // How far a sound in the map carries, in map units (a floor square is 64),
  // the same as Doom's: full volume up to CloseRange, fading to silent at MaxRange.
  public const double CloseRange = 160, MaxRange = 1200;
  // How far a sound can lean into one ear: 0 = never, 0.5 = all the way.
  const double PanAmount = 0.35;

  // A sound from map position (x, y): quieter with distance, silent past
  // MaxRange, and louder in the ear it's on (doors, lifts, monsters, balloons).
  public static void PlayAt(string name, double x, double y, double volume = 1) {
    var (fade, pan) = Hear(x, y);
    Play(name, volume * fade, pan);
  }
  // How loud (0-1) and where (pan) a sound at (x, y) is from where you stand.
  public static (double volume, double pan) Hear(double x, double y) {
    double dx = x - listenerX, dy = y - listenerY;
    double dist = Math.Sqrt(dx * dx + dy * dy);
    if (dist >= MaxRange) return (0, 0.5);
    double fade = dist <= CloseRange ? 1 : (MaxRange - dist) / (MaxRange - CloseRange);
    // (-losDy, losDx) points to your left, so `side` is +1 straight left, -1 straight right.
    double side = dist < 1 ? 0 : (-dx * listenerDy + dy * listenerDx) / dist;
    return (fade, 0.5 + PanAmount * side);
  }

  // volume: 1 = full, 0 or less = don't bother playing it.
  // pan: 0.5 = both ears, 1 = all left, 0 = all right (raylib's numbers).
  // pitch: 1 = as recorded (footsteps vary it a little so they don't drone).
  // Any sound can be replaced without a WAD: a .wav file named like the lump
  // in art/sounds/ (cute world) or art/sounds_real/ (real world) wins over the
  // WAD, and the other world's file is used if neither world has one.
  public static void Play(string name, double volume = 1, double pan = 0.5, double pitch = 1) {
    volume *= GameSettings.SoundVolume;   // the title screen's SOUND setting
    if (wad == null || volume <= 0) return;
    var key = (name, Scene.cute);
    if (!loaded.TryGetValue(key, out var sound)) {
      string own = findFile($"{(Scene.cute ? "sounds" : "sounds_real")}/{name}.wav");
      string other = findFile($"{(Scene.cute ? "sounds_real" : "sounds")}/{name}.wav");
      loaded[key] = sound = own != null ? Raylib.LoadSound(own)
        : Load(Scene.cute ? cuteWad : wad, name) ?? (other != null ? Raylib.LoadSound(other) : null);
    }
    // C#: `is Sound s` = "if it isn't null, call it s".
    if (sound is not Sound s) return;
    Raylib.SetSoundVolume(s, (float)Math.Min(volume, 1));
    Raylib.SetSoundPan(s, (float)pan);
    Raylib.SetSoundPitch(s, (float)pitch);
    Raylib.PlaySound(s);
  }

  static Sound? Load(WadReader wad, string name) {
    byte[] lump = wad.ReadLump(name);
    if (lump == null || lump.Length < 8 || BitConverter.ToUInt16(lump, 0) != 3) return null;
    int sampleRate = BitConverter.ToUInt16(lump, 2);
    int count = Math.Min(BitConverter.ToInt32(lump, 4), lump.Length - 8);
    // The .wav header: "RIFF", file size, "WAVE", then a "fmt " block that says
    // 1 channel, 8 bits per sample, sampleRate samples a second, then "data".
    // C#: "RIFF"u8 is the text as raw bytes. `using` closes the writer at the end.
    using var memory = new MemoryStream();
    using var writer = new BinaryWriter(memory);
    writer.Write("RIFF"u8);
    writer.Write(36 + count);
    writer.Write("WAVEfmt "u8);
    writer.Write(16);              // size of the fmt block
    writer.Write((short)1);        // plain PCM samples
    writer.Write((short)1);        // mono
    writer.Write(sampleRate);
    writer.Write(sampleRate);      // bytes per second (1 byte per sample)
    writer.Write((short)1);        // bytes per sample frame
    writer.Write((short)8);        // bits per sample
    writer.Write("data"u8);
    writer.Write(count);
    writer.Write(lump, 8, count);
    var wave = Raylib.LoadWaveFromMemory(".wav", memory.ToArray());
    var sound = Raylib.LoadSoundFromWave(wave);
    Raylib.UnloadWave(wave);
    return sound;
  }

  public static void Close() {
    foreach (var sound in loaded.Values) {
      if (sound is Sound s) Raylib.UnloadSound(s);
    }
    if (wad != null) Raylib.CloseAudioDevice();
  }
}
