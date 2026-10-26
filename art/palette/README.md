# Doom palette

These are the 256 colors of Doom's palette (PLAYPAL), exported from `doom1.wad`.

| File | Use it for |
|---|---|
| `doom-palette.gpl` | Loading as a palette in Krita, GIMP, Aseprite or Inkscape |
| `doom-palette-swatches.png` | Picking colors with an eyedropper (16×16 grid) |
| `doom-palette-256x1.png` | The Unity shader below |
| `DoomPalette.shader` | Forcing everything Unity draws onto the palette |

## Painting textures and sprites

Paint with the `.gpl` palette loaded and anti-aliasing turned off. In Blender, set image texture nodes
to **Closest** interpolation so the palette colors don't get blended together.

## Unity (URP)

Lights, shading and fog in Unity create in-between colors, so palette-only textures aren't enough
by themselves. The shader fixes this by snapping every pixel on screen to the nearest palette color,
which is close to how Doom does lighting.

1. Import `doom-palette-256x1.png` with: Texture Type **Default**, Filter Mode **Point**,
   Compression **None**, Generate Mip Maps **off**, sRGB **on**.
2. Make a material from the `Custom/DoomPalette` shader and set its Palette to that texture.
3. In your URP Renderer asset, click **Add Renderer Feature → Full Screen Pass Renderer Feature**.
   Assign the material, set Injection Point to **After Rendering Post Processing**, and turn on
   **Fetch Color Buffer** (called Requirements → Color in older versions).
4. Optional, for the chunky Doom look: render the camera into a 320×200 Render Texture with Point
   filtering and show that texture full screen.

Import every texture with Filter Mode **Point** and Compression **None**.

## Using a different palette later

All of this works with any 256 colors. If Doom's palette turns out too brown for pastels, swap the
three palette files and the game re-colors itself. The C# engine reads the same colors from a
custom PLAYPAL lump.
