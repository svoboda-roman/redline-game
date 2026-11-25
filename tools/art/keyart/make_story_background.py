"""Story-level backdrop concept (everything except Bill's arena), in the boss arena's mood: a moonless gothic night.
Far cathedral spires and a broken aqueduct in layered violet fog, a few warm candle-lit windows, dead trees and
crumbling pillars hung with vines, drifting ash. Horizontally seamless (the right edge continues into the left), so the
game can scroll it with parallax along the whole map.

Painted at 768 x 216 in the key art's palette, scaled with nearest neighbour (SCALE, default 5 -> 3840 x 1080).
Run with Blender's bundled Python (PIL + numpy):  python make_story_background.py <out.png> [seed]
"""
import os
import sys
import numpy as np
from PIL import Image

out = sys.argv[1]
seed = int(sys.argv[2]) if len(sys.argv) > 2 else 5
W, H = 768, 216
S = int(os.environ.get("SCALE", "5"))
rng = np.random.default_rng(seed)
BAYER = np.array([[0, 8, 2, 10], [12, 4, 14, 6], [3, 11, 1, 9], [15, 7, 13, 5]], np.float32) / 16.0
yy, xx = np.mgrid[0:H, 0:W]
dither = BAYER[yy % 4, xx % 4]
C = lambda *c: np.array(c, np.float32)

PALETTE = np.array([
    (8, 9, 14), (14, 16, 24), (22, 25, 36), (32, 36, 50), (44, 50, 68), (60, 67, 88), (80, 88, 110),
    (104, 112, 134), (132, 140, 160), (164, 170, 188), (198, 204, 216), (232, 234, 240),
    (40, 10, 16), (70, 16, 24), (108, 24, 32), (148, 34, 40), (190, 60, 62), (222, 110, 106), (240, 170, 160),
    (58, 44, 62), (86, 62, 82), (122, 88, 108),
    (36, 54, 48), (64, 90, 76), (96, 72, 72),
    (120, 70, 40), (200, 140, 70),   # candle light
], np.float32)

img = np.zeros((H, W, 3), np.float32)
soft = np.ones((H, W), bool)


def noise1(cells, s):
    """Smooth 1D noise over the width, periodic (value at x = W equals x = 0)."""
    g = np.random.default_rng(s).random(cells)
    x = np.arange(W) / W * cells
    i = x.astype(int)
    f = x - i
    f = f * f * (3 - 2 * f)
    return g[i % cells] * (1 - f) + g[(i + 1) % cells] * f


def noise2(cell, s):
    """Smooth 2D noise, periodic in x."""
    gw, gh = W // cell, H // cell + 2
    g = np.random.default_rng(s).random((gh, gw)).astype(np.float32)
    g3 = np.concatenate([g, g, g], axis=1)
    im = Image.fromarray((g3 * 255).astype(np.uint8)).resize((W * 3, (gh) * cell), Image.BICUBIC)
    a = np.asarray(im, np.float32)[:H, W:2 * W] / 255.0
    return a


def paint(mask, color, hard=True):
    img[mask] = color
    if hard:
        soft[mask] = False


def blend(amount, color):
    a = np.clip(amount, 0, 1)[..., None]
    img[:] = img * (1 - a) + C(*color) * a


def wrapped(fn):
    """A mask drawn at x, x - W and x + W (seamless edges)."""
    m = np.zeros((H, W), bool)
    for off in (-W, 0, W):
        m |= fn(xx - off)
    return m


# ---------------------------------------------------------------- sky
t = yy / H
img[:] = C(9, 10, 16) * (1 - t[..., None]) + C(30, 26, 42) * t[..., None]
for _ in range(220):
    x, y = rng.integers(0, W), rng.integers(0, 110)
    img[y, x] = PALETTE[rng.choice([7, 8, 9, 10])]
    soft[y, x] = False
# faint violet glow low on the horizon
blend(np.clip((yy - 70) / 120, 0, 1) * 0.5 * (0.6 + noise1(6, 2)[None, :] * 0.6), (86, 62, 82))


# ---------------------------------------------------------------- far cathedral spires (two clusters + scattered)
def spire(x, w, base, h, roof, col, windows, layer_soft):
    def m(X):
        body = (X >= x) & (X < x + w) & (yy >= base - h) & (yy < base + 60)
        top = base - h
        cx = x + w / 2
        r = (yy >= top - roof) & (yy < top) & (np.abs(X - cx) < (yy - (top - roof)) / roof * (w / 2 + 1))
        needle = (np.abs(X - cx) < 0.6) & (yy >= top - roof - 8) & (yy < top - roof)
        return body | r | needle
    mask = wrapped(m)
    paint(mask, C(*col), hard=not layer_soft)
    for wy in windows:   # lit windows: tall slits
        def wm(X):
            return (np.abs(X - (x + w / 2)) < 1) & (yy >= base - h + wy) & (yy < base - h + wy + 5)
        paint(wrapped(wm), PALETTE[26] if rng.random() < 0.5 else PALETTE[25])


r = np.random.default_rng(seed + 10)
for cluster_x in (120, 470):
    for k in range(7):
        w = int(r.integers(8, 18))
        x = cluster_x + int(r.normal(0, 30))
        h = int(r.integers(40, 95)) if k < 3 else int(r.integers(20, 55))
        spire(x, w, 150, h, int(r.integers(10, 26)), (40, 36, 54), [int(r.integers(6, 20))] if r.random() < 0.5 else [], True)
for _ in range(10):
    x = int(r.integers(0, W))
    spire(x, int(r.integers(6, 12)), 150, int(r.integers(15, 40)), int(r.integers(6, 14)), (36, 34, 50), [], True)
