// ============================================================================
// TitleScreen.cs — the menu the game opens on, laid out like Doom's.
//
// The picture is art/title/title_cute.png (made by tools/draw_title.py, and
// fine to repaint). The menu sits on its left: START GAME, SETTINGS, CREDITS.
// Up/Down (or W/S) and Enter, or point and click with the mouse.
//
// After a minute on the title, reality slips through, like it does in the
// game: the picture flickers over to art/title/title_real.png and stays, and
// BackgroundMusic plays "No Return to Light" instead of the cute songs.
//
// All positions are in Doom pixels (the 320 × 200 screen); Program.cs passes
// where the screen starts in the window and `px`, window pixels per Doom pixel.
//
// ----------------------------------------------------------------------------
// NEW FILE for C^2 Doom: not part of kfdf/fake-doom (MIT, https://github.com/kfdf/fake-doom).
// ----------------------------------------------------------------------------
// ============================================================================
using System.IO;
using System.Numerics;
using Raylib_cs;

static class TitleScreen {
  public const int RealAfter = 60 * 35;   // frames on the title before the real picture
  const int FlickerFrames = 14;            // how long the switch flickers

  enum Page { Main, Settings, Credits }
  static Page page = Page.Main;
  static int selected;                     // highlighted row on this page
  static int frames;                       // frames spent on the title so far
  static int flicker;                      // frames left of the switch's flicker
  public static bool real;                 // the real picture is showing
  public static bool quit;                 // Esc on the main page: close the game

  static Texture2D? cutePicture, realPicture;
  static string[] credits = [];

  static readonly string[] MainItems = ["START GAME", "SETTINGS", "CREDITS"];
  static readonly string[] SettingItems = ["MUSIC", "SOUND", "MOUSE", "BACK"];
  const int MenuX = 24, MainY = 134, MainStep = 18, MainSize = 12;
  const int SettingsY = 124, SettingsStep = 16, SettingsSize = 10, ValueX = 72;

  public static void Init(Func<string, string> findArt, Func<string, Texture2D> load) {
    cutePicture = findArt("title/title_cute.png") is string c ? load(c) : null;
    realPicture = findArt("title/title_real.png") is string r ? load(r) : null;
    // The credits are plain text so names can be added without touching code.
    if (findArt("title/credits.txt") is string path) credits = File.ReadAllLines(path);
  }

  public static void Unload() {
    if (cutePicture is Texture2D c) Raylib.UnloadTexture(c);
    if (realPicture is Texture2D r) Raylib.UnloadTexture(r);
  }

  static string[] Items => page == Page.Main ? MainItems : SettingItems;

  // Where row i is drawn: its left edge, top and font size.
  static (int x, int y, int size) Row(int i) => page == Page.Main
    ? (MenuX, MainY + i * MainStep, MainSize)
    : (MenuX, SettingsY + i * SettingsStep, SettingsSize);

  // One frame of the menu. Returns true when START GAME is picked.
  public static bool Update(Vector2 position, float px) {
    frames++;
    if (!real && frames >= RealAfter) { real = true; flicker = FlickerFrames; }
    if (flicker > 0) flicker--;

    var mouse = (Raylib.GetMousePosition() - position) / px;
    bool mouseMoved = Raylib.GetMouseDelta() != Vector2.Zero;
    bool click = Raylib.IsMouseButtonPressed(MouseButton.Left);
    bool rightClick = Raylib.IsMouseButtonPressed(MouseButton.Right);
    bool up = Raylib.IsKeyPressed(KeyboardKey.Up) || Raylib.IsKeyPressed(KeyboardKey.W);
    bool down = Raylib.IsKeyPressed(KeyboardKey.Down) || Raylib.IsKeyPressed(KeyboardKey.S);
    bool left = Raylib.IsKeyPressed(KeyboardKey.Left) || Raylib.IsKeyPressed(KeyboardKey.A);
    bool right = Raylib.IsKeyPressed(KeyboardKey.Right) || Raylib.IsKeyPressed(KeyboardKey.D);
    bool enter = Raylib.IsKeyPressed(KeyboardKey.Enter) || Raylib.IsKeyPressed(KeyboardKey.KpEnter)
      || Raylib.IsKeyPressed(KeyboardKey.Space) || Raylib.IsKeyPressed(KeyboardKey.E);
    bool back = Raylib.IsKeyPressed(KeyboardKey.Escape) || Raylib.IsKeyPressed(KeyboardKey.Backspace);

    if (page == Page.Credits) {
      if (back || enter || click || rightClick) { page = Page.Main; selected = 2; Sounds.Play("DSSWTCHX"); }
      return false;
    }

    // The row under the mouse, if any (rows are 100 Doom pixels wide).
    int hover = -1;
    for (int i = 0; i < Items.Length; i++) {
      var (x, y, size) = Row(i);
      if (mouse.X >= x - 4 && mouse.X < x + 100 && mouse.Y >= y - 3 && mouse.Y < y + size + 3) hover = i;
    }
    int n = Items.Length;
    if (mouseMoved && hover >= 0 && hover != selected) { selected = hover; Sounds.Play("DSPSTOP"); }
    if (up) { selected = (selected + n - 1) % n; Sounds.Play("DSPSTOP"); }
    if (down) { selected = (selected + 1) % n; Sounds.Play("DSPSTOP"); }
    bool pick = enter || (click || rightClick) && hover >= 0;
    if ((click || rightClick) && hover >= 0) selected = hover;

    if (page == Page.Main) {
      if (back) { quit = true; return false; }
      if (!pick) return false;
      Sounds.Play("DSPISTOL");
      switch (selected) {
        case 0: return true;
        case 1: page = Page.Settings; selected = 0; break;
        case 2: page = Page.Credits; break;
      }
      return false;
    }

    // Settings: Left/Right change a value, Enter or a click on it raises it
    // (wrapping back round), a right click or a click left of the number lowers it.
    if (back || pick && selected == 3) {
      GameSettings.Save();
      page = Page.Main;
      selected = 1;
      Sounds.Play("DSSWTCHX");
      return false;
    }
    int change = left ? -1 : right ? 1 : 0;
    if (pick && selected < 3) {
      change = rightClick || click && mouse.X < ValueX + 14 ? -1 : 1;
      if (enter) change = 1;
    }
    if (change != 0 && selected < 3) {
      ref int value = ref selected == 0 ? ref GameSettings.music : ref selected == 1 ? ref GameSettings.sound : ref GameSettings.mouse;
      int low = selected == 2 ? 1 : 0;   // a mouse speed of 0 would stop you turning
      value += change;
      if (value > GameSettings.Max) value = enter ? low : GameSettings.Max;
      if (value < low) value = low;
      Sounds.Play("DSPISTOL");   // so a new sound volume can be heard straight away
    }
    return false;
  }

