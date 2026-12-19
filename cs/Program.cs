// ============================================================================
// Program.cs — the entry point. Runs top to bottom when the game starts:
//   1. load the WAD (the game data file: maps, textures, sprites, palette)
//   2. load the first map and place the player
//   3. open a window with Raylib
//   4. the GAME LOOP: read input → update world + player → render → show on screen
//
// C#: this file uses "top-level statements" — there's no `class Program` or
// `static void Main()`. The compiler treats the loose code in this file as Main.
// The classes it uses live in the other .cs files (Player.cs, Scene.cs, ...)
// plus InputState at the bottom of this file.
//
// Comments starting with "C#:" explain a language feature; the rest explain the game.
//
// ----------------------------------------------------------------------------
// ORIGIN AND CHANGES
// Started from Program.cs in kfdf/fake-doom (MIT, https://github.com/kfdf/fake-doom),
// a Doom renderer that keeps non-rendering features to a minimum (its README).
// Kept from the original: loading the WAD and PWADs, the palettes, the window,
// the multi-threaded render loop, the Space slow-motion view, Tab map and the
// debug keys (zoom, lighting, block renderer, resolution, threads).
// Changed or added for C^2 Doom:
//   - layered WADs: placeholder art, our real-world art, floors.wad, the cute
//     world's WADs, and a start map on the command line
//   - title screen, settings, sound effects and background music
//   - FPS controls: WASD, A/D strafe, mouse look, fire, hug, use, throwables,
//     weapon switching (1-5, mouse wheel); debug doors moved D -> P, look
//     up/down moved Q/A -> R/F
//   - game flow: exits load the next floor, winning, restarting after death
//   - the cute/real world switch (V) and slips (Slips.cs)
//   - weapon sprite, Doom-style status bar, HUD face, screen flashes; the
//     original's debug text overlay was removed
// Major changes below are marked "C2 NEW:" (code added for C^2 Doom) or
// "C2 CHANGE:" (original code that was changed). Search for "C2 " to find them.
// ----------------------------------------------------------------------------
// ============================================================================

// C#: `using X;` lets you write `File` instead of `System.IO.File`.
// `global using` does that for every .cs file in the project at once.
global using System;
global using System.Collections.Generic;
global using System.Linq;
using System.Collections.Concurrent;
using System.IO;
using System.Numerics;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using Raylib_cs;

// ---------------------------------------------------------------------------
// 1. Load the WAD
// ---------------------------------------------------------------------------

// Which game data to use: 0 = doom1.wad (shareware, the default),
// 1 = doom.wad (full Doom), 2 = doom2.wad.
// C#: `args` holds the command-line arguments: `dotnet run -- 2` makes args[0] == "2".
// int.Parse turns the text "2" into the number 2.
int doomVersion = 0;
if (args.Length > 0) {
  doomVersion = int.Parse(args[0]);
}

// C2 CHANGE: the original had only OpenWad, which searched the parent folders itself.
//   The search moved into FindFile so art and music are found the same way.
// Looks for a file named `name` in the folder the game runs from, then in each
// parent folder, and returns its full path. That way doom1.wad and art/... in
// the repo root are found from cs/bin/Debug/...
// `name` can include folders: FindFile("art/sprites/slingshot/idle_0.png").
// C#: a function declared inside top-level code is a "local function".
// `throw` stops the program with an error message if the loop runs out of folders.
string FindFile(string name) {
  string path = AppContext.BaseDirectory[..^1];
  while (path != null) {
    string fullPath = Path.Join(path, name);
    if (File.Exists(fullPath)) return fullPath;
    path = Path.GetDirectoryName(path);   // go up one folder (null once we pass the drive root)
  }
  throw new Exception($"{name} not found");
}
FileStream OpenWad(string name) {
  string fullPath = FindFile(name);
  Console.WriteLine($"Loading {fullPath}");
  return File.OpenRead(fullPath);
}
// C#: a "switch expression" picks a value: 1 → "doom.wad", 2 → "doom2.wad",
// and `_` means "anything else".
var wad = new WadReader(OpenWad(doomVersion switch {
  1 => "doom.wad",
  2 => "doom2.wad",
  _ => "doom1.wad",
}));
// C2 NEW (down to section 2): layered WADs for placeholder art, our real-world art,
//   floors.wad and the cute world, plus a start map on the command line. The original
//   only layered the PWADs named on the command line.
// Any further arguments are PWADs ("patch WADs": custom maps or art) or a map
// to start on: `dotnet run -- 0 E1M3` starts on floor 3, `dotnet run -- 0 my.wad`
// layers my.wad on top. A PWAD only needs what it changes; anything it doesn't
// have comes from the WAD underneath.
// C#: args.Skip(1) = every argument except the first.
// Optional placeholder guards, scientists, weapons and sounds, made by
// tools/placeholders/make_assets.py (see art/placeholder/README.md). Two files
// with the same lump names: c2-real.wad goes on top of Doom's for the real
// world, c2-cute.wad on top of cute.wad for the cute one.
string FindOptional(string name) {
  try { return FindFile(name); } catch (Exception) { return null; }
}
WadReader layerOptional(string name, WadReader under, bool onlyNew = false) =>
  FindOptional(name) == null ? under : new WadReader(OpenWad(name), under, onlyNew);
// The real world keeps Doom's own art: c2-real.wad only fills in what Doom
// has no picture for (the dean, bubbles, water drops...).
wad = layerOptional("art/placeholder/c2-real.wad", wad, onlyNew: true);
// Real-world sprites Doom has no stand-in for (the crossbow's bolt), from
// tools/make_art_wad.py.
wad = layerOptional("art/real-art.wad", wad);
// Our six floors (E1M1-E1M6), made by tools/make_floors.py. They replace the
// shareware maps of the same names. Only on top of doom1.wad: the other WADs
// keep their own maps.
bool ourFloors = doomVersion == 0 && FindOptional("floors.wad") != null;
if (ourFloors) wad = layerOptional("floors.wad", wad);
if (ourFloors) Scene.openingMap = "E1M1";   // the fists-only opening (see Scene.fistsOpening)
string startMap = null;
foreach (string arg in args.Skip(1)) {
  if (arg.EndsWith(".wad", StringComparison.OrdinalIgnoreCase)) {
    wad = new WadReader(OpenWad(arg), wad);
  } else {
    startMap = arg.ToUpperInvariant();
  }
}
// Everything above is the REAL world. The CUTE world (the kid's drawing the
// player's brain shows them, see ROADMAP "Two art styles") comes from
// cute.wad: lumps with the same names, layered on top, so anything it doesn't
// replace stays real. Right now it's all placeholders made by
// tools/make_placeholder_cute.py.
var cuteWad = layerOptional("art/placeholder/c2-cute.wad", new WadReader(OpenWad("cute.wad"), wad));
// Finished cute art (walls from art/textures/, packed by tools/make_art_wad.py)
// goes on top of the placeholders. The real world keeps Doom's own textures.
cuteWad = layerOptional("art/cute-art.wad", cuteWad);