blend(np.clip((yy - 80) / 90, 0, 1) * 0.4 * np.clip(noise2(24, 7) * 1.6 - 0.25, 0, 1), (86, 62, 82))

# ---------------------------------------------------------------- broken aqueduct (mid layer)
AQ_TOP, AQ_BASE = 112, 175
def aqueduct(X):
    period = 32
    ph = np.mod(X, period)
    deck = (yy >= AQ_TOP) & (yy < AQ_TOP + 9)
    pier = (ph < 7) & (yy >= AQ_TOP)
    arch_c = period / 2 + 3.5
    arch = (yy >= AQ_TOP + 9) & (np.hypot(ph - arch_c, (yy - (AQ_TOP + 22)) * 1.0) > 12.5) & (yy < AQ_TOP + 22)
    return (deck | pier | arch) & (yy < AQ_BASE)
aq = aqueduct(xx)
broken = noise1(9, 31)[None, :] > 0.62                      # collapsed spans
gaps = (noise1(23, 32)[None, :] > 0.55) & (yy < AQ_TOP + 9 + (noise1(40, 33)[None, :] * 14).astype(int))
aq &= ~(broken & (yy < AQ_TOP + 30 + (noise1(30, 34)[None, :] * 20)))
aq &= ~gaps
brick = ((yy % 4) == 0) | (((xx + ((yy // 4) % 2) * 4) % 8) == 0)
paint(aq, C(30, 32, 46))
paint(aq & brick, C(20, 22, 32))
blend(np.clip((yy - 120) / 60, 0, 1) * 0.35 * np.clip(noise2(16, 9) * 1.6 - 0.3, 0, 1), (58, 44, 62))

# ---------------------------------------------------------------- near layer: dead trees and ruined pillars
NEAR_BASE = 200


def tree(x0, height, s):
    tr = np.random.default_rng(s)
    pts = []

    def branch(x, y, ang, length, thick, depth):
        for i in range(int(length)):
            x += np.cos(ang)
            y -= np.sin(ang)
            ang += tr.normal(0, 0.08)
            for dx in range(-int(thick), int(thick) + 1):
                pts.append((int(round(x + dx)) % W, int(round(y))))
        if depth > 0:
            for _ in range(tr.integers(2, 4)):
                branch(x, y, ang + tr.normal(0, 0.7), length * tr.uniform(0.45, 0.7), max(0, thick - 1), depth - 1)

    branch(x0, NEAR_BASE, np.pi / 2 + tr.normal(0, 0.1), height, 2, 4)
    for x, y in pts:
        if 0 <= y < H:
            img[y, x] = PALETTE[1]
            soft[y, x] = False


def pillar(x, w, top):
    def m(X):
        col = (X >= x) & (X < x + w) & (yy >= top) & (yy < H)
        cap = (X >= x - 2) & (X < x + w + 2) & (yy >= top) & (yy < top + 3)
        return col | cap
    mask = wrapped(m)
    flute = wrapped(lambda X: ((X - x) % 4 == 1) & (X >= x) & (X < x + w))
    paint(mask, C(22, 25, 36))
    paint(mask & flute, C(14, 16, 24))
    paint(mask & wrapped(lambda X: X == x + w - 1), C(44, 50, 68))      # faint rim
    for _ in range(1):   # a vine down the pillar
        vx = x + int(rng.integers(0, w))
        vy = top + 2
        for y in range(vy, min(H, vy + int(rng.integers(15, 60)))):
            vx2 = (vx + int(rng.normal(0, 0.4))) % W
            img[y, vx2] = PALETTE[22]
            soft[y, vx2] = False


tr_ = np.random.default_rng(seed + 20)
for i in range(6):
    tree(int(i * W / 6 + tr_.integers(0, 60)), int(tr_.integers(40, 70)), seed + 100 + i)
for i in range(5):
    pillar(int(i * W / 5 + 60 + tr_.integers(0, 40)), int(tr_.integers(8, 13)), int(tr_.integers(120, 160)))

# ground: dark rubble line
ground = yy >= NEAR_BASE + (noise1(60, 41)[None, :] * 5).astype(int)
paint(ground, C(10, 11, 16))

# ---------------------------------------------------------------- low fog and ash
blend(np.clip((yy - 160) / 50, 0, 1) * 0.35 * np.clip(noise2(20, 51) * 1.5 - 0.3, 0, 1) * (yy < NEAR_BASE + 2), (122, 88, 108))
for _ in range(120):
    x, y = rng.integers(0, W), rng.integers(10, 200)
    img[y, x] = PALETTE[rng.choice([17, 18, 10, 9])]
    soft[y, x] = False


# ---------------------------------------------------------------- palette snap (dither soft areas)
def snap(rgb, dith, pal=PALETTE):
    flat = rgb.reshape(-1, 3)
    dd = ((flat[:, None, :] - pal[None, :, :]) ** 2).sum(-1)
    order = np.argsort(dd, axis=1)
    a, b = order[:, 0], order[:, 1]
    da, db = np.sqrt(dd[np.arange(len(a)), a]), np.sqrt(dd[np.arange(len(b)), b])
    frac = da / np.maximum(da + db, 1e-6)
    pick = np.where(dith.reshape(-1) < frac, b, a)
    return pal[pick].reshape(rgb.shape)


# Fog and sky dither without the vine greens and candle oranges (they made green blotches in the violet fog).
FOG_PAL = PALETTE[[i for i in range(len(PALETTE)) if i not in (22, 23, 25, 26)]]
final = np.where(soft[..., None], snap(img, dither, FOG_PAL), snap(img, np.ones((H, W))))
Image.fromarray(final.astype(np.uint8), "RGB").resize((W * S, H * S), Image.NEAREST).save(out)
print("story background", (W * S, H * S), "->", out)
