#!/usr/bin/env python3
"""Genereer de Assets-PNG's voor Captain Frogu Autovoetbal.

Alleen Python-stdlib, zodat dit in GitHub Actions kan draaien voordat
MSBuild de Content-items inleest. De PNG's staan bewust niet in de
GitHub-repo (tekst-only push); dit script maakt ze in de cloudbuild.
Zelf getekende kikker + bal, geen copyrighted beeld.
"""

import math
import struct
import zlib
from pathlib import Path

WITH_BALL = True

# Bestandsnaam -> (breedte, hoogte). Exact wat Package.appxmanifest en
# het .csproj verwachten.
ASSETS = {
    "StoreLogo.png": (50, 50),
    "Square44x44Logo.png": (44, 44),
    "Square71x71Logo.png": (71, 71),
    "Square150x150Logo.png": (150, 150),
    "Square310x310Logo.png": (310, 310),
    "Wide310x150Logo.png": (310, 150),
    "SplashScreen.png": (620, 300),
}

BG = (7, 54, 38)          # donkergroen
RIPPLE = (30, 107, 82)    # teal rimpels
FROG = (99, 201, 120)     # kikker-groen
MUZZLE = (185, 231, 176)  # lichtgroene snuit
CHEEK = (244, 154, 193)   # roze wangen
DARK = (7, 39, 29)        # bijna zwart-groen
WHITE = (242, 255, 245)
BALL_DARK = (17, 24, 39)

SS = 2  # supersampling voor zachte randen