// ---------------------------------------------------------------------------
// 2. Load the first map
// ---------------------------------------------------------------------------

// C2 CHANGE: firstMap and startMap replace the fixed first map, and Scene also gets the
//   cute WAD.
// Doom 1 maps are named E<episode>M<map> (E1M1); Doom 2 maps are MAP01, MAP02...
// firstMap is floor 1: where every run starts, and where you go back to when you die.
string firstMap = doomVersion == 2 ? "MAP01" : "E1M1";
string mapName = startMap != null && wad.IsValidMap(startMap) ? startMap : firstMap;
string skyTexture = "SKY1";
// Scene = everything about the current map: walls, rooms, monsters. See Scene.cs.
var scene = new Scene(wad, cuteWad, mapName, skyTexture);

// The renderer doesn't produce colors directly: every pixel is a number 0–255,
// an index into the palette (Doom's 256 colors). The palette turns an index into
// a real color. Colors are stored as one uint: 0xAABBGGRR (alpha, blue, green, red).
var normalPalette = wad.ReadPalette(0);
// A brightened copy of the palette, toggled with O.
// C#: `color >> 8 & 0xff` shifts the bits right 8 places and keeps the lowest
// 8 bits — that's how you pull one byte (green here) out of a packed color.
var overbrightPalette = normalPalette.AsSpan().ToArray();
for (int i = 0; i < overbrightPalette.Length; i++) {
  uint color = overbrightPalette[i];
  uint r = color & 0xff;
  uint g = color >> 8 & 0xff;
  uint b = color >> 16 & 0xff;
  r = Math.Min(0xff, (r + 30) * 3 / 2);
  g = Math.Min(0xff, (g + 30) * 3 / 2);
  b = Math.Min(0xff, (b + 30) * 3 / 2);
  overbrightPalette[i] =  0xff000000 | b << 16 | g << 8 | r;
}
// C2 CHANGE: O used to swap the palette directly; now it sets brighten, and the cute
//   world always uses the normal palette (see the game loop).
// The real world starts brightened (O toggles it). The cute world always uses
// the normal palette: brightening it washes the paper drawings out to white.
bool brighten = true;
var palette = overbrightPalette;   // the palette currently in use

// One InputState object, reused every frame — the loop overwrites its fields.
// C#: `var` lets the compiler work out the type (here: InputState).
// `new` creates an object from a class.
var input = new InputState();
var player = new Player(scene);
// C2 CHANGE: the 3D view used to fill the whole 320x200 screen; it now stops at row
//   168, leaving room for the status bar.
// The screen is Doom's 320×200: the 3D view is the top 320×168 of it, drawn on
// 1 thread, and the status bar fills the 32 rows under it (see drawStatusBar).
// PageUp/PageDown change the resolution; Home/End change the thread count.
const int barTop = 168;
var renderers = new Renderers(scene, player, 320, barTop, 1);

// ---------------------------------------------------------------------------
// 3. Open the window (Raylib handles the window, keyboard, mouse and drawing)
// ---------------------------------------------------------------------------
Raylib.InitWindow(renderers.width * 2, renderers.width * 2 * 200 / 320, "Fake Doom");
// C2 NEW: mouse look.
// Hide the mouse pointer and lock it to the window, so it can move forever
// (for mouse look) without hitting the edge of the screen.
Raylib.DisableCursor();
// C#: `|` combines two flags into one value: resizable AND maximized.
Raylib.SetWindowState(ConfigFlags.ResizableWindow | ConfigFlags.MaximizedWindow);
// Doom ran at 35 frames per second, and all movement speeds assume that.
Raylib.SetTargetFPS(35);
// C2 NEW: settings, sound effects and music (GameSettings.cs, Sounds.cs,
//   BackgroundMusic.cs).
// Sound effects come from the WAD too (see Sounds.cs).
// The title screen's settings (music and sound volume, mouse speed) live in
// settings.txt next to doom1.wad.
GameSettings.Load(Path.Join(Path.GetDirectoryName(FindFile("doom1.wad")), "settings.txt"));
Sounds.Init(wad, cuteWad, findArt);
BackgroundMusic.Init(findArt, findArtFolder);

// canvas = a texture on the graphics card the size of our 320×168 view.
// pixels = our copy of that image in normal memory, one uint color per pixel.
// Each frame: renderer fills `pixels` → copied into `canvas` → stretched to the window.
var canvas = Raylib.LoadRenderTexture(renderers.width, renderers.height);
var pixels = new uint[renderers.width * renderers.height];
// C2 NEW (down to wadPicture): loading the weapon sprites, HUD faces, the status bar
//   and its numbers.
// The weapon you hold, drawn on top of the 3D view (see drawWeaponAndHud).
// Every picture has two looks: [0] = real, from a folder ending in _real
// (the crossbow), and [1] = cute (the slingshot). Art in art/ wins; until there
// is some, the placeholder in art/placeholder/ is used. No fire picture = use
// the idle one; no real picture = the cute one in both worlds. A weapon can
// have several fire pictures, fire_0.png, fire_1.png, ..., played in order
// over one swing or shot (the candy cane's hit, the slingshot's shot).
string findArt(string rel) => FindOptional("art/" + rel) ?? FindOptional("art/placeholder/" + rel);
// The same for a folder under art/ (for the music playlist), or null.
string findArtFolder(string rel) {
  for (string path = AppContext.BaseDirectory[..^1]; path != null; path = Path.GetDirectoryName(path)) {
    string fullPath = Path.Join(path, "art", rel);
    if (Directory.Exists(fullPath)) return fullPath;
  }
  return null;
}
Texture2D load(string path) => Raylib.LoadTexture(path);
// C#: an array of tuples, one (idle, fire) pair per weapon, same order as
// Player.Weapons; each look is its own array, picked with Scene.cute.
var weaponTextures = new[] { "_real", "" }.Select(suffix => Player.Weapons.Select(w => {
  string idlePath = findArt($"sprites/{w.folder}{suffix}/idle_0.png")
    ?? findArt($"sprites/{w.folder}/idle_0.png");
  var idle = load(idlePath);
  // The fire frames come from the same folder as fire_0.png.
  string folder = findArt($"sprites/{w.folder}{suffix}/fire_0.png") != null ? $"sprites/{w.folder}{suffix}" : $"sprites/{w.folder}";
  var fire = new List<Texture2D>();
  for (string path; (path = findArt($"{folder}/fire_{fire.Count}.png")) != null;) fire.Add(load(path));
  if (fire.Count == 0) fire.Add(idle);
  return (idle, fire: fire.ToArray());
}).ToArray()).ToArray();
// HUD portraits (art/placeholder/hud/face_real/ and face/): health0 (fine) ..
// health4, hurt, dead. If they're missing, drawFace draws the circle smiley.
string[] faceNames = ["health0", "health1", "health2", "health3", "health4", "hurt", "dead"];
var faceTextures = new[] { "face_real", "face" }.Select(folder => faceNames
  .Select(n => findArt($"hud/{folder}/{n}.png"))
  .Select(path => path == null ? (Texture2D?)null : load(path)).ToArray()).ToArray();
