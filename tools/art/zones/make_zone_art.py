"""In-game art for the story zones (crypt, castle, meadow, cathedral), in the main menu key art's gothic pixel-art
palette. Original art, generated procedurally (see make_zone_mockup.py for the approved proposal).

  python make_zone_art.py <out_dir>        ->  <out_dir>/<zone>/{far,mid,near,front,top,trim,hang}.png

Backdrop layers (far opaque, mid/near with hard alpha) are 480 x 270 and seamless left-right; the game scrolls them
with parallax on camera-following quads (Arena3DZones.cs). Tile textures are seamless in both directions, 24 px per
world unit: front / top = 96 x 96 (4 x 4 units), trim / hang = 96 x 24 (4 x 1 units). Trim is drawn over the top edge
of every block (its top quarter sticks out above the walking surface: grass blades, moss); hang below blocks with
open space under them (stalactites, ivy, iron brackets).
"""
import os
import sys
import numpy as np
from PIL import Image

OUT = sys.argv[1]
BAYER = np.array([[0, 8, 2, 10], [12, 4, 14, 6], [3, 11, 1, 9], [15, 7, 13, 5]], np.float32) / 16.0
C = lambda *c: np.array(c, np.float32)

BASE = [
    (8, 9, 14), (14, 16, 24), (22, 25, 36), (32, 36, 50), (44, 50, 68), (60, 67, 88), (80, 88, 110),
    (104, 112, 134), (132, 140, 160), (164, 170, 188), (198, 204, 216), (232, 234, 240),
    (40, 10, 16), (70, 16, 24), (108, 24, 32), (148, 34, 40), (190, 60, 62),
    (58, 44, 62), (86, 62, 82), (122, 88, 108),
]
ZONE_PAL = {
    "crypt": [(20, 40, 44), (30, 66, 70), (52, 110, 112), (110, 190, 190), (190, 240, 236), (36, 54, 48), (64, 90, 76),
              (18, 24, 30), (26, 34, 42), (36, 44, 56)],
    "castle": [(40, 28, 30), (62, 44, 42), (92, 66, 56), (120, 70, 40), (200, 140, 70), (240, 200, 130),
               (222, 110, 106), (50, 56, 76), (70, 76, 98)],
    "meadow": [(36, 54, 48), (52, 78, 62), (74, 104, 78), (104, 134, 96), (150, 170, 120), (46, 36, 40), (70, 54, 54),
               (100, 78, 72), (222, 110, 106), (240, 170, 160), (210, 180, 190), (150, 130, 160), (176, 150, 170),
               (222, 190, 190), (240, 206, 196), (14, 20, 20), (18, 28, 26), (26, 40, 36)],
}
ZONE_PAL["cathedral"] = ZONE_PAL["castle"]


class Canvas:
    """RGB + alpha + 'soft' (dithered when snapped) layers, periodic in x (and optionally y)."""

    def __init__(self, w, h, zone, opaque):
        self.W, self.H = w, h
        self.img = np.zeros((h, w, 3), np.float32)
        self.alpha = np.full((h, w), 1.0 if opaque else 0.0, np.float32)
        self.soft = np.ones((h, w), bool)
        self.yy, self.xx = np.mgrid[0:h, 0:w]
        self.pal = np.array(BASE + ZONE_PAL[zone], np.float32)

    def paint(self, mask, color, hard=True):
        self.img[mask] = color
        self.alpha[mask] = 1.0
        if hard:
            self.soft[mask] = False

    def blend(self, amount, color, only_opaque=True):
        a = np.clip(amount, 0, 1)
        if only_opaque:
            a = a * (self.alpha > 0.5)
        a = a[..., None]
        self.img[:] = self.img * (1 - a) + C(*color) * a

    def vgrad(self, stops):
        t = self.yy / self.H
        for (t0, c0), (t1, c1) in zip(stops, stops[1:]):
            k = ((t - t0) / max(t1 - t0, 1e-6)).clip(0, 1)[..., None]
            self.img[:] = np.where((t >= t0)[..., None], C(*c0) * (1 - k) + C(*c1) * k, self.img)

    def wrapped(self, fn):
        m = np.zeros((self.H, self.W), bool)
        for off in (-self.W, 0, self.W):
            m |= fn(self.xx - off)
        return m

    def save(self, path):
        dither = BAYER[self.yy % 4, self.xx % 4]
        flat = self.img.reshape(-1, 3)
        dd = ((flat[:, None, :] - self.pal[None, :, :]) ** 2).sum(-1)
        order = np.argsort(dd, axis=1)
        a, b = order[:, 0], order[:, 1]
        da, db = np.sqrt(dd[np.arange(len(a)), a]), np.sqrt(dd[np.arange(len(b)), b])
        frac = da / np.maximum(da + db, 1e-6)
        d = np.where(self.soft.reshape(-1), dither.reshape(-1), 1.0)
        pick = np.where(d < frac, b, a)
        rgb = self.pal[pick].reshape(self.img.shape)
        al = (self.alpha > 0.5).astype(np.uint8) * 255
        Image.fromarray(np.dstack([rgb.astype(np.uint8), al]), "RGBA").save(path)