class Canvas:
    def __init__(self, width, height, color):
        self.w = width * SS
        self.h = height * SS
        self.px = bytearray(bytes(color) * self.w * self.h)

    def span(self, y, x0, x1, color):
        if y < 0 or y >= self.h:
            return
        x0 = max(0, int(round(x0)))
        x1 = min(self.w - 1, int(round(x1)))
        if x1 < x0:
            return
        start = (y * self.w + x0) * 3
        self.px[start:start + (x1 - x0 + 1) * 3] = bytes(color) * (x1 - x0 + 1)

    def ellipse(self, cx, cy, rx, ry, color):
        cx, cy, rx, ry = cx * SS, cy * SS, rx * SS, ry * SS
        for y in range(int(cy - ry), int(cy + ry) + 1):
            t = (y - cy) / ry
            if abs(t) > 1:
                continue
            dx = rx * math.sqrt(1 - t * t)
            self.span(y, cx - dx, cx + dx, color)

    def ring(self, cx, cy, rx, ry, width, color, inner_color):
        self.ellipse(cx, cy, rx, ry, color)
        self.ellipse(cx, cy, rx - width, ry - width, inner_color)

    def smile(self, cx, cy, rx, ry, width, color):
        # Onderste boog van een ellipsring.
        x0, x1 = int((cx - rx) * SS), int((cx + rx) * SS)
        y0, y1 = int(cy * SS), int((cy + ry) * SS)
        for y in range(y0, y1 + 1):
            for x in range(x0, x1 + 1):
                if x < 0 or y < 0 or x >= self.w or y >= self.h:
                    continue
                nx = (x / SS - cx) / rx
                ny = (y / SS - cy) / ry
                r = math.sqrt(nx * nx + ny * ny)
                if ny > 0.12 and abs(r - 1.0) * ry <= width / 2:
                    i = (y * self.w + x) * 3
                    self.px[i:i + 3] = bytes(color)

    def thick_line(self, x0, y0, x1, y1, width, color):
        pad = width
        min_x = int((min(x0, x1) - pad) * SS)
        max_x = int((max(x0, x1) + pad) * SS)
        min_y = int((min(y0, y1) - pad) * SS)
        max_y = int((max(y0, y1) + pad) * SS)
        dx, dy = x1 - x0, y1 - y0
        length_sq = dx * dx + dy * dy
        for y in range(min_y, max_y + 1):
            for x in range(min_x, max_x + 1):
                if x < 0 or y < 0 or x >= self.w or y >= self.h:
                    continue
                px, py = x / SS, y / SS
                t = 0.0 if length_sq == 0 else max(
                    0.0, min(1.0, ((px - x0) * dx + (py - y0) * dy) / length_sq))
                dist = math.hypot(px - (x0 + t * dx), py - (y0 + t * dy))
                if dist <= width / 2:
                    i = (y * self.w + x) * 3
                    self.px[i:i + 3] = bytes(color)

    def polygon(self, points, color):
        min_y = int(min(p[1] for p in points) * SS)
        max_y = int(max(p[1] for p in points) * SS)
        for y in range(min_y, max_y + 1):
            py = y / SS
            nodes = []
            for i in range(len(points)):
                x0, y0 = points[i]
                x1, y1 = points[(i + 1) % len(points)]
                if (y0 <= py < y1) or (y1 <= py < y0):
                    nodes.append(x0 + (py - y0) / (y1 - y0) * (x1 - x0))
            nodes.sort()
            for i in range(0, len(nodes) - 1, 2):
                self.span(y, nodes[i] * SS, nodes[i + 1] * SS, color)

    def downsampled_rows(self):
        width, height = self.w // SS, self.h // SS
        rows = []
        for y in range(height):
            row = bytearray()
            for x in range(width):
                r = g = b = 0
                for dy in range(SS):
                    base = ((y * SS + dy) * self.w + x * SS) * 3
                    for dx in range(SS):
                        i = base + dx * 3
                        r += self.px[i]
                        g += self.px[i + 1]
                        b += self.px[i + 2]
                n = SS * SS
                row += bytes((r // n, g // n, b // n))
            rows.append(bytes(row))
        return rows


def draw_frog(c, cx, cy, s):
    """Kikkerkop rond (cx, cy); s is de schaal (ongeveer de beeldhoogte)."""
    for rx, ry in ((0.50, 0.36), (0.42, 0.29), (0.34, 0.23)):
        c.ring(cx, cy + 0.02 * s, rx * s, ry * s, 0.018 * s, RIPPLE, BG)
    # Oogsteeltjes, daarna de kop eroverheen
    for side in (-1, 1):
        c.ellipse(cx + side * 0.17 * s, cy - 0.24 * s, 0.115 * s, 0.115 * s, FROG)
    c.ellipse(cx, cy, 0.34 * s, 0.30 * s, FROG)
    c.ellipse(cx, cy + 0.16 * s, 0.23 * s, 0.17 * s, MUZZLE)
    for side in (-1, 1):
        c.ellipse(cx + side * 0.24 * s, cy + 0.15 * s, 0.055 * s, 0.038 * s, CHEEK)
    c.smile(cx, cy + 0.10 * s, 0.14 * s, 0.11 * s, 0.020 * s, DARK)
    for side in (-1, 1):
        c.ellipse(cx + side * 0.045 * s, cy - 0.02 * s, 0.012 * s, 0.012 * s, DARK)
    # Ogen: wit met pupil
    for side in (-1, 1):
        ex, ey = cx + side * 0.17 * s, cy - 0.25 * s
        c.ellipse(ex, ey, 0.082 * s, 0.082 * s, WHITE)
        c.ellipse(ex + 0.018 * s, ey + 0.022 * s, 0.042 * s, 0.042 * s, DARK)
        c.ellipse(ex + 0.034 * s, ey + 0.006 * s, 0.014 * s, 0.014 * s, WHITE)


def draw_ball(c, cx, cy, r):
    c.ellipse(cx, cy, r, r, BALL_DARK)
    c.ellipse(cx, cy, r * 0.94, r * 0.94, WHITE)
    pentagon = []
    for i in range(5):
        angle = math.radians(i * 72)
        pentagon.append((cx + math.cos(angle) * r * 0.38,
                         cy + math.sin(angle) * r * 0.38))
    for (x, y) in pentagon:
        angle = math.atan2(y - cy, x - cx)
        c.thick_line(x, y, cx + math.cos(angle) * r * 0.94,
                     cy + math.sin(angle) * r * 0.94, r * 0.07, BALL_DARK)
    c.polygon(pentagon, BALL_DARK)


def render(width, height):
    c = Canvas(width, height, BG)
    wide = width > height * 1.5
    s = min(width, height)
    if wide and WITH_BALL:
        frog_cx = width * 0.40
    else:
        frog_cx = width * 0.50
    draw_frog(c, frog_cx, height * 0.52, s)
    if WITH_BALL:
        if not wide:
            draw_ball(c, width * 0.80, height * 0.80, s * 0.20)
        elif width >= 600:
            draw_ball(c, width * 0.90, height * 0.76, height * 0.185)
        else:
            draw_ball(c, width * 0.885, height * 0.72, height * 0.25)
    return c.downsampled_rows()


def write_png(path, width, height, rows):
    def chunk(tag, data):
        return (struct.pack(">I", len(data)) + tag + data
                + struct.pack(">I", zlib.crc32(tag + data) & 0xFFFFFFFF))

    raw = b"".join(b"\x00" + row for row in rows)
    png = (b"\x89PNG\r\n\x1a\n"
           + chunk(b"IHDR", struct.pack(">IIBBBBB", width, height, 8, 2, 0, 0, 0))
           + chunk(b"IDAT", zlib.compress(raw, 9))
           + chunk(b"IEND", b""))
    path.write_bytes(png)


def main():
    project_root = Path(__file__).resolve().parent.parent
    assets_dir = project_root / "Assets"
    assets_dir.mkdir(exist_ok=True)
    for name, (width, height) in sorted(ASSETS.items()):
        write_png(assets_dir / name, width, height, render(width, height))
        print("gemaakt: Assets/%s (%dx%d)" % (name, width, height))


if __name__ == "__main__":
    main()