// The status bar faces drawn from Charles's strips (art/hud/faces/real/ and
// cute/, cut by tools/split_faces.py): [world][pain level 0-3][frame], with
// frames in this order, then dead.png in faceDead[world]. Pain 0 is full health.
string[] faceFrames = ["straight", "grin", "ouch", "right", "rampage", "left", "turnleft", "turnright"];
var faceStrips = new[] { "real", "cute" }.Select(world => Enumerable.Range(0, 4).Select(pain => faceFrames
  .Select(f => findArt($"hud/faces/{world}/pain{pain}_{f}.png"))
  .Select(path => path == null ? (Texture2D?)null : load(path)).ToArray()).ToArray()).ToArray();
var faceDead = new[] { "real", "cute" }
  .Select(world => findArt($"hud/faces/{world}/dead.png"))
  .Select(path => path == null ? (Texture2D?)null : load(path)).ToArray();
// Idle glances: the frame the face holds now and frames until it picks again.
int faceGlance = 0, faceGlanceTimer = 0;
// The status bar, laid out like Doom's: art/hud/statusbar_real.png and
// statusbar.png (cute). Each picture is the 320 × 32 bar, a 1-pixel gap, then
// the 40 × 32 ARMS panel, which goes over the FRAG box as in Doom's single player.
var barTextures = new[] { "statusbar_real", "statusbar" }
  .Select(n => findArt($"hud/{n}.png"))
  .Select(path => path == null ? (Texture2D?)null : load(path)).ToArray();
// Its numbers, [0] = real, [1] = cute. The real world uses Doom's own number
// pictures from the WAD: STTNUM (big red), STYSNUM (small yellow) and STGNUM
// (small gray, weapons you don't have). The cute world uses crayon numbers from
// art/hud/numbers/ (tools/draw_hud_numbers.py). Index 10 of a big set is the %.
Texture2D? cuteNumber(string name) => findArt($"hud/numbers/{name}.png") is string path ? load(path) : null;
Texture2D?[][] bigNumbers = [
  [.. Enumerable.Range(0, 10).Select(i => wadPicture($"STTNUM{i}")), wadPicture("STTPRCNT")],
  [.. Enumerable.Range(0, 10).Select(i => cuteNumber($"big_{i}")), cuteNumber("big_percent")],
];
Texture2D?[][] smallNumbers = [
  [.. Enumerable.Range(0, 10).Select(i => wadPicture($"STYSNUM{i}"))],
  [.. Enumerable.Range(0, 10).Select(i => cuteNumber($"small_{i}"))],
];
Texture2D?[][] grayNumbers = [
  [.. Enumerable.Range(0, 10).Select(i => wadPicture($"STGNUM{i}"))],
  [.. Enumerable.Range(0, 10).Select(i => cuteNumber($"small_gray_{i}"))],
];
// A picture lump from the WAD as a texture (see-through where it has no
// pixels), or null if the WAD doesn't have it.
Texture2D? wadPicture(string name) {
  var picture = wad.ReadPicture(name);
  if (picture == null) return null;
  var rgba = new uint[picture.width * picture.height];
  for (int col = 0; col < picture.width; col++) {
    foreach (var post in picture.EnumeratePosts(col)) {
      var data = post.pixels.Span;
      for (int row = post.from, i = 1; row < post.upto && row < picture.height; row++, i++) {
        rgba[row * picture.width + col] = normalPalette[data[i]];
      }
    }
  }
  var image = Raylib.GenImageColor(picture.width, picture.height, Color.Blank);
  var texture = Raylib.LoadTextureFromImage(image);
  Raylib.UnloadImage(image);
  Raylib.UpdateTexture(texture, rgba);
  return texture;
}
// C#: a function can return two values at once as a "tuple": (Vector2, float).
// `var (position, scale) = ...` unpacks them into two variables.
var (position, scale) = getPositionAndScale();
// Works out how big to draw the 320×200 screen (the canvas plus the status bar
// under it) so it fills the window without stretching, with dark bars on the
// sides or top/bottom ("letterboxing").
(Vector2, float) getPositionAndScale() {
  float windowWidth = Raylib.GetRenderWidth();
  float windowHeight = Raylib.GetRenderHeight();
  float canvasWidth = canvas.Texture.Width;
  // C2 CHANGE: always 320x200 (the view plus the status bar), not the canvas's own
  //   height.
  float canvasHeight = canvasWidth * 200 / 320;
  if (windowWidth / windowHeight > canvasWidth / canvasHeight) {
    float scale = windowHeight / canvasHeight;
    float offset = (windowWidth - scale * canvasWidth) / 2;
    return (new Vector2(offset, 0), scale);
  } else {
    float scale = windowWidth / canvasWidth;
    float offset = (windowHeight - scale * canvasHeight) / 2;
    return (new Vector2(0, offset), scale);
  }
}

// C2 CHANGE: the original's debug overlay (displayText and a stopwatch) was removed
//   here; `won` is new.
bool won = false;            // you exited the last floor
bool showMap = false;        // Tab: overhead map instead of the 3D view
string newMapName = "";      // map name being typed with number keys
// pipe1/pipe2 keep render threads in step during the Space slow-motion view.
var pipe1 = new BlockingCollection<object>();
var pipe2 = new BlockingCollection<object>();

