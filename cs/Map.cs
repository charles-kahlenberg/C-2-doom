// ============================================================================
// Map.cs — MapRenderer: draws the overhead 2D map you see with Tab.
// Draws grid lines every 1024 units, walls (solid = darker, two-sided = lighter),
// flying projectiles as yellow dots, live monsters as red dots, and the player as a white dot with a line
// showing which way they face. It writes colors
// straight into a uint array, the same `pixels` format Program.cs puts on screen.
// MapWorldToCanvasX/Y convert map units to pixel positions. (Screen y grows DOWN,
// map y grows UP, which is why Y is flipped.)
//
// ----------------------------------------------------------------------------
// ORIGIN AND CHANGES
// Started from Map.cs in kfdf/fake-doom (MIT, https://github.com/kfdf/fake-doom).
// Changed for C^2 Doom: projectiles and live monsters are drawn as dots, and
// the dot drawing moved into DrawDot so the player dot uses it too.
// Major changes below are marked "C2 NEW:" (code added for C^2 Doom) or
// "C2 CHANGE:" (original code that was changed). Search for "C2 " to find them.
// ----------------------------------------------------------------------------
// ============================================================================
class MapRenderer {
  Scene scene;
  Player player;
  public uint[] pixels;
  public short canvasWidth, canvasHeight;
  double mapLeft, mapBottom, mapRight, mapTop, mapWidth, mapHeight;
  double viewportX, viewportY, viewportWidth, viewportHeight, scaleX, scaleY;
  public MapRenderer(Scene scene, Player player, short width, short height) {
    this.scene = scene;
    this.player = player;
    canvasWidth = width;
    canvasHeight = height;
    pixels = new uint[canvasWidth * canvasHeight];
    mapLeft = scene.vertexes.MinBy(v => v.x).x;
    mapBottom = scene.vertexes.MinBy(v => v.y).y;
    mapRight =  scene.vertexes.MaxBy(v => v.x).x;
    mapTop = scene.vertexes.MaxBy(v => v.y).y;
    viewportWidth = canvasWidth * 0.95;
    viewportHeight = canvasHeight * 0.95;
    mapWidth = mapRight - mapLeft;
    mapHeight = mapTop - mapBottom;
    if (mapWidth / mapHeight > viewportWidth / viewportHeight) {
      viewportHeight = viewportWidth * mapHeight / mapWidth;
    } else {
      viewportWidth = viewportHeight * mapWidth / mapHeight;
    }
    viewportX = (canvasWidth - viewportWidth) / 2;
    viewportY = (canvasHeight - viewportHeight) / 2;
    scaleX = viewportWidth /  mapWidth;
    scaleY = viewportHeight / mapHeight;
  }  
  double MapWorldToCanvasX(double x) {
    return (x - mapLeft) * scaleX + viewportX;
  }
  double MapWorldToCanvasY(double y) {
    return canvasHeight - ((y - mapBottom) * scaleY + viewportY);
  }
  void DrawLine(double x1, double y1, double x2, double y2, uint color) {
    double steps = Math.Max(Math.Abs(x2 - x1), Math.Abs(y2 - y1));
    double dx = (x2 - x1) / steps;
    double dy = (y2 - y1) / steps;
    for (int i = 0; i < steps; i++) {
      pixels[y1.ToInt() * canvasWidth + x1.ToInt()] = color;
      x1 += dx;
      y1 += dy;
    }
  }
  bool IsWithinBounds(double x, double y, int padding) {
    return padding <= x && x < canvasWidth  - padding &&
           padding <= y && y < canvasHeight - padding;
  }
  // C2 NEW: DrawDot, split out of the original's player-dot code so projectiles and
  //   monsters can use it.
  // A filled square centered on canvas point (x, y), reaching `size` pixels each
  // way. Returns false (and draws nothing) if it would stick off the canvas.
  bool DrawDot(double x, double y, int size, uint color) {
    if (!IsWithinBounds(x, y, size)) return false;
    int pCol = x.ToInt(), pRow = y.ToInt();
    for (int row = pRow - size; row <= pRow + size; row++) {
      for (int col = pCol - size; col <= pCol + size; col++) {
        pixels[row * canvasWidth + col] = color;
      }
    }
    return true;
  }

  public void RenderMap() {
    Array.Clear(pixels);
    int xFrom = Math.Ceiling(mapLeft  / 1024 - 3).ToInt() * 1024;
    int xUpto = Math.Ceiling(mapRight / 1024 + 3).ToInt() * 1024;
    for (int x = xFrom; x < xUpto; x += 1024) {
      int col = MapWorldToCanvasX(x).ToInt();
      if (col < 0 || col >= canvasWidth) continue;
      int step = canvasWidth * 2;
      for (int i = col; i < pixels.Length; i += step) {
        pixels[i] = 0xffaaaaaa;
      }
    }
    int yFrom = Math.Ceiling(mapBottom / 1024 - 3).ToInt() * 1024;
    int yUpto = Math.Ceiling(mapTop    / 1024 + 3).ToInt() * 1024;
    for (int y = yFrom; y < yUpto; y += 1024) {
      int row = MapWorldToCanvasY(y).ToInt();
      if (row < 0 || row >= canvasHeight) continue;
      int idxFrom = row * canvasWidth;
      int idxUpto = idxFrom + canvasWidth;
      for (int i = idxFrom; i < idxUpto; i += 2) {
        pixels[i] = 0xffaaaaaa;
      }
    }
    for (int i = 0; i < scene.linedefs.Length; i++) {
      ref var linedef = ref scene.linedefs[i];
      ref var v1 = ref scene.vertexes[linedef.startVertexIdx];
      ref var v2 = ref scene.vertexes[linedef.endVertexIdx];
      uint color = linedef.backSidedefIdx == -1 ? 0xff8866ff : 0xffaaaaff;
      double x1 = MapWorldToCanvasX(v1.x);
      double y1 = MapWorldToCanvasY(v1.y);
      double x2 = MapWorldToCanvasX(v2.x);
      double y2 = MapWorldToCanvasY(v2.y);
      DrawLine(x1, y1, x2, y2, color);
    }
    int size = Math.Max(1, canvasWidth / 320);
    // C2 NEW: projectile and monster dots.
    // Projectiles: yellow dots, so they stand out from the pinkish walls.
    // Colors here are 0xAABBGGRR, so yellow (red ff, green ff, blue 00) is
    // written 0xff 00 ff ff.
    foreach (var p in scene.projectiles) {
      DrawDot(MapWorldToCanvasX(p.x), MapWorldToCanvasY(p.y), size, 0xff00ffff);
    }
    // Live monsters: red dots (0xff 00 00 ff = red ff, green 00, blue 00).
    foreach (var m in scene.monsters) {
      if (m.Solid) DrawDot(MapWorldToCanvasX(m.X), MapWorldToCanvasY(m.Y), size, 0xff0000ff);
    }
    double px0 = MapWorldToCanvasX(player.x);
    double py0 = MapWorldToCanvasY(player.y);
    // C2 CHANGE: uses DrawDot.
    if (DrawDot(px0, py0, size, 0xffffffff)) {
      double px1 = px0 + 6 * size * player.losDx;
      double py1 = py0 - 6 * size * player.losDy;
      if (IsWithinBounds(px1, py1, 1)) {
        DrawLine(px0, py0, px1, py1, 0xffffffff);
      }
    }
  }
}
