#!/usr/bin/env python3
"""Generate simple original PNG logos for the UWP package. No external assets."""
import os
import struct
import zlib

ROOT = os.path.join(os.path.dirname(__file__), "..", "Assets")


def chunk(tag, data):
    return struct.pack(">I", len(data)) + tag + data + struct.pack(">I", zlib.crc32(tag + data) & 0xFFFFFFFF)


def write_png(path, w, h, pixel):
    raw = bytearray()
    for y in range(h):
        raw.append(0)
        for x in range(w):
            raw.extend(pixel(x, y, w, h))
    ihdr = struct.pack(">IIBBBBB", w, h, 8, 6, 0, 0, 0)
    data = b"\x89PNG\r\n\x1a\n" + chunk(b"IHDR", ihdr) + chunk(b"IDAT", zlib.compress(bytes(raw), 9)) + chunk(b"IEND", b"")
    with open(path, "wb") as f:
        f.write(data)


def paint(x, y, w, h):
    nx = (x + 0.5) / w
    ny = (y + 0.5) / h
    # pond background
    r, g, b = 12, 42, 40
    # lily pad
    dx, dy = nx - 0.5, ny - 0.58
    if dx * dx * 1.3 + dy * dy < 0.045:
        r, g, b = 92, 168, 86
    # frog
    fx, fy = nx - 0.5, ny - 0.46
    if fx * fx / 0.018 + fy * fy / 0.012 < 1:
        r, g, b = 76, 175, 98
    # eyes
    for ex in (-0.045, 0.045):
        if (nx - 0.5 - ex) ** 2 + (ny - 0.40) ** 2 < 0.0007:
            r, g, b = 244, 240, 210
    # ball
    bx, by = nx - 0.68, ny - 0.62
    if bx * bx + by * by < 0.012:
        r, g, b = 236, 232, 214
    return bytes((r, g, b, 255))


def main():
    os.makedirs(ROOT, exist_ok=True)
    sizes = {
        "StoreLogo.png": (50, 50),
        "Square44x44Logo.png": (44, 44),
        "Square71x71Logo.png": (71, 71),
        "Square150x150Logo.png": (150, 150),
        "Square310x310Logo.png": (310, 310),
        "Wide310x150Logo.png": (310, 150),
        "SplashScreen.png": (620, 300),
    }
    for name, (w, h) in sizes.items():
        write_png(os.path.join(ROOT, name), w, h, paint)
    print("assets written")


if __name__ == "__main__":
    main()