// C2 CHANGE: loading a map moved out of the game loop into loadMap, which can carry
//   health, ammo and weapons to the next floor. nextMapName is new.
// Loads map `name` with a fresh Scene and Player. keepStats = carry health and
// candy over (going to the next floor), or start fresh (a new run after dying).
void loadMap(string name, bool keepStats) {
  mapName = name;
  // Each episode/map range has its own sky.
  // C#: mapName[3..] is a "range": the text from index 3 to the end ("MAP12" → "12").
  if (doomVersion == 2) {
    int map = int.Parse(mapName[3..]);
    skyTexture = map <= 11 ? "SKY1" : map <= 20 ? "SKY2" : "SKY3";
  } else if (doomVersion == 1) {
    skyTexture = "SKY" + mapName[1];
  }
  var oldPlayer = player;
  scene = new Scene(wad, cuteWad, mapName, skyTexture);
  player = new Player(scene);
  // Floor 1 always starts fresh, so its fists-only opening plays even when
  // you jump there with the floor keys.
  if (keepStats && !scene.fistsOpening) {
    player.health = oldPlayer.health;
    player.ammo = oldPlayer.ammo;
    player.hasWeapon = oldPlayer.hasWeapon;
    player.weapon = oldPlayer.weapon;
    // Skipped ahead from the opening before the guard dropped the slingshot.
    player.hasWeapon[1] = true;
  }
  renderers = new Renderers(scene, player, renderers.width, renderers.height, renderers.threads);
}
// The map after this one: MAP07 → MAP08, E1M3 → E1M4. In Doom 1 the
// episode ends after map 8 (null = no next map, you win), and the secret
// map 9 leads back to map 4.
// With our floors.wad loaded there are only six floors: beating floor 6 wins.
string nextMapName() {
  if (doomVersion == 2) return $"MAP{int.Parse(mapName[3..]) + 1:00}";
  // C#: mapName[3] is a char like '3'; subtracting '0' turns it into the number 3.
  int map = mapName[3] - '0';
  if (map == 8 || ourFloors && map >= 6) return null;
  return $"E{mapName[1]}M{(map == 9 ? 4 : map + 1)}";
}

// C2 NEW: the title screen (and the block at the top of the game loop).
// The title screen (TitleScreen.cs) comes first, unless a map was named on
// the command line (`dotnet run -- 0 E1M3` jumps straight in, as before).
// On the title the mouse pointer shows, and Esc goes back a page instead of
// closing the window straight away.
bool onTitle = startMap == null;
TitleScreen.Init(findArt, load);
if (onTitle) {
  Raylib.EnableCursor();
  Raylib.SetExitKey(KeyboardKey.Null);
}

