"""In-game background concept (the scene behind the play field) in the main menu's mood, no characters: a dark moonless night (MOON=1: a huge blood moon) behind ruined gothic spires in layered
fog, a broken brick wall with pointed-arch windows the moon shows through, hanging vines, white lilies along a stone
ledge, light shafts and drifting motes.

Painted at 384 x 216 in the key art's fixed palette (cold blue-greys, a crimson ramp, dusky violet, lily whites) and
scaled 5x with nearest neighbour (1920 x 1080). Sky, fog and glow are ordered-dithered between palette colours.
Run with Blender's bundled Python (PIL + numpy):  python make_background.py <out.png> [seed]
"""
import os
import sys
import numpy as np
from PIL import Image

out = sys.argv[1]
seed = int(sys.argv[2]) if len(sys.argv) > 2 else 11
W, H = 384, 216
S = int(os.environ.get("SCALE", "5"))   # SCALE=1: native pixels (the in-game boss arena backdrop)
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
], np.float32)

img = np.zeros((H, W, 3), np.float32)
soft = np.ones((H, W), bool)


def noise1(n, cells, s):
    g = np.random.default_rng(s).random(cells + 2)
    x = np.linspace(0, cells, n)
    i = x.astype(int)
    f = x - i
    f = f * f * (3 - 2 * f)
    return g[i] * (1 - f) + g[i + 1] * f


