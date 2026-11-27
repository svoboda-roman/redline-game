"""Zone look proposal: one game-screen mockup per story zone (backdrop + matching tiles, platforms and spikes),
in the main menu key art's gothic pixel-art palette. Original art, generated procedurally.

  python make_zone_mockup.py <crypt|castle|meadow> <out.png> [scale]

Painted at 384 x 216 (one tile = 18 px, roughly the in-game camera) and scaled with nearest neighbour.
"""
import sys
import numpy as np
from PIL import Image

zone, out = sys.argv[1], sys.argv[2]
S = int(sys.argv[3]) if len(sys.argv) > 3 else 4
W, H, T = 384, 216, 18
rng = np.random.default_rng({"crypt": 3, "castle": 7, "meadow": 11}[zone])
BAYER = np.array([[0, 8, 2, 10], [12, 4, 14, 6], [3, 11, 1, 9], [15, 7, 13, 5]], np.float32) / 16.0
yy, xx = np.mgrid[0:H, 0:W]
dither = BAYER[yy % 4, xx % 4]
C = lambda *c: np.array(c, np.float32)

BASE = [
    (8, 9, 14), (14, 16, 24), (22, 25, 36), (32, 36, 50), (44, 50, 68), (60, 67, 88), (80, 88, 110),
    (104, 112, 134), (132, 140, 160), (164, 170, 188), (198, 204, 216), (232, 234, 240),
    (40, 10, 16), (70, 16, 24), (108, 24, 32), (148, 34, 40), (190, 60, 62),
    (58, 44, 62), (86, 62, 82), (122, 88, 108),
]
ZONE_PAL = {
    "crypt": [(20, 40, 44), (30, 66, 70), (52, 110, 112), (110, 190, 190), (190, 240, 236), (36, 54, 48), (64, 90, 76),
              (120, 70, 40), (200, 140, 70)],
    "castle": [(40, 28, 30), (62, 44, 42), (92, 66, 56), (120, 70, 40), (200, 140, 70), (240, 200, 130),
               (222, 110, 106)],
    "meadow": [(36, 54, 48), (52, 78, 62), (74, 104, 78), (104, 134, 96), (150, 170, 120), (46, 36, 40), (70, 54, 54),
               (100, 78, 72), (222, 110, 106), (240, 170, 160), (210, 180, 190), (150, 130, 160)],
}
PAL = np.array(BASE + ZONE_PAL[zone], np.float32)

img = np.zeros((H, W, 3), np.float32)
soft = np.ones((H, W), bool)


def noise1(cells, s, n=W):
    g = np.random.default_rng(s).random(cells + 2)
    x = np.arange(n) / n * cells
    i = x.astype(int)
    f = x - i
    f = f * f * (3 - 2 * f)
    return g[i] * (1 - f) + g[i + 1] * f


def noise2(cell, s):
    gw, gh = W // cell + 3, H // cell + 3
    g = np.random.default_rng(s).random((gh, gw)).astype(np.float32)
    im = Image.fromarray((g * 255).astype(np.uint8)).resize((gw * cell, gh * cell), Image.BICUBIC)
    return np.asarray(im, np.float32)[:H, :W] / 255.0


def paint(mask, color, hard=True):
    img[mask] = color
    if hard:
        soft[mask] = False


def blend(amount, color, mask=None):
    a = np.clip(amount, 0, 1)
    if mask is not None:
        a = a * mask
    a = a[..., None]
    img[:] = img * (1 - a) + C(*color) * a


def vgrad(stops):
    t = yy / H
    for (t0, c0), (t1, c1) in zip(stops, stops[1:]):
        k = ((t - t0) / max(t1 - t0, 1e-6)).clip(0, 1)[..., None]
        sel = (t >= t0)[..., None]
        img[:] = np.where(sel, C(*c0) * (1 - k) + C(*c1) * k, img)


def h(x, y, s=0):
    """Deterministic hash 0..1 for integer cells."""
    v = np.sin(x * 127.1 + y * 311.7 + s * 74.7) * 43758.5453
    return v - np.floor(v)


