"""
Generates AppIcon.ico for Lueftungstool.Wpf.
Design: Bold white "V" on #1A3A6B (primary blue) background.
Sizes: 256, 48, 32, 16 — PNG-embedded ICO (Windows Vista+).
"""
import struct
import zlib
import math
import os

BG = (0x1A, 0x3A, 0x6B, 255)
FG = (255, 255, 255, 255)


def dist_to_segment(px, py, x1, y1, x2, y2):
    dx, dy = x2 - x1, y2 - y1
    if dx == 0 and dy == 0:
        return math.sqrt((px - x1) ** 2 + (py - y1) ** 2)
    t = ((px - x1) * dx + (py - y1) * dy) / (dx * dx + dy * dy)
    t = max(0.0, min(1.0, t))
    nx, ny = x1 + t * dx, y1 + t * dy
    return math.sqrt((px - nx) ** 2 + (py - ny) ** 2)


def render_v_icon(size):
    pad = size * 0.12
    top = pad
    bottom = size - pad * 0.9
    left = pad
    right = size - pad
    cx = size / 2.0
    stroke = max(2.0, size * 0.145)

    pixels = []
    for y in range(size):
        row = []
        for x in range(size):
            d1 = dist_to_segment(x + 0.5, y + 0.5, left, top, cx, bottom)
            d2 = dist_to_segment(x + 0.5, y + 0.5, right, top, cx, bottom)
            d = min(d1, d2)
            half = stroke / 2.0
            if d <= half:
                row.append(FG)
            elif d <= half + 1.5:
                # simple anti-alias blend
                t = (d - half) / 1.5
                r = int(FG[0] * (1 - t) + BG[0] * t)
                g = int(FG[1] * (1 - t) + BG[1] * t)
                b = int(FG[2] * (1 - t) + BG[2] * t)
                row.append((r, g, b, 255))
            else:
                row.append(BG)
        pixels.append(row)
    return pixels


def make_png(width, height, pixels):
    def chunk(tag, data):
        content = tag + data
        crc = zlib.crc32(content) & 0xFFFFFFFF
        return struct.pack('>I', len(data)) + content + struct.pack('>I', crc)

    ihdr = struct.pack('>IIBBBBB', width, height, 8, 6, 0, 0, 0)

    raw = b''
    for row in pixels:
        raw += b'\x00'  # filter type: None
        for r, g, b, a in row:
            raw += bytes([r, g, b, a])

    idat = zlib.compress(raw, 9)

    sig = b'\x89PNG\r\n\x1a\n'
    return sig + chunk(b'IHDR', ihdr) + chunk(b'IDAT', idat) + chunk(b'IEND', b'')


sizes = [256, 48, 32, 16]
png_chunks = []

for s in sizes:
    pixels = render_v_icon(s)
    data = make_png(s, s, pixels)
    png_chunks.append(data)
    print(f"  Rendered {s}x{s}  ({len(data):,} bytes)")

# Assemble ICO
num = len(sizes)
data_offset = 6 + 16 * num
ico = bytearray()

# ICO header: reserved=0, type=1 (icon), count
ico += struct.pack('<HHH', 0, 1, num)

# Directory entries
offset = data_offset
for i, s in enumerate(sizes):
    w = 0 if s >= 256 else s  # 0 means 256 in ICO spec
    h = 0 if s >= 256 else s
    ico += struct.pack('<BBBBHHII', w, h, 0, 0, 1, 32,
                       len(png_chunks[i]), offset)
    offset += len(png_chunks[i])

# Image data
for data in png_chunks:
    ico += data

out = os.path.normpath(os.path.join(
    os.path.dirname(os.path.abspath(__file__)),
    '../../Lueftungstool/Lueftungstool.Wpf/Assets/Icons/AppIcon.ico'
))
os.makedirs(os.path.dirname(out), exist_ok=True)
with open(out, 'wb') as f:
    f.write(ico)

print(f"\nWrote: {out}")
print(f"Total:  {len(ico):,} bytes")