def noise2(cell, s):
    g = np.random.default_rng(s).random((H // cell + 2, W // cell + 2)).astype(np.float32)
    im = Image.fromarray((g * 255).astype(np.uint8)).resize((W + cell * 2, H + cell * 2), Image.BICUBIC)
    return np.asarray(im, np.float32)[:H, :W] / 255.0


def paint(mask, color, hard=True):
    img[mask] = color
    if hard:
        soft[mask] = False


def blend(amount, color):
    a = np.clip(amount, 0, 1)[..., None]
    img[:] = img * (1 - a) + C(*color) * a


# ---------------------------------------------------------------- sky: deep blue-black, warmer near the moon
# MOON=1 brings back the blood moon (glow, cloud bands, light shafts); the default is a moonless dark night.
MOON = os.environ.get("MOON", "0") == "1"
MX, MY, MR = 252, 74, 58
d = np.hypot(xx - MX, (yy - MY) * 1.1)
t = yy / H
img[:] = C(10, 11, 18) * (1 - t[..., None]) + C(26, 24, 38) * t[..., None]
if MOON:
    blend(np.clip(1 - d / 190, 0, 1) ** 2 * 0.85, (86, 30, 40))
    blend(np.clip(1 - d / 110, 0, 1) ** 2 * 0.7, (150, 40, 46))

# stars
for _ in range(90):
    x, y = rng.integers(0, W), rng.integers(0, 120)
    if not MOON or np.hypot(x - MX, y - MY) > MR + 14:
        img[y, x] = PALETTE[rng.choice([8, 9, 10])]
        soft[y, x] = False

# ---------------------------------------------------------------- blood moon with maria and cloud bands
if MOON:
    moon = d < MR
    md = noise2(9, 3) * 0.6 + noise2(4, 4) * 0.4
    mcol = np.where((md > 0.58)[..., None], C(150, 36, 42), C(208, 78, 72))
    mcol = np.where((md < 0.33)[..., None], C(232, 128, 116), mcol)
    limb = np.clip((d - MR * 0.72) / (MR * 0.28), 0, 1)[..., None]
    mcol = mcol * (1 - limb * 0.45) + C(108, 24, 32) * limb * 0.45
    img[moon] = mcol[moon]
    for by, th in ((MY - 14, 2), (MY + 6, 3), (MY + 24, 2)):
        band = (np.abs(yy - by - noise1(W, 12, by)[None, :] * 6) < th) & (np.abs(xx - MX) < MR + 40)
        band &= (noise2(6, by) > 0.35) & moon
        blend(band * 0.75, (70, 24, 34))

    # ---------------------------------------------------------------- light shafts from the moon (down-left)
    ang = np.arctan2(yy - MY, xx - MX)
    rays = (np.sin(ang * 23.0 + 1.3) > 0.82) & (yy > MY) & (xx < MX)
    blend(rays * np.clip(1 - d / 330, 0, 1) * 0.22, (240, 170, 160))


# ---------------------------------------------------------------- ruined spires in three fog layers
def spire_layer(base_y, n, hmin, hmax, col, fog, s):
    r = np.random.default_rng(s)
    mask = np.zeros((H, W), bool)
    x = r.integers(-20, 10)
    while x < W + 20:
        w = r.integers(10, 26)
        h = r.integers(hmin, hmax)
        top = base_y - h
        body = (xx >= x) & (xx < x + w) & (yy >= top)
        roof_h = r.integers(8, 26)
        cx = x + w / 2
        roof = (yy >= top - roof_h) & (yy < top) & (np.abs(xx - cx) < (yy - (top - roof_h)) / roof_h * (w / 2 + 1))
        if r.random() < 0.35:   # broken: jagged bite out of the top
            roof &= ~((yy < top - roof_h * 0.4) & (xx > cx - 1))
        mask |= body | roof
        if r.random() < 0.6:    # pinnacle needles
            for k in (-1, 1):
                px = int(cx + k * (w / 2 - 1))
                mask |= (xx == px) & (yy >= top - roof_h // 2 - 6) & (yy < top)
        x += w + r.integers(4, 30)
    mask &= yy < base_y + 80
    paint(mask, C(*col), hard=False)
    # windows lit with moonlight on the nearest layers
    return mask


spire_layer(150, 8, 40, 90, (52, 44, 64), 0, 21)
blend(np.clip((yy - 90) / 90, 0, 1) * 0.55, (86, 62, 82))           # violet fog
spire_layer(165, 7, 30, 70, (34, 34, 50), 0, 22)
blend(np.clip((yy - 120) / 70, 0, 1) * 0.5 * (noise2(16, 7) * 0.6 + 0.6), (58, 44, 62))
spire_layer(185, 6, 20, 55, (20, 22, 32), 0, 23)
blend(np.clip((yy - 150) / 60, 0, 1) * 0.45, (60, 67, 88))

# ---------------------------------------------------------------- broken brick wall with pointed-arch windows
# a ruin: tall on the left, crumbling away toward the moon, a broken stub on the far right
xs = np.arange(W)
profile = np.interp(xs, [0, 120, 170, 215, 330, 350, 384], [18, 26, 60, 132, 140, 96, 90])
WALL_TOP = profile + (noise1(W, 40, 31) - 0.5) * 18 + (np.random.default_rng(32).random(W) < 0.2) * 4
wall = yy >= WALL_TOP[None, :]
wall &= ~(xx < 0)
# arches the moon shows through
arches = np.zeros((H, W), bool)
for ax, aw, atop in ((62, 42, 50), (138, 46, 70)):
    ah = 150 - atop
    inner = (np.abs(xx - ax) < aw / 2) & (yy > atop + aw * 0.45) & (yy < 168)
    # pointed arch top: intersection of two circles
    r_ = aw * 0.78
    c1 = np.hypot(xx - (ax - aw / 2 + r_), yy - (atop + aw * 0.45)) < r_
    c2 = np.hypot(xx - (ax + aw / 2 - r_), yy - (atop + aw * 0.45)) < r_
    pointed = c1 & c2 & (yy <= atop + aw * 0.45)
    arches |= inner | pointed
# big ragged hole on the right
hole = (noise2(10, 41) > 0.66) & (xx > 20) & (xx < 110) & (yy < 60)
wall &= ~arches & ~hole
brick_row = (yy // 5) % 2
mortar = ((yy % 5) == 0) | (((xx + brick_row * 6) % 12) == 0)
wcol = np.where(mortar[..., None], C(14, 16, 24), C(32, 36, 50))
var = noise2(3, 51)
wcol = np.where((var > 0.68)[..., None] & ~mortar[..., None], C(44, 50, 68), wcol)
wcol = np.where((var < 0.22)[..., None] & ~mortar[..., None], C(22, 25, 36), wcol)
# moon light on the wall: rose rim along arch edges facing the moon
edge = arches & ~np.roll(arches, 1, axis=1)
img[wall] = wcol[wall]
soft[wall] = False
rim = wall & (np.roll(arches, -1, axis=1) | np.roll(arches, 1, axis=0)) & (xx < MX + 60)
paint(rim, C(148, 34, 40) if MOON else C(44, 50, 68))
# wall shading: darker toward the bottom and left
shade = wall * np.clip((yy - 60) / 160 + (1 - xx / W) * 0.25, 0, 0.6)
blend(shade, (8, 9, 14))
# window stone frames
frame = arches & (np.roll(~arches, 2, axis=1) | np.roll(~arches, -2, axis=1) | np.roll(~arches, 2, axis=0)) & ~(yy > 160)
paint(frame & ~wall, C(60, 67, 88))
# mullion in the middle arch
paint((np.abs(xx - 138) < 1.5) & (yy > 80) & (yy < 168) & arches, C(44, 50, 68))

# ---------------------------------------------------------------- vines hanging from the wall top
for k in range(26):
    vx = rng.integers(0, W)
    vy = int(WALL_TOP[vx]) + 1
    length = rng.integers(14, 70)
    x = float(vx)
    for y in range(vy, min(H - 30, vy + length)):
        x += rng.normal(0, 0.35)
        xi = int(np.clip(x, 0, W - 1))
        img[y, xi] = PALETTE[22] if rng.random() < 0.7 else PALETTE[23]
        soft[y, xi] = False
        if rng.random() < 0.28:
            lx = int(np.clip(xi + rng.choice([-1, 1]), 0, W - 1))
            img[y, lx] = PALETTE[23]
            soft[y, lx] = False

# ---------------------------------------------------------------- ground: stone ledge, grass, lilies
GROUND = 178
ledge = yy >= GROUND + (noise1(W, 30, 61) * 3).astype(int)[None, :]
paint(ledge, C(14, 16, 24))
paint(ledge & (yy < GROUND + 3), C(32, 36, 50))
paint((yy == GROUND + 3) & ledge, C(148, 34, 40))         # thin moon-red lip, like the menu's floor line
lower = yy >= GROUND + 14
pave = lower & ((((xx + ((yy // 6) % 2) * 9) % 18) == 0) | (yy % 6 == 0))
paint(pave, C(22, 25, 36))
# grass tufts
for x in range(0, W, 2):
    h = rng.integers(1, 6)
    y0 = GROUND + 1
    for y in range(y0 - h, y0):
        img[y, x] = PALETTE[22]
        soft[y, x] = False


def lily(x, y, big=False):
    stem = rng.integers(5, 11) if big else rng.integers(3, 7)
    for i in range(stem):
        img[y - i, x] = PALETTE[23]
        soft[y - i, x] = False
    top = y - stem
    petals = [(0, 0), (-1, 0), (1, 0), (0, -1), (-2, 1), (2, 1)] if big else [(0, 0), (-1, 0), (1, 0), (0, -1)]
    for dx, dy in petals:
        px, py = x + dx, top + dy
        if 0 <= px < W and 0 <= py < H:
            img[py, px] = PALETTE[11] if dy <= 0 else PALETTE[10]
            soft[py, px] = False
    if big and 0 <= top + 1 < H:
        img[top + 1, x] = PALETTE[18]


for _ in range(70):
    lily(int(rng.integers(2, W - 2)), GROUND + 1, big=rng.random() < 0.3)

# ---------------------------------------------------------------- foreground: dark framing branch and ground fog
FG = 200
fg = yy >= FG + (noise1(W, 6, 71) * 8).astype(int)[None, :]
paint(fg, C(8, 9, 14))
for _ in range(14):
    lily(int(rng.integers(2, W - 2)), int(rng.integers(FG + 6, H - 2)), big=True)
blend((np.clip((yy - 150) / 40, 0, 1) * np.clip(noise2(20, 81) * 1.4 - 0.3, 0, 1) * 0.35) * (yy < GROUND + 2), (122, 88, 108))

# drifting motes / ash catching the moon light
for _ in range(60):
    x, y = rng.integers(0, W), rng.integers(10, GROUND)
    img[y, x] = PALETTE[rng.choice([17, 18, 10])]
    soft[y, x] = False

# edges darken a little (vignette) so the gameplay in the middle reads first
blend(np.clip(np.abs(xx - W / 2) / (W / 2) - 0.55, 0, 1) * 0.6, (8, 9, 14))


# ---------------------------------------------------------------- snap to the palette (dither soft areas)
def snap(rgb, dith):
    flat = rgb.reshape(-1, 3)
    dd = ((flat[:, None, :] - PALETTE[None, :, :]) ** 2).sum(-1)
    order = np.argsort(dd, axis=1)
    a, b = order[:, 0], order[:, 1]
    da, db = np.sqrt(dd[np.arange(len(a)), a]), np.sqrt(dd[np.arange(len(b)), b])
    frac = da / np.maximum(da + db, 1e-6)
    pick = np.where(dith.reshape(-1) < frac * 1.0, b, a)
    return PALETTE[pick].reshape(rgb.shape)


hard_px = snap(img, np.ones((H, W)))
soft_px = snap(img, dither)
final = np.where(soft[..., None], soft_px, hard_px)
Image.fromarray(final.astype(np.uint8), "RGB").resize((W * S, H * S), Image.NEAREST).save(out)
print("background", (W * S, H * S), "->", out)