// ---------------------------------------------------------------------------
// 4. The game loop — every pass is one frame. Runs until the window is closed
//    (or Esc is pressed). `!` means "not".
// ---------------------------------------------------------------------------
while (!Raylib.WindowShouldClose() && !TitleScreen.quit) {
  // --- Title screen: the menu runs instead of the game until START GAME ------
  if (onTitle) {
    if (Raylib.IsWindowResized()) (position, scale) = getPositionAndScale();
    float titlePx = canvas.Texture.Width * scale / 320;
    if (TitleScreen.Update(position, titlePx)) {
      onTitle = false;
      BackgroundMusic.titleReal = false;
      Raylib.DisableCursor();
      Raylib.SetExitKey(KeyboardKey.Escape);
      Raylib.GetMouseDelta();   // forget the pointer's last move, so the view doesn't jump
    } else {
      BackgroundMusic.titleReal = TitleScreen.real;
      BackgroundMusic.Update();
      Raylib.BeginDrawing();
      // The cursor is the kid's grin from the status bar (cute or real).
      TitleScreen.Draw(position, titlePx, faceStrips[TitleScreen.real ? 0 : 1][0][1]);
      Raylib.EndDrawing();
      continue;
    }
  }
  // --- Read input -----------------------------------------------------------
  // IsKeyPressed = true only on the FIRST frame a key goes down. Use it for
  //                toggles, or holding the key would flip it 35 times a second.
  // IsKeyDown    = true on EVERY frame the key is held. Use it for movement.

  // Toggles. `x = !x` flips a bool: true → false, false → true.
  if (Raylib.IsKeyPressed(KeyboardKey.O)) {
    brighten = !brighten;
  }
  // C2 NEW: V switches between the cute and real worlds.
  if (Raylib.IsKeyPressed(KeyboardKey.V)) {
    // Swap every texture, sprite and sound: real ↔ cute. On floors 2-6 the
    // real world still slips through now and then (see Slips.cs).
    Slips.chosenCute = !Slips.chosenCute;
  }
  if (Raylib.IsKeyPressed(KeyboardKey.Tab)) {
    showMap = !showMap;
  }
  // C2 CHANGE: this was D in the original; D now strafes.
  if (Raylib.IsKeyPressed(KeyboardKey.P)) {
    input.doorsOpen = !input.doorsOpen;     // debug: open every door / lower every lift
  }
  if (Raylib.IsKeyPressed(KeyboardKey.L)) {
    input.fullbright = !input.fullbright;   // ignore room lighting
  }
  if (Raylib.IsKeyPressed(KeyboardKey.B)) {
    input.noblock = !input.noblock;         // turn off the floor "block renderer" speed trick (see README)
  }
  // One-frame presses: renderer settings.
  input.incResolution = Raylib.IsKeyPressed(KeyboardKey.PageUp);
  input.decResolution = Raylib.IsKeyPressed(KeyboardKey.PageDown);
  input.incThreads = Raylib.IsKeyPressed(KeyboardKey.Home);
  input.decThreads = Raylib.IsKeyPressed(KeyboardKey.End);
  // C2 CHANGE: W and S added; look up/down moved from Q/A to R/F (Q is now hug, A
  //   strafes).
  // Held keys: movement. `||` means "or" — arrow keys OR numpad both work.
  // C#: KeyboardKey.Up is an "enum" value: a named constant for a key code.
  input.forward = Raylib.IsKeyDown(KeyboardKey.Up) || Raylib.IsKeyDown(KeyboardKey.Kp8) || Raylib.IsKeyDown(KeyboardKey.W);
  input.back = Raylib.IsKeyDown(KeyboardKey.Down) || Raylib.IsKeyDown(KeyboardKey.Kp2) || Raylib.IsKeyDown(KeyboardKey.S);
  input.left = Raylib.IsKeyDown(KeyboardKey.Left) || Raylib.IsKeyDown(KeyboardKey.Kp4);
  input.right = Raylib.IsKeyDown(KeyboardKey.Right) || Raylib.IsKeyDown(KeyboardKey.Kp6);
  input.up = Raylib.IsKeyDown(KeyboardKey.R);
  input.down = Raylib.IsKeyDown(KeyboardKey.F);
  input.zoomIn = Raylib.IsKeyDown(KeyboardKey.Z);
  input.zoomOut = Raylib.IsKeyDown(KeyboardKey.X);
  input.creep = Raylib.IsKeyDown(KeyboardKey.LeftShift);
  input.strafe = Raylib.IsKeyDown(KeyboardKey.LeftAlt);
  // C2 NEW (down to the Space key): A/D strafe, mouse look, fire, hug, use and
  //   throwables.
  input.strafeLeft = Raylib.IsKeyDown(KeyboardKey.A);
  input.strafeRight = Raylib.IsKeyDown(KeyboardKey.D);
  // Mouse look: how far the mouse moved since last frame, in pixels.
  // C#: GetMouseDelta returns a Vector2, a small struct with .X and .Y.
  // Read it once into a variable, then copy out both parts.
  var mouseDelta = Raylib.GetMouseDelta();
  input.mouseDx = mouseDelta.X;
  input.mouseDy = mouseDelta.Y;
  // Fire: left mouse button or left Ctrl (Doom's fire key). IsMouseButtonDown,
  // not Pressed, so holding it keeps firing; Player's fireCooldown sets the pace.
  input.fire = Raylib.IsMouseButtonDown(MouseButton.Left) || Raylib.IsKeyDown(KeyboardKey.LeftControl);
  // Hug (melee): right mouse button or Q. Use (doors, lifts, exit switches): E.
  input.hug = Raylib.IsMouseButtonDown(MouseButton.Right) || Raylib.IsKeyDown(KeyboardKey.Q);
  input.use = Raylib.IsKeyPressed(KeyboardKey.E);
  // Throwables: G = water balloon (splash damage), C = glow stick (stuns
  // anything that sees it, and flashes you if you look at it).
  input.throwBalloon = Raylib.IsKeyPressed(KeyboardKey.G);
  input.throwGlow = Raylib.IsKeyPressed(KeyboardKey.C);
  // Space: slow-motion mode that shows the frame being drawn column by column.
  // It hands the renderer a "callback" (drawSceneCallback, below) to call
  // after every column, so the screen updates mid-frame.
  if (Raylib.IsKeyPressed(KeyboardKey.Space) && renderers.HoldingSpaceCallback == null) {
    Raylib.SetTargetFPS(renderers.width / 4);
    renderers.FillPixels(120);
    Array.Fill(pixels, palette[120]);
    renderers.HoldingSpaceCallback = drawSceneCallback;
  }
  // C2 NEW: weapon switching with the mouse wheel.
  // Mouse wheel: next / previous weapon you have.
  float wheel = Raylib.GetMouseWheelMove();
  if (wheel != 0 && !showMap) {
    int step = wheel < 0 ? 1 : -1, n = Player.Weapons.Length;
    for (int idx = (player.weapon + step + n) % n; idx != player.weapon; idx = (idx + step + n) % n) {
      if (player.hasWeapon[idx]) { player.SelectWeapon(idx); break; }
    }
  }
  // Number keys: 1-5 pick a weapon. With the Tab map open they pick a map
  // instead (in doom1.wad, pressing 3 loads E1M3), as before.
  // GetKeyPressed returns queued key presses one at a time, then 0 when empty.
  // C#: `break` leaves the loop; `continue` skips to the next pass of the loop.
  while (true) {
    int key = Raylib.GetKeyPressed();
    if (key == 0) break;
    int keyNum = key - (int)KeyboardKey.Zero;
    if (keyNum < 0 || keyNum > 9) continue;
    // C2 CHANGE: number keys only picked a map in the original; now they pick a weapon
    //   unless the Tab map is open.
    if (!showMap) {
      player.SelectWeapon(keyNum - 1);
      continue;
    }
    if (doomVersion == 2) {
      if (newMapName == "") {
        newMapName = "MAP" + keyNum;
      } else {
        newMapName += keyNum;
      }
    } else if (doomVersion == 1) {
      if (newMapName == "") {
        newMapName = "E" + keyNum;
      } else {
        newMapName += "M" + keyNum;
      }      
    } else {
      newMapName = "E1M" + keyNum;
    }
  }
  // --- Update the world -------------------------------------------------------
  // C2 NEW: slips, positional sound and music every frame. Below, scene.Update also
  //   takes the player now.
  // Three cases:
  //   1. still typing a map name (or none)   → normal frame
  //   2. finished typing but name is invalid → forget it, normal frame
  //   3. valid new map name                  → load that map, new player
  // A normal frame updates the map (doors, flickering lights), then the player
  // (movement), then the renderers (resolution/thread changes).
  // The real world showing through the drawing, floors 2-6 (Slips.cs).
  Slips.Update(ourFloors ? mapName[3] - '0' : 0, scene);
  // Sounds in the map fade with distance from where you stand (Sounds.PlayAt).
  Sounds.Listen(player.x, player.y, player.losDx, player.losDy);
  BackgroundMusic.Update();
  palette = brighten && !Scene.cute ? overbrightPalette : normalPalette;
  if (newMapName.Length < mapName.Length) {
    scene.Update(input, player);
    player.Update(input);
    renderers.Update(input);
  } else if (newMapName == mapName || !wad.IsValidMap(newMapName)) {
    newMapName = "";
    scene.Update(input, player);
    player.Update(input);
    renderers.Update(input);
  } else {
    loadMap(newMapName, true);
    newMapName = "";
  }
  // C2 NEW: exits, winning, and restarting after death.
  // Reached an exit: on to the next floor, keeping health and candy.
  // No next floor means you beat the game.
  if (player.exited) {
    string next = nextMapName();
    if (next != null && wad.IsValidMap(next)) {
      loadMap(next, true);
    } else {
      won = true;
      player.exited = false;
    }
  }
  // Dead (and the death has played for a second), or won: click or press E
  // to start a new run from floor 1.
  bool restartPressed = Raylib.IsMouseButtonPressed(MouseButton.Left) || input.use;
  if (restartPressed && (won || player.health <= 0 && player.deadTimer > 35)) {
    won = false;
    loadMap(firstMap, false);
  }
  // If the resolution changed, make a new canvas of the new size.
  if (renderers.width != canvas.Texture.Width) {
    Raylib.UnloadRenderTexture(canvas);
    canvas = Raylib.LoadRenderTexture(renderers.width, renderers.height);
    pixels = new uint[renderers.width * renderers.height];
    (position, scale) = getPositionAndScale();
  } else if (Raylib.IsWindowResized()) {
    (position, scale) = getPositionAndScale();
  }
  // --- Render ----------------------------------------------------------------
  if (showMap) {
    renderers.RenderMap().CopyTo(pixels);
  } else {
    // The screen is split into vertical strips, one per thread, drawn at the
    // same time. Parallel.For runs strips 1..threads-1 on other CPU cores
    // while this thread draws strip 0; task.Wait() waits for the rest to finish.
    // C#: `() => ...` is a lambda — a small unnamed function passed as a value.
    var task = Task.Run(() => Parallel.For(1, renderers.threads, renderViewport));
    renderViewport(0);
    task.Wait();   
  }
  // Renders strip `i`, then turns its palette indexes (bytes 0–255) into real
  // colors in `pixels`. For speed it handles two pixels per step: it reads two
  // bytes as one ushort and writes two uint colors as one ulong.
  // C#: MemoryMarshal.Cast views the same memory as a different number type
  // without copying it. `>> 1` is a fast way to divide by 2.
  void renderViewport(int i) {
    var (data, viewportOffset, viewportWidth) = renderers.RenderScene(i);
    int dataIdx = 0;
    var data2 = MemoryMarshal.Cast<byte, ushort>(data.Span);
    var pixels2 = MemoryMarshal.Cast<uint, ulong>(pixels);
    for (int row = 0; row < renderers.height; row++) {
      int from = row * (renderers.width >> 1) + (viewportOffset >> 1);
      int upto = from + (viewportWidth >> 1);
      for (int idx = from; idx < upto; idx++) {
        ushort pair = data2[dataIdx++];
        pixels2[idx] = palette[pair & 0xff] | (ulong)palette[pair >> 8 & 0xff] << 32;
      }
    }
  }
  // --- Show the finished frame --------------------------------------------------
  drawPixels();
}
// The loop ended (window closed): free the textures and close the window.
Raylib.UnloadRenderTexture(canvas);
// C2 NEW: free the title, weapon and HUD textures, and close the audio.
TitleScreen.Unload();
foreach (var (idle, fire) in weaponTextures.SelectMany(look => look)) {
  Raylib.UnloadTexture(idle);
  foreach (var frame in fire) if (frame.Id != idle.Id) Raylib.UnloadTexture(frame);
}
foreach (var hudTexture in faceStrips.SelectMany(levels => levels).Concat(faceDead.Select(t => new[] { t })).Concat(faceTextures).Concat(bigNumbers).Concat(smallNumbers).Concat(grayNumbers).SelectMany(look => look).Concat(barTextures)) {
  if (hudTexture is Texture2D t) Raylib.UnloadTexture(t);
}
BackgroundMusic.Close();
Sounds.Close();
Raylib.CloseWindow();

