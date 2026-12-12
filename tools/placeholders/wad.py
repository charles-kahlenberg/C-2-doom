"""Tiny WAD reader/writer for the placeholder generator.

Reads lumps and the palette from doom1.wad, encodes images into Doom's
picture format (sprites, wall patches) and flat format, and writes a PWAD
with the S_START/S_END, P_START/P_END and F_START/F_END markers that
cs/Wad/Reader.cs looks for.
"""
import struct
from PIL import Image


class Wad:
    def __init__(self, path):
        self.data = open(path, "rb").read()
        n, off = struct.unpack_from("<ii", self.data, 4)
        self.entries = []
        for i in range(n):
            o, size, name = struct.unpack_from("<ii8s", self.data, off + 16 * i)
            self.entries.append((name.rstrip(b"\0").decode("ascii").upper(), o, size))

    def lump(self, name):
        for n, o, s in self.entries:
            if n == name:
                return self.data[o:o + s]
        return None

    def palette(self):
        raw = self.lump("PLAYPAL")[:768]
        return [tuple(raw[i:i + 3]) for i in range(0, 768, 3)]


def decode_picture(raw, pal):
    w, h, lo, to = struct.unpack_from("<hhhh", raw, 0)
    img = Image.new("RGBA", (w, h), (0, 0, 0, 0))
    px = img.load()
    for x in range(w):
        (co,) = struct.unpack_from("<i", raw, 8 + 4 * x)
        while raw[co] != 0xFF:
            top, length = raw[co], raw[co + 1]
            for i in range(length):
                px[x, top + i] = pal[raw[co + 3 + i]] + (255,)
            co += length + 4
    return img, lo, to


class Quantizer:
    """Snaps colors to the nearest Doom palette entry (no dithering, so the
    kid's-drawing outlines stay crisp)."""

    def __init__(self, pal, avoid=(247,)):
        # 247 is skipped: some tools treat it as see-through in flats/patches.
        self.pal = pal
        self.ok = [i for i in range(256) if i not in avoid]
        self.cache = {}

    def index(self, rgb):
        c = self.cache.get(rgb)
        if c is None:
            r, g, b = rgb
            best, bd = 0, 1 << 30
            for i in self.ok:
                pr, pg, pb = self.pal[i]
                # weighted distance, closer to how eyes judge color
                d = 2 * (r - pr) ** 2 + 4 * (g - pg) ** 2 + 3 * (b - pb) ** 2
                if d < bd:
                    best, bd = i, d
            self.cache[rgb] = c = best
        return c

    def snap_image(self, img):
        """Returns an RGBA copy with every opaque pixel moved onto the palette
        and alpha made all-or-nothing."""
        img = img.convert("RGBA")
        out = Image.new("RGBA", img.size, (0, 0, 0, 0))
        src, dst = img.load(), out.load()
        for y in range(img.height):
            for x in range(img.width):
                r, g, b, a = src[x, y]
                if a >= 128:
                    dst[x, y] = self.pal[self.index((r, g, b))] + (255,)
        return out


def encode_picture(img, q, left=None, top=None):
    """Doom picture format: header, one offset per column, then each column as
    runs ("posts") of opaque pixels."""
    img = img.convert("RGBA")
    w, h = img.size
    assert h <= 254, "posts can't start past row 254 in this simple encoder"
    px = img.load()
    if left is None:
        left = w // 2
    if top is None:
        top = h - 4
    cols = []
    for x in range(w):
        col = bytearray()
        y = 0
        while y < h:
            if px[x, y][3] < 128:
                y += 1
                continue
            start = y
            run = []
            while y < h and px[x, y][3] >= 128 and len(run) < 128:
                run.append(q.index(px[x, y][:3]))
                y += 1
            col += bytes([start, len(run), run[0]]) + bytes(run) + bytes([run[-1]])
        col += b"\xff"
        cols.append(bytes(col))
    header = struct.pack("<hhhh", w, h, left, top)
    offset = 8 + 4 * w
    table = b""
    for c in cols:
        table += struct.pack("<i", offset)
        offset += len(c)
    return header + table + b"".join(cols)


def encode_flat(img, q):
    img = img.convert("RGB")
    assert img.size == (64, 64), "flats must be exactly 64x64"
    px = img.load()
    return bytes(q.index(px[x, y]) for y in range(64) for x in range(64))


def encode_sound(samples_u8, rate=11025):
    """Doom sound lump: format 3, rate, sample count, then 8-bit unsigned samples."""
    return struct.pack("<HHi", 3, rate, len(samples_u8)) + bytes(samples_u8)


def texture_lumps(textures):
    """textures: list of (name, width, height, [(patchname, x, y), ...]).
    Returns (PNAMES, TEXTURE1) for just these textures; Reader.cs falls back to
    doom1.wad for every texture not listed here."""
    pnames = []
    for _, _, _, patches in textures:
        for p, _, _ in patches:
            if p not in pnames:
                pnames.append(p)
    pn = struct.pack("<i", len(pnames)) + b"".join(
        p.encode("ascii").ljust(8, b"\0") for p in pnames)
    body = []
    for name, w, h, patches in textures:
        t = name.encode("ascii").ljust(8, b"\0") + struct.pack("<ihhih", 0, w, h, 0, len(patches))
        for p, x, y in patches:
            t += struct.pack("<hhhhh", x, y, pnames.index(p), 1, 0)
        body.append(t)
    offset = 4 + 4 * len(body)
    table = b""
    for b in body:
        table += struct.pack("<i", offset)
        offset += len(b)
    return pn, struct.pack("<i", len(body)) + table + b"".join(body)


def write_wad(path, lumps):
    """lumps: list of (name, bytes). Marker lumps are just empty entries."""
    data = b""
    directory = b""
    offset = 12
    for name, content in lumps:
        directory += struct.pack("<ii8s", offset, len(content), name.encode("ascii"))
        data += content
        offset += len(content)
    with open(path, "wb") as f:
        f.write(b"PWAD" + struct.pack("<ii", len(lumps), offset) + data + directory)