# ------------------------------------------------------------------ level layout (same for every zone)
solid = np.zeros((H, W), bool)
solid[H - 2 * T + 6:, :] = True                                  # floor
solid[H - 2 * T + 6 - 3 * T:, W - 2 * T:] = True                 # right wall block (3 tiles above the floor)
solid[:T - 6, :] = False
plat = np.zeros((H, W), bool)                                    # thin one-way platforms
for px, py, pw in ((40, 112, 4), (150, 82, 5), (238, 122, 3)):
    plat[py:py + T // 2, px:px + pw * T] = True
spike_x = (120, 120 + 3 * T)                                     # spike strip on the floor
FLOOR_Y = H - 2 * T + 6


# ================================================================== BACKDROPS
def backdrop_castle():
    vgrad([(0, (10, 11, 18)), (0.5, (22, 24, 36)), (1, (36, 34, 50))])
    # far wall: tall lancet windows with cold moonlight
    for k, cx in enumerate(range(30, W + 60, 92)):
        w, top, bot = 22, 34, 150
        inside = (np.abs(xx - cx) < w / 2) & (yy < bot) & (yy > top + w / 2)
        r = w
        arch = (yy <= top + w / 2) & (np.hypot(xx - (cx - w / 2), yy - (top + w / 2)) < r) & \
               (np.hypot(xx - (cx + w / 2), yy - (top + w / 2)) < r) & (yy > top - w * 0.4)
        win = inside | arch
        paint(win, C(70, 80, 104), hard=False)
        blend(np.clip((yy - top) / 120, 0, 1) * 0.6, (132, 140, 160), win)
        mull = win & ((np.abs(xx - cx) < 1) | ((yy - top) % 22 == 0))
        paint(mull, C(32, 36, 50))
        # moonbeam falling into the hall
        beam = (yy > bot - 20) & (np.abs(xx - cx - (yy - bot) * 0.45) < 10 + (yy - bot) * 0.12)
        blend(0.18 * np.clip(1 - (yy - bot) / 90, 0, 1), (164, 170, 188), beam)
    blend(np.clip((yy - 60) / 160, 0, 1) * 0.45, (58, 44, 62))
    # mid arcade: pillars and pointed arches
    P, pw = 128, 16
    ph = np.mod(xx + 40, P)
    a, b = pw, P
    ys = 70
    w = b - a
    open_ = (ph >= a) & (yy >= ys) | ((yy < ys) & (np.hypot(ph - a, yy - ys) < w) & (np.hypot(ph - b, yy - ys) < w))
    wall = ~open_ & (yy > 0)
    paint(wall, C(30, 32, 46))
    brick = wall & (((yy % 8) == 0) | (((xx + 40 + ((yy // 8) % 2) * 8) % 16) == 0))
    paint(brick, C(22, 25, 36))
    paint(wall & (ph == a - 1) & (yy >= ys), C(44, 50, 68))
    # blood-red banners on the pillars
    for cx in range(-40 + pw // 2, W, P):
        bx = cx + 40 - 40
        ban = (np.abs(xx - bx) < 6) & (yy > 80) & (yy < 128 + (np.abs(xx - bx) < 3) * 6)
        paint(ban, C(108, 24, 32))
        paint(ban & (np.abs(xx - bx) == 5), C(70, 16, 24))
        paint(ban & (yy == 90), C(200, 140, 70))
    blend(np.clip((yy - 120) / 80, 0, 1) * 0.35 * np.clip(noise2(28, 5) * 1.6 - 0.3, 0, 1), (86, 62, 82))
    # near: hanging chains and a chandelier silhouette
    for cx in (96, 300):
        paint((xx == cx) & (yy < 40) & ((yy % 3) != 0), C(8, 9, 14))
        ring = (np.abs(np.hypot((xx - cx) / 3.0, yy - 44) - 7) < 0.8) | ((yy == 44) & (np.abs(xx - cx) < 22))
        paint(ring, C(8, 9, 14))
        for d in (-20, -10, 0, 10, 20):
            paint((xx == cx + d) & (yy >= 39) & (yy < 44), C(232, 234, 240) if d % 20 == 0 else C(200, 140, 70))
            blend(np.clip(1 - np.hypot(xx - cx - d, yy - 38) / 9, 0, 1) * 0.35, (200, 140, 70))


def backdrop_crypt():
    vgrad([(0, (8, 9, 14)), (0.6, (18, 26, 32)), (1, (24, 34, 40))])

    def cave_layer(seed, ceil, floor_, amp, col, fogc, fog):
        top = ceil + (noise1(14, seed) * amp + noise1(60, seed + 1) * amp * 0.4)
        bot = floor_ - (noise1(10, seed + 2) * amp + noise1(50, seed + 3) * amp * 0.4)
        # stalactites / stalagmites
        sx = rng.choice(W, 18, replace=False)
        m = (yy < top[None, :]) | (yy > bot[None, :])
        for x in sx:
            L, wd = rng.integers(8, 34), rng.integers(3, 8)
            m |= (yy < top[x] + L * (1 - np.abs(xx - x) / wd)) & (np.abs(xx - x) < wd)
            m |= (yy > bot[x] - L * 0.6 * (1 - np.abs(xx - x) / wd)) & (np.abs(xx - x) < wd)
        paint(m, C(*col))
        blend(fog, fogc)
        return m

    cave_layer(21, 20, 170, 30, (22, 30, 38), (30, 66, 70), 0.18)
    # glowing crystals in the far wall
    for _ in range(7):
        x, y = rng.integers(0, W), rng.integers(40, 150)
        g = np.clip(1 - np.hypot(xx - x, yy - y) / 16, 0, 1)
        blend(g * 0.35, (52, 110, 112))
        cr = (np.abs(xx - x) < 2 - np.abs(yy - y) * 0.3) & (np.abs(yy - y) < 6)
        paint(cr, C(110, 190, 190))
        paint((xx == x) & (yy == y - 2), C(190, 240, 236))
    # thin underground waterfall
    wf = (np.abs(xx - 250 - np.sin(yy * 0.2)) < 2) & (yy > 30) & (yy < 170)
    paint(wf, C(52, 110, 112), hard=False)
    paint(wf & ((yy + xx) % 7 == 0), C(110, 190, 190))
    cave_layer(33, 8, 186, 22, (14, 18, 24), (20, 40, 44), 0.12)
    # rock columns joining ceiling and floor
    for cx in (60, 200, 330):
        wcol = 10 + 4 * np.sin(yy / 20.0 + cx)
        col = np.abs(xx - cx) < wcol
        paint(col, C(14, 16, 24))
        paint(col & (np.abs(xx - cx - wcol + 1) < 1), C(30, 66, 70))
    blend(np.clip((yy - 130) / 60, 0, 1) * 0.3 * np.clip(noise2(24, 9) * 1.6 - 0.3, 0, 1), (30, 66, 70))
    # near hanging roots
    for x in rng.choice(W, 10, replace=False):
        L = rng.integers(10, 40)
        cx = x
        for y in range(0, L):
            cx += rng.integers(-1, 2) * (rng.random() < 0.3)
            paint((xx == cx % W) & (yy == y), C(8, 9, 14))
    # floating spores
    for _ in range(60):
        x, y = rng.integers(0, W), rng.integers(10, 180)
        paint((xx == x) & (yy == y), C(110, 190, 190))


def backdrop_meadow():
    vgrad([(0, (22, 25, 40)), (0.35, (60, 67, 96)), (0.62, (122, 104, 130)), (0.8, (210, 170, 175)), (1, (222, 190, 190))])
    # soft pale sun haze low on the horizon (no moon)
    blend(np.clip(1 - np.hypot((xx - 120) / 1.6, yy - 140) / 120, 0, 1) * 0.45, (240, 200, 190))
    # layered pixel clouds
    for k, (cy, col, a) in enumerate(((40, (86, 88, 120), 0.9), (70, (150, 130, 160), 0.85), (100, (210, 180, 190), 0.8))):
        edge = cy + noise1(18, 40 + k) * 18 + noise1(70, 50 + k) * 6
        thick = np.clip(noise1(6, 70 + k) - 0.3, 0, 1) * 70 * (0.6 + noise1(40, 60 + k) * 0.4)
        top = (edge - thick).astype(int)
        band = (yy > top[None, :]) & (yy < edge[None, :] + 4) & (thick[None, :] > 2)
        blend(band * a, col)
        paint(band & (yy == top[None, :] + 1), C(232, 234, 240), hard=False)
    # far mountains with the castle on top (the player's goal)
    ridge = 128 - noise1(5, 81) * 40 - noise1(30, 82) * 8
    paint(yy > ridge[None, :], C(104, 112, 134), hard=False)
    cx, base = 300, int(ridge[300])
    for dx, wd, ht, roof in ((-14, 8, 34, 12), (-4, 10, 50, 16), (8, 7, 28, 10), (16, 6, 20, 8)):
        x = cx + dx
        body = (xx >= x) & (xx < x + wd) & (yy > base - ht) & (yy <= base + 2)
        r = (yy <= base - ht) & (yy > base - ht - roof) & (np.abs(xx - x - wd / 2) < (yy - (base - ht - roof)) / roof * (wd / 2 + 1))
        paint(body | r, C(80, 88, 110))
        paint((xx == x + wd // 2) & (yy > base - ht + 4) & (yy < base - ht + 8), C(240, 170, 160))
    blend(np.clip((yy - 100) / 80, 0, 1) * 0.25, (210, 180, 190))
    # mid hills with dark tree lines
    hill = 150 - noise1(4, 91) * 26 - noise1(25, 92) * 5
    m = yy > hill[None, :]
    paint(m, C(74, 104, 78), hard=False)
    for x in rng.choice(W, 26, replace=False):
        hy = hill[x]
        tree = (np.abs(xx - x) < (yy - (hy - 18)) * 0.28) & (yy > hy - 18) & (yy < hy + 4)
        paint(tree, C(52, 78, 62))
    blend(np.clip((yy - 120) / 70, 0, 1) * 0.3 * (yy < 170), (150, 130, 160))
    # near meadow: tall grass, lilies drifting petals
    near = 176 - noise1(8, 95) * 10
    paint(yy > near[None, :], C(36, 54, 48))
    for x in range(0, W, 2):
        L = int(rng.integers(3, 12))
        paint((xx == x) & (yy > near[x] - L) & (yy <= near[x]), C(36, 54, 48))
    for _ in range(18):
        x = int(rng.integers(0, W))
        y = int(near[x] - rng.integers(4, 14))
        paint((np.abs(xx - x) <= 1) & (yy == y) | (xx == x) & (yy == y - 1), C(232, 234, 240))
        paint((xx == x) & (yy > y) & (yy <= near[x]), C(52, 78, 62))
    for _ in range(40):
        x, y = rng.integers(0, W), rng.integers(20, 170)
        paint((xx == x) & (yy == y), C(240, 170, 160) if rng.random() < 0.5 else C(232, 234, 240))


# ================================================================== TILES
def depth_from_top(mask):
    d = np.zeros_like(mask, np.int32)
    run = np.zeros(W, np.int32)
    for y in range(H):
        run = np.where(mask[y], run + 1, 0)
        d[y] = run
    return d


def depth_from_side(mask):
    """Distance to the nearest empty pixel on the left or right."""
    l = np.zeros_like(mask, np.int32)
    r = np.zeros_like(mask, np.int32)
    run = np.zeros(H, np.int32)
    for x in range(W):
        run = np.where(mask[:, x], run + 1, 0)
        l[:, x] = run
    run = np.zeros(H, np.int32)
    for x in range(W - 1, -1, -1):
        run = np.where(mask[:, x], run + 1, 0)
        r[:, x] = run
    return np.minimum(l, r)


def tiles_castle():
    d = depth_from_top(solid)
    side = depth_from_side(solid)
    bh, bw = 9, 18
    row = yy // bh
    bx = (xx + (row % 2) * (bw // 2)) // bw
    face = [C(60, 67, 88), C(54, 60, 80), C(66, 72, 92), C(48, 54, 74)]
    var = (h(bx, row, 3) * 4).astype(int)
    for i, c in enumerate(face):
        paint(solid & (var == i), c)
    mortar = solid & (((yy % bh) == 0) | (((xx + (row % 2) * (bw // 2)) % bw) == 0))
    paint(mortar, C(22, 25, 36))
    hl = solid & (((yy % bh) == 1) & ~mortar)
    paint(hl, C(80, 88, 110))
    chip = solid & (h(xx // 3, yy // 3, 9) > 0.93) & ~mortar
    paint(chip, C(32, 36, 50))
    # cut-stone cornice on every top edge, shadowed under it
    paint(solid & (d >= 1) & (d <= 4), C(104, 112, 134))
    paint(solid & (d == 1), C(164, 170, 188))
    paint(solid & (d == 5), C(32, 36, 50))
    paint(solid & (d == 6), C(44, 50, 68))
    paint(solid & (side <= 2) & (d > 4), C(44, 50, 68))
    # a red runner carpet along the floor top
    carpet = solid & (d >= 1) & (d <= 2) & (yy > FLOOR_Y - 2) & (xx > 10) & (xx < spike_x[0] - 6)
    paint(carpet, C(108, 24, 32))
    paint(carpet & (d == 1), C(148, 34, 40))
    # one-way platforms: oak beams on iron brackets
    pd = depth_from_top(plat)
    paint(plat, C(62, 44, 42))
    paint(plat & (pd == 1), C(120, 70, 40))
    paint(plat & (pd == 2), C(92, 66, 56))
    paint(plat & ((xx % 22) == 0), C(40, 28, 30))
    paint(plat & (pd == T // 2), C(40, 28, 30))
    for y0 in np.unique(np.where(plat.any(1))[0]):
        pass
    labels = [(40, 112, 4), (150, 82, 5), (238, 122, 3)]
    for px, py, pw in labels:
        for bxp in (px + 6, px + pw * T - 8):
            br = (yy >= py + T // 2) & (yy < py + T // 2 + 10) & (xx >= bxp) & (xx < bxp + 3 + (py + T // 2 + 10 - yy) // 3)
            br &= (xx - bxp) <= (py + T // 2 + 10 - yy)
            paint(br, C(14, 16, 24))
        paint((xx >= px - 2) & (xx < px + pw * T + 2) & (yy == py), C(200, 140, 70))
        img[(yy == py) & ((xx % 22) != 3)] = img[(yy == py) & ((xx % 22) != 3)]
    # iron spikes
    for x in range(spike_x[0], spike_x[1], 6):
        sp = (np.abs(xx - x - 3) < (FLOOR_Y + 1 - yy) * 0.25 + 0.01) & (yy > FLOOR_Y - 12) & (yy <= FLOOR_Y)
        sp = (np.abs(xx - x - 3) * 4 <= (yy - (FLOOR_Y - 12))) & (yy <= FLOOR_Y)
        paint(sp, C(32, 36, 50))
        paint(sp & (xx == x + 3), C(132, 140, 160))
        paint((xx == x + 3) & (yy == FLOOR_Y - 12), C(148, 34, 40))


def tiles_crypt():
    d = depth_from_top(solid)
    side = depth_from_side(solid)
    # rough fractured rock: noise cells with dark cracks
    n = noise2(16, 41) * 0.8 + noise2(6, 42) * 0.2
    q = (n * 5).astype(int)
    rock = [C(22, 30, 38), C(30, 38, 50), C(40, 48, 60), C(32, 40, 52), C(26, 34, 44)]
    for i, c in enumerate(rock):
        paint(solid & (q == i), c)
    crack = solid & (np.abs(np.mod(noise2(20, 43) * 4, 1) - 0.5) < 0.025)
    paint(crack, C(8, 9, 14))
    paint(solid & (h(xx // 2, yy // 2, 4) > 0.97), C(60, 67, 88))
    # uneven top lip with teal moss and lighter worn rock
    lip = solid & (d <= 3)
    paint(lip, C(60, 67, 88))
    paint(solid & (d == 1), C(80, 88, 110))
    moss = solid & (d <= 2) & (noise1(40, 44)[None, :] > 0.5)
    paint(moss, C(36, 54, 48))
    paint(moss & (d == 1) & (xx % 3 == 0), C(64, 90, 76))
    paint(solid & (side <= 2) & (d > 3), C(14, 16, 24))
    # rounded top corners
    # platforms: broken rock ledges with stalactites under them
    pd = depth_from_top(plat)
    paint(plat, C(30, 38, 50))
    paint(plat & (pd <= 2), C(60, 67, 88))
    paint(plat & (pd == 1), C(80, 88, 110))
    for px, py, pw in ((40, 112, 4), (150, 82, 5), (238, 122, 3)):
        for k in range(pw * 3):
            x = px + 2 + k * 6 + int(rng.integers(-1, 2))
            L = int(rng.integers(3, 11))
            st = (yy >= py + T // 2) & (yy < py + T // 2 + L) & (np.abs(xx - x) * L <= (py + T // 2 + L - yy) * 2)
            paint(st, C(22, 30, 38))
        # a glowing crystal on the ledge
        x = px + pw * T // 2
        paint((np.abs(xx - x) <= 1) & (yy >= py - 6) & (yy < py), C(110, 190, 190))
        paint((xx == x) & (yy == py - 7), C(190, 240, 236))
        blend(np.clip(1 - np.hypot(xx - x, yy - py + 4) / 12, 0, 1) * 0.3 * ~solid, (52, 110, 112))
    # stalagmite / crystal spikes
    for x in range(spike_x[0], spike_x[1], 6):
        hgt = 9 + (x // 6) % 3 * 2
        sp = (np.abs(xx - x - 3) * 3 <= (yy - (FLOOR_Y - hgt))) & (yy <= FLOOR_Y)
        paint(sp, C(30, 66, 70))
        paint(sp & (xx == x + 2), C(110, 190, 190))
        paint((xx == x + 3) & (yy == FLOOR_Y - hgt), C(190, 240, 236))


def tiles_meadow():
    d = depth_from_top(solid)
    side = depth_from_side(solid)
    # dark earth with embedded stones and roots
    n = noise2(8, 51)
    paint(solid, C(46, 36, 40))
    paint(solid & (n > 0.55), C(58, 44, 62))
    for _ in range(40):
        x, y = rng.integers(0, W), rng.integers(FLOOR_Y + 8, H)
        st = solid & (((xx - x) / 4.0) ** 2 + ((yy - y) / 2.6) ** 2 < 1)
        paint(st, C(80, 88, 110))
        paint(st & (((xx - x) / 4.0) ** 2 + ((yy - y + 1) / 2.6) ** 2 >= 1), C(104, 112, 134))
    roots = solid & (np.abs(np.mod(noise2(12, 52) * 5, 1) - 0.5) < 0.04) & (d > 6)
    paint(roots, C(70, 54, 54))
    # grass cap: thick turf, blades above the surface, white lilies and red petals
    paint(solid & (d <= 5), C(52, 78, 62))
    paint(solid & (d <= 2), C(74, 104, 78))
    paint(solid & (d == 1) & (xx % 2 == 0), C(104, 134, 96))
    paint(solid & (d == 6) & (h(xx, 0, 7) > 0.4), C(52, 78, 62))
    tops = np.where(solid & (d == 1))
    for y, x in zip(*tops):
        if h(x, y, 8) > 0.45:
            L = 1 + int(h(x, y, 9) * 5)
            img[max(0, y - L):y, x] = C(74, 104, 78) if h(x, y, 2) > 0.4 else C(104, 134, 96)
            soft[max(0, y - L):y, x] = False
    for _ in range(14):
        i = rng.integers(0, len(tops[0]))
        y, x = tops[0][i], tops[1][i]
        if spike_x[0] - 4 < x < spike_x[1] + 4:
            continue
        img[y - 5:y, x] = C(52, 78, 62)
        img[y - 7, x - 1:x + 2] = C(232, 234, 240)
        img[y - 8, x] = C(232, 234, 240)
        img[y - 6, x] = C(210, 180, 190)
        soft[y - 8:y, x - 1:x + 2] = False
    paint(solid & (side <= 2) & (d > 5), C(36, 30, 34) if False else C(46, 36, 40))
    # platforms: old ruined stone slabs overgrown with grass and hanging ivy
    pd = depth_from_top(plat)
    paint(plat, C(80, 88, 110))
    paint(plat & ((xx % 18) == 0), C(44, 50, 68))
    paint(plat & (pd == T // 2), C(44, 50, 68))
    paint(plat & (pd <= 2), C(74, 104, 78))
    paint(plat & (pd == 1) & (xx % 2 == 1), C(104, 134, 96))
    for px, py, pw in ((40, 112, 4), (150, 82, 5), (238, 122, 3)):
        for k in range(pw * 2):
            x = px + 3 + k * 9 + int(rng.integers(-2, 3))
            L = int(rng.integers(4, 18))
            cx = x
            for y in range(py + T // 2, py + T // 2 + L):
                cx += int(rng.integers(-1, 2)) * (rng.random() < 0.25)
                img[y, cx] = C(52, 78, 62)
                soft[y, cx] = False
            img[py + T // 2 + L - 1, cx] = C(74, 104, 78)
    # thorn brambles instead of spikes
    for x in range(spike_x[0], spike_x[1], 4):
        hgt = 8 + int(h(x, 1, 3) * 6)
        for y in range(FLOOR_Y - hgt, FLOOR_Y + 1):
            ox = int(np.sin(y * 0.9 + x) * 2)
            img[y, x + ox] = C(46, 36, 40)
            soft[y, x + ox] = False
            if y % 3 == 0:
                img[y, x + ox + (1 if (y // 3) % 2 else -1)] = C(148, 34, 40)
        img[FLOOR_Y - hgt, x] = C(190, 60, 62)


# ================================================================== player silhouette for scale
def player(x, y):
    """A small cloaked swordsman, dark with a red scarf (stand-in, not the game sprite)."""
    fig = [
        "....##....",
        "...####...",
        "...####...",
        "..rrrr....",
        "..######..",
        ".########.",
        ".########w",
        "..######.w",
        "..######.w",
        "..######.w",
        "...####..w",
        "...#..#...",
        "...#..#...",
        "...#..#...",
        "..##..##..",
    ]
    for j, rowp in enumerate(fig):
        for i, c in enumerate(rowp):
            for a in range(2):
                for b in range(2):
                    X, Y = x + i * 2 + a, y + j * 2 + b
                    if c == "#":
                        img[Y, X] = C(14, 16, 24)
                    elif c == "r":
                        img[Y, X] = C(190, 60, 62)
                    elif c == "w":
                        img[Y, X] = C(198, 204, 216)
                    else:
                        continue
                    soft[Y, X] = False
    # pale rim light on the back edge, like the lit 3D hero in game
    for j, rowp in enumerate(fig):
        i = rowp.find("#")
        if i >= 0:
            img[y + j * 2:y + j * 2 + 2, x + i * 2] = C(104, 112, 134)


{"castle": backdrop_castle, "crypt": backdrop_crypt, "meadow": backdrop_meadow}[zone]()
{"castle": tiles_castle, "crypt": tiles_crypt, "meadow": tiles_meadow}[zone]()
player(70, FLOOR_Y - 30)


def snap(rgb, dith, pal):
    flat = rgb.reshape(-1, 3)
    dd = ((flat[:, None, :] - pal[None, :, :]) ** 2).sum(-1)
    order = np.argsort(dd, axis=1)
    a, b = order[:, 0], order[:, 1]
    da, db = np.sqrt(dd[np.arange(len(a)), a]), np.sqrt(dd[np.arange(len(b)), b])
    frac = da / np.maximum(da + db, 1e-6)
    pick = np.where(dith.reshape(-1) < frac, b, a)
    return pal[pick].reshape(rgb.shape)


final = np.where(soft[..., None], snap(img, dither, PAL), snap(img, np.ones((H, W)), PAL))
Image.fromarray(final.astype(np.uint8), "RGB").resize((W * S, H * S), Image.NEAREST).save(out)
print(zone, (W * S, H * S), "->", out)