// Space slow-motion: the renderer calls this after drawing each column (column >= 0)
// or each floor/ceiling row (column < 0; `~column` turns it back into the row number).
// It copies that piece into `pixels` and shows it, so you watch the frame being built.
// With several threads, strip 0 waits for the others (pipe1) before showing the
// screen, then releases them (pipe2) so they all move one step together.
void drawSceneCallback(
  ReadOnlySpan<byte> data, int column, 
  int viewportOffset, int viewportWidth
) {
  if (column >= 0) {
    int dataIdx = column;
    int from = column + viewportOffset;
    for (int idx = from; idx < pixels.Length; idx += renderers.width) {
      pixels[idx] = palette[data[dataIdx]];
      dataIdx += viewportWidth;
    }
  } else {
    int dataIdx = ~column * viewportWidth;
    int from = ~column * renderers.width + viewportOffset;
    int upto = from + viewportWidth;
    for (int idx = from; idx < upto; idx++) {
      pixels[idx] = palette[data[dataIdx++]];
    }
  }
  if (viewportOffset != 0) {
    pipe1.Add(null);
    pipe2.Take();
    return;
  }
  for (int i = 1; i < renderers.threads; i++) pipe1.Take();
  drawPixels();
  if (!Raylib.IsKeyDown(KeyboardKey.Space)) {
    Raylib.SetTargetFPS(35);
    renderers.HoldingSpaceCallback = null;
  }
  for (int i = 1; i < renderers.threads; i++) pipe2.Add(null);
};

// Puts `pixels` on screen: upload it to the canvas texture, draw the canvas
// scaled up to fill the window, then the weapon + HUD on top.
// Everything Raylib draws must be between BeginDrawing() and EndDrawing(),
// and later draws land on top of earlier ones (like painting in layers).
void drawPixels() {
  Raylib.UpdateTexture(canvas.Texture, pixels);
  Raylib.BeginDrawing();
  Raylib.ClearBackground(Color.DarkGray);
  Raylib.DrawTextureEx(canvas.Texture, position, 0, scale, Color.White);
  // C2 CHANGE: the original drew its debug text here.
  drawWeaponAndHud(showMap);
  Raylib.EndDrawing();
}