  public static void Draw(Vector2 position, float px, Texture2D? cursor) {
    // While it flickers, the two pictures swap every two frames.
    bool showReal = flicker > 0 ? flicker / 2 % 2 == 0 : real;
    Raylib.ClearBackground(Color.Black);
    if ((showReal ? realPicture ?? cutePicture : cutePicture) is Texture2D picture) {
      Raylib.DrawTextureEx(picture, position, 0, px * 320 / picture.Width, Color.White);
    }
    if (flicker > 0) {
      Raylib.DrawRectangle((int)position.X, (int)position.Y, (int)(320 * px), (int)(200 * px),
        new Color(255, 255, 255, flicker * 14));
    }
    var (ink, outline) = showReal ? (Color.White, Color.Black) : (Color.Black, Color.White);
    var pick = showReal ? new Color(230, 40, 30, 255) : new Color(210, 30, 40, 255);
    var panel = showReal ? new Color(0, 0, 0, 150) : new Color(247, 243, 231, 200);

    void text(string s, float x, float y, int size, Color color) {
      int fs = (int)(size * px), edge = Math.Max(1, fs / 10);
      int wx = (int)(position.X + x * px), wy = (int)(position.Y + y * px);
      for (int dx = -1; dx <= 1; dx++)
        for (int dy = -1; dy <= 1; dy++)
          Raylib.DrawText(s, wx + dx * edge, wy + dy * edge, fs, outline);
      Raylib.DrawText(s, wx, wy, fs, color);
    }
    void box(float x0, float y0, float x1, float y1) =>
      Raylib.DrawRectangle((int)(position.X + x0 * px), (int)(position.Y + y0 * px),
        (int)((x1 - x0) * px), (int)((y1 - y0) * px), panel);

    if (page == Page.Credits) {
      float bottom = 48 + credits.Length * 13 + 20;
      box(20, 40, 300, bottom + 4);
      float y = 48;
      foreach (string line in credits) {
        int size = y == 48 ? 12 : 8;
        float w = Raylib.MeasureText(line, (int)(size * px)) / px;
        text(line, 160 - w / 2, y, size, y == 48 ? pick : ink);
        y += size + 5;
      }
      string hint = "press Esc or click to go back";
      text(hint, 160 - Raylib.MeasureText(hint, (int)(7 * px)) / px / 2, bottom - 8, 7, ink);
      return;
    }

    var (_, firstY, _) = Row(0);
    var (_, lastY, lastSize) = Row(Items.Length - 1);
    box(4, firstY - 8, page == Page.Main ? 110 : 128, lastY + lastSize + 8);
    for (int i = 0; i < Items.Length; i++) {
      var (x, y, size) = Row(i);
      text(Items[i], x, y, size, i == selected ? pick : ink);
      if (page == Page.Settings && i < 3) {
        int value = i == 0 ? GameSettings.music : i == 1 ? GameSettings.sound : GameSettings.mouse;
        text($"< {value} >", ValueX, y, size, i == selected ? pick : ink);
      }
    }
    // The kid's face points at the highlighted row, like Doom's skull.
    if (cursor is Texture2D face) {
      var (x, y, size) = Row(selected);
      float h = size + 2, scale = h * px / face.Height;
      Raylib.DrawTextureEx(face, new Vector2(position.X + (x - 4) * px - face.Width * scale, position.Y + (y - 1) * px), 0, scale, Color.White);
    }
  }
}
