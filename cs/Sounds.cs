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
// ============================================================================
using System.IO;
using Raylib_cs;

static class Sounds {
  static WadReader wad, cuteWad;   // null until Init: then Play does nothing (no audio)
  // Each sound is loaded the first time it's played, then reused.
  // `Sound?` can also be null: the WAD has no sound by that name.
  // The key is (name, cute) so the real and cute versions are kept apart.
  static Dictionary<(string, bool), Sound?> loaded = [];

  public static void Init(WadReader realWadReader, WadReader cuteWadReader) {
    wad = realWadReader;
    cuteWad = cuteWadReader;
    Raylib.InitAudioDevice();
  }

  // volume: 1 = full, 0 or less = don't bother playing it.
  public static void Play(string name, double volume = 1) {
    if (wad == null || volume <= 0) return;
    var key = (name, Scene.cute);
    if (!loaded.TryGetValue(key, out var sound)) {
      loaded[key] = sound = Load(Scene.cute ? cuteWad : wad, name);
    }
    // C#: `is Sound s` = "if it isn't null, call it s".
    if (sound is not Sound s) return;
    Raylib.SetSoundVolume(s, (float)Math.Min(volume, 1));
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