// C2 NEW (down to hudText): the weapon sprite, status bar, HUD face, screen flashes and
//   messages.
// The weapon sprite, the status bar, then screen flashes and messages on top.
// All positions are in "Doom pixels": the screen is 320 × 200 of them, whatever
// the window size or the PageUp/PageDown resolution. `px` converts Doom pixels
// to window pixels, and everything is measured from `position` (the top-left
// corner of the game image inside the letterbox bars).
const float weaponScale = 0.6f;   // see drawWeaponAndHud
void drawWeaponAndHud(bool mapOpen) {
  float px = canvas.Texture.Width * scale / 320;
  if (!mapOpen) drawWeapon(px);
  drawStatusBar(px);

  // Screen flashes: red when hurt (stronger for bigger hits), yellow on a pickup.
  // C#: `new Color(r, g, b, alpha)`; alpha 0 = invisible, 255 = solid.
  int w = (int)(320 * px), h = (int)(200 * px);
  if (player.hurtTimer > 0) {
    Raylib.DrawRectangle((int)position.X, (int)position.Y, w, h, new Color(255, 0, 0, Math.Min(160, player.hurtTimer * 8)));
  }
  // A glow stick you looked at: a white flash that fades fast.
  if (player.flashTimer > 0) {
    Raylib.DrawRectangle((int)position.X, (int)position.Y, w, h, new Color(255, 255, 255, Math.Min(230, player.flashTimer * 30)));
  }
  if (player.pickupTimer > 0) {
    Raylib.DrawRectangle((int)position.X, (int)position.Y, w, h, new Color(255, 230, 0, 40));
  }
  // Big message in the middle of the screen.
  string message =
    won ? "YOU WIN!" :
    player.health <= 0 ? "YOU DIED" : null;
  if (message != null) {
    int bigFont = (int)(24 * px), fontSize = (int)(10 * px);
    hudText(message, (int)(position.X + 160 * px) - Raylib.MeasureText(message, bigFont) / 2, (int)(position.Y + 70 * px), bigFont);
    string hint = "click to start again from floor 1";
    hudText(hint, (int)(position.X + 160 * px) - Raylib.MeasureText(hint, fontSize) / 2, (int)(position.Y + 100 * px), fontSize);
  }
}
// The weapon sprite at the bottom center of the 3D view, just above the status bar.
void drawWeapon(float px) {
  // Show the "fired" frame for the first half of the cooldown after a shot,
  // and kick the weapon down 4 Doom pixels for the first few frames.
  // C#: `cond ? a : b` picks a if cond is true, else b.
  int look = Scene.cute ? 1 : 0;   // which of the two looks: real or cute
  var (idleTex, fireTex) = weaponTextures[look][player.weapon];
  var sprite = player.fireCooldown > 6 ? fireTex[0] : idleTex;
  float kick = player.fireCooldown > 9 ? 4 : 0;
  // Several fire frames: spread them evenly over the weapon's cooldown, no kick.
  // C#: `elapsed * n / cooldown` is integer division, so it steps 0, 1, 2 ...
  if (fireTex.Length > 1 && player.swinging && player.fireCooldown > 0) {
    int cooldown = player.CurrentWeapon.cooldown;
    int elapsed = cooldown - player.fireCooldown;
    sprite = fireTex[Math.Clamp(elapsed * fireTex.Length / cooldown, 0, fireTex.Length - 1)];
    kick = 0;
  }
  // Hugging: the slingshot dips out of the way (placeholder until there are
  // hug frames). Dead: it's gone.
  if (player.hugCooldown > 5) kick = 40;
  if (player.health <= 0) kick = 200;
  // C#: Vector2 is a pair of floats (X, Y); `+` adds both parts at once.
  // `2f` is a float literal: dividing by a plain `2` would round down (integer division).
  // Weapon pictures are drawn on a 320 x 180 canvas, which at full size made
  // them fill half the screen; weaponScale shrinks them to about Doom's size
  // (its pistol is ~60 Doom pixels tall), still centered on the bottom edge.
  var spritePos = position + new Vector2(
    (320 - sprite.Width * weaponScale) / 2f * px,      // centered left-to-right
    (barTop - sprite.Height * weaponScale + kick) * px);  // sitting on the status bar
  Raylib.DrawTextureEx(sprite, spritePos, 0, px * weaponScale, Color.White);
}
// The status bar under the 3D view, in the world that's showing (so it changes
// with V and with slips). Positions are Doom's own (st_stuff.c), measured from
// the bar's top-left corner, so the numbers land in the boxes drawn on the bar.
//   AMMO    the weapon in your hands (blank for hands and the candy cane)
//   HEALTH  with a %
//   ARMS    over FRAG: 2-5 for the slingshot, candy cane, bubble blower and
//           super soaker, bright once you have them
//   face    in the black box
//   ARMOR   there's no armor, so it counts glow sticks (flash grenades)
//   keys    the three small boxes stay empty (there are no keys)
//   table   ammo / most you can carry, one row per ammo kind; the rows Doom
//           calls BULL, SHEL, RCKT, CELL hold candy, water, balloons, bubbles
void drawStatusBar(float px) {
  int look = Scene.cute ? 1 : 0;
  // Doom pixels → a window rectangle.
  Rectangle at(float x, float y, float w, float h) => new(position.X + x * px, position.Y + (barTop + y) * px, w * px, h * px);
  if (barTextures[look] is Texture2D bar) {
    float k = bar.Height / 32f;   // a picture drawn bigger than Doom's 32 rows still fits
    Raylib.DrawTexturePro(bar, new Rectangle(0, 0, 320 * k, 32 * k), at(0, 0, 320, 32), Vector2.Zero, 0, Color.White);
    if (bar.Width >= 361 * k) {
      Raylib.DrawTexturePro(bar, new Rectangle(321 * k, 0, 40 * k, 32 * k), at(104, 0, 40, 32), Vector2.Zero, 0, Color.White);
    }
  } else {
    Raylib.DrawRectangle((int)position.X, (int)(position.Y + barTop * px), (int)(320 * px), (int)(32 * px), Color.DarkGray);
  }
  // A set of numbers falls back to the other world's when its pictures are missing.
  Texture2D?[] numbers(Texture2D?[][] sets) => sets[look].All(t => t != null) ? sets[look] : sets[1 - look];
  var (big, small, gray) = (numbers(bigNumbers), numbers(smallNumbers), numbers(grayNumbers));
  // A number whose last digit ends at Doom x `right`, each digit w × h Doom pixels.
  void number(int value, float right, float y, Texture2D?[] digits, float w, float h) {
    string text = Math.Max(0, value).ToString();
    if (digits.Any(t => t == null)) {   // no number pictures at all: plain text
      int size = (int)(h * px);
      hudText(text, (int)(position.X + right * px) - Raylib.MeasureText(text, size), (int)(position.Y + (barTop + y) * px), size);
      return;
    }
    float x = right - text.Length * w;
    foreach (char c in text) {
      var digit = (Texture2D)digits[c - '0'];
      Raylib.DrawTexturePro(digit, new Rectangle(0, 0, digit.Width, digit.Height), at(x, y, w, h), Vector2.Zero, 0, Color.White);
      x += w;
    }
  }
  if (player.CurrentAmmo >= 0) number(player.CurrentAmmo, 44, 3, big, 14, 16);
  number(player.health, 90, 3, big, 14, 16);
  if (big.Length > 10 && big[10] is Texture2D percent) {
    Raylib.DrawTexturePro(percent, new Rectangle(0, 0, percent.Width, percent.Height), at(90, 3, 14, 16), Vector2.Zero, 0, Color.White);
  }
  number(player.ammo[(int)Player.AmmoType.GlowSticks], 221, 3, big, 14, 16);
  for (int i = 0; i < Player.Weapons.Length - 1; i++) {
    number(i + 2, 111 + i % 3 * 12 + 4, 4 + i / 3 * 10, player.hasWeapon[i + 1] ? small : gray, 4, 6);
  }
  Player.AmmoType[] rows = [Player.AmmoType.Candy, Player.AmmoType.Water, Player.AmmoType.Balloons, Player.AmmoType.Bubbles];
  for (int row = 0; row < rows.Length; row++) {
    number(player.ammo[(int)rows[row]], 288, 5 + row * 6, small, 4, 6);
    number(Player.maxAmmo[(int)rows[row]], 314, 5 + row * 6, small, 4, 6);
  }
  // The face, centered in the black box (x 143-177).
  drawFace(new Vector2(position.X + 160 * px, position.Y + (barTop + 16) * px), 9 * px);
}
// The HUD face: a placeholder smiley drawn with circles and lines, until the
// real 2D portrait exists. It frowns as health drops, goes red when hurt, and
// gets X eyes when you die. `center` and `r` (its radius) are in window pixels.
void drawFace(Vector2 center, float r) {
  bool dead = player.health <= 0;
  // Doom-style face from the strips, drawn at its own size (24 or 26 × 30) in
  // the 320 × 200 grid. What it shows, most important first: dead, a flinch
  // after a hit (toward the side it came from, "ouch" for a hit from in
  // front, a big one or one with no source like slime), a grin after a new
  // weapon, "rampage" only after 2 seconds of holding fire, else an idle glance.
  int world = Scene.cute ? 1 : 0;
  int pain = Math.Clamp((player.maxHealth - player.health) * 4 / Math.Max(1, player.maxHealth), 0, 3);
  if (--faceGlanceTimer <= 0) {
    faceGlanceTimer = Random.Shared.Next(35, 71);
    // Mostly straight ahead, sometimes a look to one side.
    faceGlance = Random.Shared.Next(4) switch { 0 => 3, 1 => 5, _ => 0 };
  }
  int frame =
    player.faceHurtTimer > 0 ? (player.faceHurtSide < 0 && !player.faceBigHit ? 6 : player.faceHurtSide > 0 && !player.faceBigHit ? 7 : 2) :
    player.faceGrinTimer > 0 ? 1 :
    player.fireHeld > 70 ? 4 :
    faceGlance;
  if ((dead ? faceDead[world] : faceStrips[world][pain][frame]) is Texture2D strip) {
    float scale = r / 9;   // r is 9 grid pixels, so this is the window's px
    Raylib.DrawTextureEx(strip, center - new Vector2(strip.Width, strip.Height) * scale / 2, 0, scale, Color.White);
    return;
  }
  // The drawn portrait, when its PNGs exist: pick by how hurt you are.
  int tier = Math.Clamp(4 - 5 * player.health / Math.Max(1, player.maxHealth), 0, 4);
  int faceIdx = dead ? 6 : player.hurtTimer > 0 ? 5 : tier;
  if (faceTextures[Scene.cute ? 1 : 0][faceIdx] is Texture2D face) {
    float size = 2 * r * 1.6f;   // a bit bigger than the smiley
    Raylib.DrawTextureEx(face, center - new Vector2(size / 2, size / 2), 0, size / face.Width, Color.White);
    return;
  }
  // Real world: a sickly gray face.
  var skin =
    player.hurtTimer > 0 ? new Color(255, 120, 100, 255) :
    Scene.cute ? new Color(255, 220, 120, 255) : new Color(150, 150, 135, 255);
  Raylib.DrawCircleV(center, r, skin);
  Raylib.DrawCircleLinesV(center, r, Color.Black);
  float t = Math.Max(1, r / 8);   // line thickness
  var leftEye = center + new Vector2(-r * 0.35f, -r * 0.25f);
  var rightEye = center + new Vector2(r * 0.35f, -r * 0.25f);
  if (dead) {
    // X eyes: two short crossed lines each.
    foreach (var eye in new[] { leftEye, rightEye }) {
      var d = new Vector2(r * 0.15f, r * 0.15f);
      var e = new Vector2(r * 0.15f, -r * 0.15f);
      Raylib.DrawLineEx(eye - d, eye + d, t, Color.Black);
      Raylib.DrawLineEx(eye - e, eye + e, t, Color.Black);
    }
  } else {
    Raylib.DrawCircleV(leftEye, r * 0.12f, Color.Black);
    Raylib.DrawCircleV(rightEye, r * 0.12f, Color.Black);
  }
  // Mouth: three points; the middle one moves down for a smile, up for a frown.
  // health share 1 → smile (+0.25), 0 → frown (-0.25).
  float share = (float)player.health / player.maxHealth;
  float curve = (Math.Clamp(share, 0, 1) - 0.5f) * 0.5f * r;
  var mouthLeft = center + new Vector2(-r * 0.45f, r * 0.35f);
  var mouthRight = center + new Vector2(r * 0.45f, r * 0.35f);
  var mouthMid = center + new Vector2(0, r * 0.35f + curve);
  Raylib.DrawLineEx(mouthLeft, mouthMid, t, Color.Black);
  Raylib.DrawLineEx(mouthMid, mouthRight, t, Color.Black);
}
// Outlined text, readable on any background: black ink with a white edge in the
// cute world (like the drawing), white with a black edge in the real one.
// The edge is the same text drawn 8 more times, nudged `edge` pixels every way.
void hudText(string text, int x, int y, int fontSize) {
  var (ink, outline) = Scene.cute ? (Color.Black, Color.White) : (Color.White, Color.Black);
  int edge = Math.Max(1, fontSize / 10);
  for (int dx = -1; dx <= 1; dx++) {
    for (int dy = -1; dy <= 1; dy++) {
      Raylib.DrawText(text, x + dx * edge, y + dy * edge, fontSize, outline);
    }
  }
  Raylib.DrawText(text, x, y, fontSize, ink);
}
// C2 CHANGE: strafeLeft/Right, fire, hug, use, throwBalloon, throwGlow and the mouse
//   fields were added.
// What the player is pressing this frame. The game loop fills it in from the
// keyboard; Player, Scene and Renderers read it. Keeping input in one object
// means the rest of the code never calls Raylib directly — it just asks
// "is input.forward true?"
// C#: a class with only fields is just a bundle of data. `bool` = true/false.
// `public` lets code outside this class read and write the fields.
class InputState {
  public bool forward, back, left, right, up, down,
    zoomIn, zoomOut, strafe, creep, doorsOpen, fullbright, noblock, 
    incResolution, decResolution, incThreads, decThreads, strafeLeft, strafeRight, fire,
    hug, use, throwBalloon, throwGlow;

  // Mouse movement this frame, in pixels (right = +X, down = +Y).
  // C#: `float` is a smaller, less precise `double`; Raylib uses floats.
  public float mouseDx, mouseDy;
}

// Adds a .ToInt() method to every double: `3.7.ToInt()` → 3 (drops the decimals).
// C#: this is an "extension method" — the `this double value` parameter makes it
// callable as if it were built into double. Extension methods must live in a
// static class.
static class DoubleExtensions {
  public static int ToInt(this double value) {
    return double.ConvertToIntegerNative<int>(value);
  }
}