def pnoise1(n, cells, seed):
    """Smooth 1D noise over n samples, periodic."""
    g = np.random.default_rng(seed).random(cells)
    x = np.arange(n) / n * cells
    i = x.astype(int)
    f = x - i
    f = f * f * (3 - 2 * f)
    return g[i % cells] * (1 - f) + g[(i + 1) % cells] * f


def pnoise2(w, h, cell, seed, wrap_y=False):
    """Smooth 2D noise periodic in x (and y when wrap_y)."""
    gw, gh = max(1, w // cell), max(1, h // cell)
    g = np.random.default_rng(seed).random((gh + (0 if wrap_y else 3), gw)).astype(np.float32)
    rows = 3 if wrap_y else 1
    g3 = np.tile(g, (rows, 3))
    im = Image.fromarray((g3 * 255).astype(np.uint8)).resize((w * 3, g3.shape[0] * (h // gh if wrap_y else cell)), Image.BICUBIC)
    a = np.asarray(im, np.float32) / 255.0
    if wrap_y:
        return a[h:2 * h, w:2 * w]
    return a[:h, w:2 * w]


def hsh(x, y, s=0):
    v = np.sin(x * 127.1 + y * 311.7 + s * 74.7) * 43758.5453
    return v - np.floor(v)


BW, BH = 480, 270     # backdrop layer size


# =================================================================== BACKDROPS
def castle_far(c, rose=False):
    yy, xx = c.yy, c.xx
    c.vgrad([(0, (10, 11, 18)), (0.5, (20, 22, 34)), (1, (34, 32, 48))])
    period = 120
    for cx in range(30, BW, period):
        w, top, bot = 24, 40, 205
        win = c.wrapped(lambda X: ((np.abs(X - cx) < w / 2) & (yy < bot) & (yy > top + w / 2)) |
                        ((yy <= top + w / 2) & (np.hypot(X - (cx - w / 2), yy - (top + w / 2)) < w) &
                         (np.hypot(X - (cx + w / 2), yy - (top + w / 2)) < w) & (yy > top - w * 0.4)))
        c.paint(win, C(64, 72, 98), hard=False)
        c.blend(np.clip((yy - top) / 170, 0, 1) * 0.55 * win, (132, 140, 160))
        mull = win & c.wrapped(lambda X: (np.abs(X - cx) < 1)) | (win & ((yy - top) % 24 == 0))
        c.paint(mull, C(32, 36, 50))
        beam = c.wrapped(lambda X: (yy > bot - 30) & (np.abs(X - cx - (yy - bot) * 0.45) < 11 + (yy - bot) * 0.15))
        c.blend(0.16 * np.clip(1 - (yy - bot) / 80, 0, 1) * beam, (164, 170, 188))
    if rose:   # cathedral: a great rose window between the lancets
        for cx in (90, 330):
            r = np.hypot(xx - cx, yy - 95)
            ang = np.arctan2(yy - 95, xx - cx)
            disc = r < 42
            c.paint(disc, C(44, 50, 68))
            glass = disc & (r > 6) & (np.abs(np.mod(ang * 12 / (2 * np.pi), 1) - 0.5) > 0.12) & (np.abs(r - 26) > 2)
            c.paint(glass, C(108, 24, 32), hard=False)
            c.blend(np.clip(1 - r / 42, 0, 1) * 0.5 * glass, (190, 60, 62))
            c.paint(disc & (r < 6), C(200, 140, 70))
            c.paint((np.abs(r - 42) < 2), C(32, 36, 50))
    c.blend(np.clip((yy - 80) / 190, 0, 1) * 0.5, (58, 44, 62))


def castle_mid(c, rose=False):
    yy, xx = c.yy, c.xx
    P, pw = 160, 20
    ph = np.mod(xx + 40, P)
    a, b, ys = pw, P, 88
    w = b - a
    open_ = ((ph >= a) & (yy >= ys)) | ((yy < ys) & (np.hypot(ph - a, yy - ys) < w) & (np.hypot(ph - b, yy - ys) < w))
    wall = ~open_
    c.paint(wall, C(28, 30, 44))
    course = wall & (((yy % 10) == 0) | (((xx + 40 + ((yy // 10) % 2) * 10) % 20) == 0))
    c.paint(course, C(20, 22, 33))
    c.paint(wall & (ph == a - 1) & (yy >= ys), C(44, 50, 68))
    c.paint(wall & (ph == 0) & (yy >= ys), C(14, 16, 24))
    # capitals at the springing line
    c.paint(wall & (np.abs(yy - ys) < 3) & (ph < a + 3), C(50, 56, 76))
    for bx in range(-40 + pw // 2 + 40, BW + 40, P):
        bx = bx % BW
        tip = 165 + c.wrapped(lambda X: np.abs(X - bx) < 3) * 8
        ban = c.wrapped(lambda X: (np.abs(X - bx) < 8) & (yy > 105)) & (yy < tip)
        c.paint(ban, C(108, 24, 32))
        c.paint(ban & c.wrapped(lambda X: np.abs(X - bx) >= 7), C(70, 16, 24))
        c.paint(ban & ((yy == 114) | (yy == 116)), C(200, 140, 70))
        emb = c.wrapped(lambda X: (np.abs(X - bx) <= 2) & (yy > 125) & (yy < 140) | (np.abs(X - bx) <= 4) & (yy > 129) & (yy < 132))
        c.paint(emb, C(200, 140, 70) if not rose else C(232, 234, 240))
    c.blend(np.clip((yy - 150) / 120, 0, 1) * 0.35, (58, 44, 62))


def castle_near(c, rose=False):
    yy, xx = c.yy, c.xx
    for cx in (110, 350):
        c.paint(c.wrapped(lambda X: (X == cx)) & (yy < 50) & ((yy % 3) != 0), C(8, 9, 14))
        ring = c.wrapped(lambda X: (np.abs(np.hypot((X - cx) / 3.2, yy - 56) - 7) < 0.9) | ((yy == 56) & (np.abs(X - cx) < 24)))
        c.paint(ring, C(8, 9, 14))
        for d in (-22, -11, 0, 11, 22):
            c.paint(c.wrapped(lambda X: X == cx + d) & (yy >= 50) & (yy < 56), C(232, 234, 240))
            c.paint(c.wrapped(lambda X: X == cx + d) & (yy >= 47) & (yy < 50), C(200, 140, 70))
            c.paint(c.wrapped(lambda X: X == cx + d) & (yy == 46), C(240, 200, 130))
    for x in (40, 230, 420):   # loose chains hanging from the vault
        L = 30 + (x % 3) * 12
        c.paint(c.wrapped(lambda X: (X == x) | (X == x + 1)) & (yy < L) & ((yy % 4) != 3), C(8, 9, 14))
    if rose:   # cathedral: tall candelabra at the floor
        for x in (60, 300):
            c.paint(c.wrapped(lambda X: (np.abs(X - x) <= 1)) & (yy > 200) & (yy < 268), C(8, 9, 14))
            c.paint(c.wrapped(lambda X: np.abs(X - x) <= 8) & (yy == 200), C(8, 9, 14))
            for d in (-8, 0, 8):
                c.paint(c.wrapped(lambda X: X == x + d) & (yy >= 193) & (yy < 200), C(232, 234, 240))
                c.paint(c.wrapped(lambda X: X == x + d) & (yy == 192), C(240, 200, 130))


def crypt_far(c):
    yy, xx = c.yy, c.xx
    rng = np.random.default_rng(21)
    c.vgrad([(0, (8, 9, 14)), (0.6, (18, 26, 32)), (1, (22, 32, 38))])
    top = 30 + pnoise1(BW, 12, 1) * 40 + pnoise1(BW, 48, 2) * 12
    bot = 230 - pnoise1(BW, 9, 3) * 40 - pnoise1(BW, 40, 4) * 12
    m = (yy < top[None, :]) | (yy > bot[None, :])
    for x in rng.choice(BW, 20, replace=False):
        L, wd = rng.integers(10, 44), rng.integers(4, 9)
        m |= c.wrapped(lambda X: (np.abs(X - x) < wd) & (yy < top[x] + L * (1 - np.abs(X - x) / wd)))
        m |= c.wrapped(lambda X: (np.abs(X - x) < wd) & (yy > bot[x] - L * 0.6 * (1 - np.abs(X - x) / wd)))
    c.paint(m, C(20, 28, 36))
    c.blend(0.16 * m, (30, 66, 70))
    for _ in range(9):
        x, y = rng.integers(0, BW), rng.integers(70, 200)
        g = np.clip(1 - np.minimum(np.abs(xx - x), BW - np.abs(xx - x)) / 18, 0, 1) * np.clip(1 - np.abs(yy - y) / 18, 0, 1)
        c.blend(g * 0.4, (52, 110, 112))
        cr = c.wrapped(lambda X: (np.abs(X - x) < 2 - np.abs(yy - y) * 0.3) & (np.abs(yy - y) < 6))
        c.paint(cr, C(110, 190, 190))
        c.paint(c.wrapped(lambda X: X == x) & (yy == y - 2), C(190, 240, 236))
    wf = c.wrapped(lambda X: np.abs(X - 330 - np.sin(yy * 0.2)) < 2) & (yy > top[330]) & (yy < bot[330])
    c.paint(wf, C(52, 110, 112), hard=False)
    c.paint(wf & ((yy + xx) % 7 == 0), C(110, 190, 190))
    c.blend(np.clip((yy - 150) / 120, 0, 1) * 0.25 * np.clip(pnoise2(BW, BH, 30, 9) * 1.6 - 0.3, 0, 1), (30, 66, 70))


def crypt_mid(c):
    yy, xx = c.yy, c.xx
    rng = np.random.default_rng(33)
    top = 12 + pnoise1(BW, 10, 11) * 26 + pnoise1(BW, 40, 12) * 8
    bot = 255 - pnoise1(BW, 8, 13) * 30 - pnoise1(BW, 36, 14) * 8
    m = (yy < top[None, :]) | (yy > bot[None, :])
    for x in rng.choice(BW, 16, replace=False):
        L, wd = rng.integers(10, 50), rng.integers(4, 10)
        m |= c.wrapped(lambda X: (np.abs(X - x) < wd) & (yy < top[x] + L * (1 - np.abs(X - x) / wd)))
    for cx in (70, 260, 400):
        wcol = 12 + 4 * np.sin(yy / 22.0 + cx)
        m |= c.wrapped(lambda X: np.abs(X - cx) < wcol)
    c.paint(m, C(14, 18, 24))
    rim = m & ~np.roll(m, 1, axis=1)
    c.paint(rim, C(30, 66, 70))
    # roots hanging into the cave
    for x in rng.choice(BW, 12, replace=False):
        cx = int(x)
        for y in range(int(top[x]), int(top[x]) + int(rng.integers(10, 40))):
            cx += int(rng.integers(-1, 2)) * (rng.random() < 0.3)
            c.paint((xx == cx % BW) & (yy == y), C(8, 9, 14))


def crypt_near(c):
    yy, xx = c.yy, c.xx
    rng = np.random.default_rng(44)
    for _ in range(4):   # a few big dark stalactites at the very top
        x, L, wd = rng.integers(0, BW), rng.integers(30, 70), rng.integers(8, 16)
        c.paint(c.wrapped(lambda X: (np.abs(X - x) < wd * (1 - yy / L)) & (yy < L)), C(8, 9, 14))
    for _ in range(70):  # floating spores
        x, y = rng.integers(0, BW), rng.integers(20, 250)
        c.paint((xx == x) & (yy == y), C(110, 190, 190))


def meadow_far(c):
    # night over the meadow (user 2026-11-27: "dark, no sun"): deep blue-violet sky, stars, dark clouds with cold
    # silver rims, a black ridge with the castle's silhouette and two warm windows, cold mist low down
    yy, xx = c.yy, c.xx
    rng = np.random.default_rng(277)
    c.vgrad([(0, (8, 9, 14)), (0.35, (14, 16, 24)), (0.65, (22, 25, 36)), (1, (32, 36, 50))])
    for _ in range(70):   # stars, brighter ones rarer
        x, y = int(rng.integers(0, BW)), int(rng.integers(4, 150))
        col = C(198, 204, 216) if rng.random() < 0.25 else C(104, 112, 134)
        c.paint((xx == x) & (yy == y), col)
    for k, (cy, col, a) in enumerate(((50, (22, 25, 36), 0.9), (95, (32, 36, 50), 0.85), (135, (44, 50, 68), 0.8))):
        edge = cy + pnoise1(BW, 9, 40 + k) * 22 + pnoise1(BW, 40, 50 + k) * 7
        thick = np.clip(pnoise1(BW, 5, 70 + k) - 0.3, 0, 1) * 80 * (0.6 + pnoise1(BW, 24, 60 + k) * 0.4)
        top = (edge - thick).astype(int)
        band = (yy > top[None, :]) & (yy < edge[None, :] + 5) & (thick[None, :] > 2)
        c.blend(band * a, col)
        c.paint(band & (yy == top[None, :] + 1), C(80, 88, 110), hard=False)
    ridge = 180 - pnoise1(BW, 4, 81) * 50 - pnoise1(BW, 24, 82) * 10
    c.paint(yy > ridge[None, :], C(14, 16, 24), hard=False)
    cx = 360
    base = int(ridge[cx])
    for dx, wd, ht, roof in ((-16, 9, 40, 14), (-5, 12, 60, 18), (9, 8, 34, 12), (18, 7, 24, 9)):
        x = cx + dx
        body = (xx >= x) & (xx < x + wd) & (yy > base - ht) & (yy <= base + 3)
        r = (yy <= base - ht) & (yy > base - ht - roof) & (np.abs(xx - x - wd / 2) < (yy - (base - ht - roof)) / roof * (wd / 2 + 1))
        c.paint(body | r, C(8, 9, 14))
        if dx in (-5, 9):
            c.paint((xx == x + wd // 2) & (yy > base - ht + 5) & (yy < base - ht + 9), C(240, 170, 160))
    c.blend(np.clip((yy - 150) / 110, 0, 1) * 0.3, (44, 50, 68))


def meadow_mid(c):
    yy, xx = c.yy, c.xx
    rng = np.random.default_rng(91)
    hill = 205 - pnoise1(BW, 4, 91) * 34 - pnoise1(BW, 22, 92) * 6
    c.paint(yy > hill[None, :], C(26, 40, 36), hard=False)
    for x in rng.choice(BW, 30, replace=False):
        hy = hill[x]
        tree = c.wrapped(lambda X: (np.abs(X - x) < (yy - (hy - 22)) * 0.28) & (yy > hy - 22) & (yy < hy + 4))
        c.paint(tree, C(18, 28, 26))
    c.blend(np.clip((yy - 180) / 90, 0, 1) * 0.3, (44, 50, 68))
    # a ruined arch on the hill (old wall of the castle grounds)
    x0 = 200
    arch = (np.abs(xx - x0 - 20) < 26) & (yy > hill[x0] - 46) & (yy < hill[x0] + 2)
    arch &= ~((np.hypot(xx - x0 - 20, yy - (hill[x0] - 18)) < 15) | ((np.abs(xx - x0 - 20) < 15) & (yy > hill[x0] - 18)))
    arch &= ~((xx > x0 + 30) & (yy < hill[x0] - 30 + (xx - x0 - 30)))
    c.paint(arch, C(32, 36, 50))
    c.paint(arch & (((yy % 6) == 0) | ((xx + (yy // 6) * 5) % 10 == 0)), C(22, 25, 36))


def meadow_near(c):
    yy, xx = c.yy, c.xx
    rng = np.random.default_rng(95)
    near = 250 - pnoise1(BW, 8, 95) * 14
    c.paint(yy > near[None, :], C(14, 20, 20))
    for x in range(0, BW, 2):
        L = int(rng.integers(4, 16))
        c.paint((xx == x) & (yy > near[x] - L) & (yy <= near[x]), C(14, 20, 20))
    for _ in range(22):
        x = int(rng.integers(1, BW - 1))
        y = int(near[x] - rng.integers(6, 18))
        c.paint(((np.abs(xx - x) <= 1) & (yy == y)) | ((xx == x) & (yy == y - 1)), C(164, 170, 188))
        c.paint((xx == x) & (yy > y) & (yy <= near[x]), C(18, 28, 26))
    for _ in range(24):   # drifting petals
        x, y = rng.integers(0, BW), rng.integers(30, 240)
        c.paint((xx == x) & (yy == y), C(148, 34, 40) if rng.random() < 0.5 else C(132, 140, 160))


# =================================================================== TILES (seamless, 24 px per unit)
TW = 96


def tile_canvas(zone, h=TW, opaque=True):
    return Canvas(TW, h, zone, opaque)


def castle_front(c):
    yy, xx = c.yy, c.xx
    row = yy // 12
    bx = (xx + (row % 2) * 12) // 24
    face = [C(60, 67, 88), C(54, 60, 80), C(66, 72, 92), C(50, 56, 76)]
    var = (hsh(bx % 4, row % 8, 3) * 4).astype(int)
    for i, col in enumerate(face):
        c.paint(var == i, col)
    mortar = ((yy % 12) == 11) | (((xx + (row % 2) * 12) % 24) == 23)
    c.paint(mortar, C(22, 25, 36))
    c.paint(((yy % 12) == 0) & ~mortar, C(80, 88, 110))
    c.paint((((xx + (row % 2) * 12) % 24) == 0) & ~mortar, C(70, 76, 98))
    c.paint((hsh(xx // 3, yy // 3, 9) > 0.94) & ~mortar, C(32, 36, 50))
    c.paint((hsh(xx // 2, yy // 2, 5) > 0.985) & ~mortar, C(104, 112, 134))


def castle_top(c):
    yy, xx = c.yy, c.xx
    slab = ((yy // 24) * 7 + (xx + (yy // 24 % 2) * 16) // 32) % 4
    for i, col in enumerate((C(80, 88, 110), C(70, 76, 98), C(86, 92, 112), C(64, 72, 94))):
        c.paint(slab == i, col)
    c.paint(((yy % 24) == 23) | (((xx + (yy // 24 % 2) * 16) % 32) == 31), C(32, 36, 50))
    c.paint((hsh(xx // 3, yy // 3, 2) > 0.93), C(50, 56, 76))


def castle_trim(c):
    """Rows 0-5 above the walking surface, 6.. the block's top face edge: a moulded cornice."""
    yy, xx = c.yy, c.xx
    c.paint((yy >= 6) & (yy < 9), C(164, 170, 188))
    c.paint((yy >= 9) & (yy < 13), C(104, 112, 134))
    c.paint((yy == 13), C(132, 140, 160))
    c.paint((yy >= 14) & (yy < 16), C(32, 36, 50))
    c.paint((yy >= 16) & (yy < 19) & ((xx % 12) < 7), C(80, 88, 110))     # dentils
    c.paint((yy >= 16) & (yy < 19) & ((xx % 12) >= 7), C(22, 25, 36))
    c.paint((yy == 19) & ((xx % 12) < 7), C(32, 36, 50))
    c.paint((yy >= 6) & (yy < 13) & (hsh(xx // 2, yy, 4) > 0.9), C(80, 88, 110))


def castle_hang(c):
    yy, xx = c.yy, c.xx
    for x0 in (14, 62):   # iron brackets
        br = (xx >= x0) & (xx < x0 + 18) & (yy < 18) & ((xx - x0) <= 18 - yy)
        br &= ~((xx >= x0 + 3) & (yy >= 3) & ((xx - x0) <= 12 - yy))
        c.paint(br, C(14, 16, 24))
        c.paint(br & (yy == 0), C(44, 50, 68))
    c.paint((xx == 40) & (yy < 14) & ((yy % 3) != 2), C(14, 16, 24))   # a short chain
    c.paint((np.abs(xx - 40) <= 1) & (yy == 14), C(14, 16, 24))


def crypt_front(c):
    yy, xx = c.yy, c.xx
    n = pnoise2(TW, TW, 24, 41, True) * 0.75 + pnoise2(TW, TW, 8, 42, True) * 0.25
    q = np.clip((n * 5).astype(int), 0, 4)
    for i, col in enumerate((C(18, 24, 30), C(26, 34, 42), C(36, 44, 56), C(30, 38, 50), C(22, 30, 38))):
        c.paint(q == i, col)
    crack = np.abs(np.mod(pnoise2(TW, TW, 32, 43, True) * 4, 1) - 0.5) < 0.03
    c.paint(crack, C(8, 9, 14))
    c.paint(np.roll(crack, 1, axis=0) & ~crack, C(44, 50, 68))
    c.paint(hsh(xx // 2, yy // 2, 4) > 0.975, C(60, 67, 88))
    c.paint(hsh(xx // 3, yy // 3, 6) > 0.992, C(52, 110, 112))   # rare crystal fleck


def crypt_top(c):
    crypt_front(c)
    yy, xx = c.yy, c.xx
    moss = pnoise2(TW, TW, 16, 47, True) > 0.55
    c.paint(moss, C(36, 54, 48))
    c.paint(moss & (hsh(xx, yy, 1) > 0.7), C(64, 90, 76))


def crypt_trim(c):
    yy, xx = c.yy, c.xx
    edge = 6 + (pnoise1(TW, 8, 51) * 3).astype(int)
    lip = (yy >= edge[None, :]) & (yy < edge[None, :] + 5)
    c.paint(lip, C(60, 67, 88))
    c.paint(yy == edge[None, :], C(80, 88, 110))
    moss = lip & (pnoise1(TW, 6, 52)[None, :] > 0.45) & (yy < edge[None, :] + 3)
    c.paint(moss, C(36, 54, 48))
    c.paint(moss & (yy == edge[None, :]) & (xx % 3 == 0), C(64, 90, 76))
    for x in range(0, TW, 5):   # a few moss tufts poking up
        if hsh(x, 0, 53) > 0.5 and pnoise1(TW, 6, 52)[x] > 0.45:
            c.paint((xx == x) & (yy >= edge[x] - 2) & (yy < edge[x]), C(64, 90, 76))
    c.paint((yy >= edge[None, :] + 5) & (yy < edge[None, :] + 7) & (hsh(xx, 0, 5)[None] > 0.5) if False else
            (yy == edge[None, :] + 5), C(14, 16, 24))


def crypt_hang(c):
    yy, xx = c.yy, c.xx
    rng = np.random.default_rng(55)
    for k in range(16):
        x = int(k * 6 + rng.integers(0, 4))
        L = int(rng.integers(4, 22))
        w = 2 + (L > 14)
        st = c.wrapped(lambda X: (np.abs(X - x) * L <= (L - yy) * w)) & (yy < L)
        c.paint(st, C(22, 30, 38))
        c.paint(st & c.wrapped(lambda X: X == x - 1), C(36, 44, 56))
        if rng.random() < 0.25:
            c.paint(c.wrapped(lambda X: X == x) & (yy == L), C(110, 190, 190))   # a water drop


def meadow_front(c):
    yy, xx = c.yy, c.xx
    n = pnoise2(TW, TW, 16, 61, True)
    c.paint(np.ones_like(n, bool), C(46, 36, 40))
    c.paint(n > 0.55, C(58, 44, 62))
    c.paint(n < 0.3, C(40, 30, 34))
    rng = np.random.default_rng(62)
    for _ in range(9):
        x, y = rng.integers(0, TW), rng.integers(0, TW)
        rx, ry = rng.uniform(3, 6), rng.uniform(2, 3.5)
        def st(X, Y):
            return ((X - x) / rx) ** 2 + ((Y - y) / ry) ** 2 < 1
        m = np.zeros((TW, TW), bool)
        for ox in (-TW, 0, TW):
            for oy in (-TW, 0, TW):
                m |= st(xx - ox, yy - oy)
        c.paint(m, C(80, 88, 110))
        c.paint(m & ~np.roll(m, 1, axis=0), C(104, 112, 134))
        c.paint(m & ~np.roll(m, -1, axis=0), C(60, 67, 88))
    roots = np.abs(np.mod(pnoise2(TW, TW, 24, 63, True) * 4, 1) - 0.5) < 0.035
    c.paint(roots, C(70, 54, 54))
    c.paint(hsh(xx // 2, yy // 2, 7) > 0.97, C(70, 54, 54))


def meadow_top(c):
    yy, xx = c.yy, c.xx
    n = pnoise2(TW, TW, 12, 71, True)
    c.paint(np.ones_like(n, bool), C(52, 78, 62))
    c.paint(n > 0.5, C(74, 104, 78))
    c.paint((n > 0.7) & (xx % 2 == yy % 2), C(104, 134, 96))
    c.paint(hsh(xx, yy, 2) > 0.985, C(232, 234, 240))
    c.paint(hsh(xx, yy, 3) > 0.99, C(190, 60, 62))


def meadow_trim(c):
    yy, xx = c.yy, c.xx
    c.paint((yy >= 6) & (yy < 12), C(52, 78, 62))
    c.paint((yy >= 6) & (yy < 8), C(74, 104, 78))
    c.paint((yy == 6) & (xx % 2 == 0), C(104, 134, 96))
    edge = 12 + (pnoise1(TW, 10, 72) * 4).astype(int)   # ragged turf edge over the earth
    c.paint((yy >= 12) & (yy < edge[None, :]), C(52, 78, 62))
    c.paint(yy == edge[None, :], C(36, 54, 48))
    for x in range(TW):   # blades above the walking surface
        if hsh(x, 1, 8) > 0.35:
            L = 1 + int(hsh(x, 2, 9) * 5)
            c.paint((xx == x) & (yy >= 6 - L) & (yy < 6), C(74, 104, 78) if hsh(x, 3, 2) > 0.4 else C(104, 134, 96))
    for x in (10, 41, 77):   # lilies
        c.paint((xx == x) & (yy >= 1) & (yy < 6), C(52, 78, 62))
        c.paint((np.abs(xx - x) <= 1) & (yy == 1), C(232, 234, 240))
        c.paint((xx == x) & (yy == 0), C(232, 234, 240))
        c.paint((xx == x) & (yy == 2), C(210, 180, 190))
    for x in (25, 60):   # poppies
        c.paint((xx == x) & (yy >= 2) & (yy < 6), C(52, 78, 62))
        c.paint((np.abs(xx - x) <= 1) & (yy == 2) | (xx == x) & (yy == 1), C(190, 60, 62))


def meadow_hang(c):
    yy, xx = c.yy, c.xx
    rng = np.random.default_rng(81)
    for k in range(10):
        x = int(k * 9.6 + rng.integers(0, 5))
        L = int(rng.integers(5, 24))
        cx = x
        for y in range(L):
            if rng.random() < 0.3:
                cx += int(rng.integers(-1, 2))
            c.paint((xx == cx % TW) & (yy == y), C(52, 78, 62))
            if rng.random() < 0.25:
                c.paint((xx == (cx + 1) % TW) & (yy == y), C(74, 104, 78))
        c.paint((xx == cx % TW) & (yy == L - 1), C(104, 134, 96))
    for x in range(0, TW, 7):   # root hairs
        if hsh(x, 9, 1) > 0.5:
            c.paint((xx == x) & (yy < 3 + int(hsh(x, 8, 2) * 4)), C(70, 54, 54))


# =================================================================== write
JOBS = {
    "crypt": (crypt_far, crypt_mid, crypt_near, crypt_front, crypt_top, crypt_trim, crypt_hang),
    "castle": (castle_far, castle_mid, castle_near, castle_front, castle_top, castle_trim, castle_hang),
    "meadow": (meadow_far, meadow_mid, meadow_near, meadow_front, meadow_top, meadow_trim, meadow_hang),
    "cathedral": (lambda c: castle_far(c, True), lambda c: castle_mid(c, True), lambda c: castle_near(c, True),
                  castle_front, castle_top, castle_trim, castle_hang),
}
for zone, (far, mid, near, front, top, trim, hang) in JOBS.items():
    d = os.path.join(OUT, zone)
    os.makedirs(d, exist_ok=True)
    for name, fn, opaque, size in (("far", far, True, (BW, BH)), ("mid", mid, False, (BW, BH)), ("near", near, False, (BW, BH)),
                                   ("front", front, True, (TW, TW)), ("top", top, True, (TW, TW)),
                                   ("trim", trim, False, (TW, 24)), ("hang", hang, False, (TW, 24))):
        c = Canvas(size[0], size[1], zone, opaque)
        fn(c)
        c.save(os.path.join(d, name + ".png"))
    print(zone, "->", d)
