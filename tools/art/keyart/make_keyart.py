"""Main-menu key art (pixel art, a melancholic gothic mood): the Reaper and the Ronin on a broken stone ledge among
white lilies, ruined cathedral spires in layered fog, light shafts from a huge blood moon, drifting motes.

Painted at 384 x 216 in one fixed palette (cold blue-greys, a crimson ramp for the moon and the accents, pale lily
whites) and scaled 5x with nearest neighbour (1920 x 1080). Fog, sky, moon glow and light shafts are ordered-dithered
between palette colours; silhouettes are flat. The heroes are rendered from the game's own rigged 3D models by
render_hero.py (KEYART_MOOD=gothic: pale rose rim from the moon, cold fill), reduced, snapped to the palette and
outlined. The left third dissolves into the menu's dark ground (title and menu bars).
Run with Blender's bundled Python (PIL + numpy):
    python make_keyart.py <reaper render.png> <ronin render.png> <out.png>
"""
import sys
import numpy as np
from PIL import Image

reaper_png, ronin_png, out = sys.argv[1], sys.argv[2], sys.argv[3]
W, H = 384, 216
S = 5
rng = np.random.default_rng(8)
BAYER = np.array([[0, 8, 2, 10], [12, 4, 14, 6], [3, 11, 1, 9], [15, 7, 13, 5]], np.float32) / 16.0
yy, xx = np.mgrid[0:H, 0:W]
dither = BAYER[yy % 4, xx % 4]
C = lambda *c: np.array(c, np.float32)

PALETTE = np.array([
    # cold night ramp
    (8, 9, 14), (14, 16, 24), (22, 25, 36), (32, 36, 50), (44, 50, 68), (60, 67, 88), (80, 88, 110),
    (104, 112, 134), (132, 140, 160), (164, 170, 188), (198, 204, 216), (232, 234, 240),
    # blood moon / accents
    (40, 10, 16), (70, 16, 24), (108, 24, 32), (148, 34, 40), (190, 60, 62), (222, 110, 106), (240, 170, 160),
    # dusky violet (moon-lit fog)
    (58, 44, 62), (86, 62, 82), (122, 88, 108),
    # skin, stems, glint
    (96, 72, 72), (150, 116, 110), (206, 170, 160), (36, 54, 48), (64, 90, 76), (120, 200, 220),
], np.float32)
INK = PALETTE[0]

img = np.zeros((H, W, 3), np.float32)
soft = np.ones((H, W), bool)   # pixels dithered when snapped to the palette


def noise1(n, cells, seed):
    g = np.random.default_rng(seed).random(cells + 3)
    x = np.linspace(0, cells, n)
    i = np.floor(x).astype(int)
    f = x - i
    f = f * f * (3 - 2 * f)
    return g[i] * (1 - f) + g[i + 1] * f


def noise2(cell, seed):
    g = np.random.default_rng(seed).random((H // cell + 3, W // cell + 3)).astype(np.float32)
    im = Image.fromarray((g * 255).astype(np.uint8)).resize(((W // cell + 3) * cell, (H // cell + 3) * cell), Image.BICUBIC)
    return np.asarray(im, np.float32)[:H, :W] / 255.0


def paint(mask, color):
    """Flat fill (no dithering)."""
    global img
    img = np.where(mask[..., None], np.asarray(color, np.float32), img)
    soft[mask] = False


def blend(mask_amount, color):
    """Soft overlay (dithered later): mask_amount 0..1 per pixel."""
    global img
    k = np.clip(mask_amount, 0, 1)[..., None]
    img = img * (1 - k) + np.asarray(color, np.float32) * k


def snap(rgb, dith=None):
    x = rgb.astype(np.float32)
    if dith is not None:
        x = x + ((dith - 0.5) * 18)[..., None]
    out = np.empty_like(x)
    for r0 in range(0, x.shape[0], 54):      # in strips: keeps the distance table small
        d = ((x[r0:r0 + 54, ..., None, :] - PALETTE) ** 2).sum(-1)
        out[r0:r0 + 54] = PALETTE[d.argmin(-1)]
    return out


# --- Sky: deep night blue at the top, pale fog toward the horizon. ----------------------------------------------
t = np.clip(yy / 175.0, 0, 1)
stops = [(0.0, C(9, 10, 17)), (0.3, C(22, 25, 38)), (0.62, C(48, 52, 72)), (0.85, C(84, 86, 108)), (1.0, C(112, 114, 134))]
for (t0, c0), (t1, c1) in zip(stops, stops[1:]):
    k = ((t - t0) / (t1 - t0)).clip(0, 1)[..., None]
    img = np.where((t >= t0)[..., None], c0 + (c1 - c0) * k, img)
stars = (rng.random((H, W)) < 0.004) & (yy < 70)
paint(stars, (104, 112, 134))

# --- Blood moon with a wide rose glow that warms the fog around it. ---------------------------------------------
mx, my, mr = 254, 74, 52
d = np.sqrt((xx - mx) ** 2 + (yy - my) ** 2)
glow = np.clip(1 - (d - mr) / 150, 0, 1) ** 2.2 * (d > mr)
blend(glow * 0.6, (108, 30, 44))
disc = d <= mr
nx, ny = (xx - mx) / mr, (yy - my) / mr
nz = np.sqrt(np.clip(1 - nx ** 2 - ny ** 2, 0, 1))
lum = np.clip(0.25 + 0.75 * nz ** 0.8 + 0.15 * (-nx * 0.4 - ny * 0.7), 0, 1)
maria = np.clip((noise2(9, 3) * 0.65 + noise2(4, 4) * 0.35 - 0.5) * 4, 0, 1)
moon = C(70, 16, 24) + (C(226, 104, 96) - C(70, 16, 24)) * (lum * (1 - 0.2 * maria))[..., None]
img = np.where(disc[..., None], moon, img)
paint(disc & (d > mr - 1.5) & (nx + ny < -0.4), (240, 170, 160))

# Thin cloud wisps over the moon (pale violet, soft).
for cy, th, x0, x1, seed in ((64, 2.6, 190, 330, 1), (104, 2.0, 170, 320, 2)):
    u = np.clip((xx - x0) / (x1 - x0), 0, 1)
    thick = th * np.sin(np.pi * u) ** 0.6 * (0.5 + 0.8 * noise1(W, 12, seed)[xx])
    centre = cy + 2 * np.sin(xx / 21.0 + seed)
    band = np.clip(1 - np.abs(yy - centre) / np.maximum(thick, 0.1), 0, 1) * (xx > x0) * (xx < x1)
    blend(band * 0.55, (40, 36, 52))
    lit = band * (np.abs(xx - mx) < mr + 20) * (yy > centre)
    blend(lit * 0.5, (150, 80, 92))

# Light shafts falling from the moon down and to the left.
ang = np.arctan2(yy - my, xx - mx)
rays = (noise1(720, 90, 11)[((ang + np.pi) / (2 * np.pi) * 719).astype(int)] > 0.55)
shaft = rays * (yy > my) * np.clip(1 - d / 260, 0, 1) * (ang > 1.7) * (ang < 2.9)
blend(shaft * 0.3, (170, 110, 130))


# --- Ruined cathedral spires and towers far away, half lost in fog. ----------------------------------------------
def tower(x, w, h, base, roof, col, broken=False, windows=None):
    x0, x1 = x - w // 2, x + w // 2
    top = base - h
    paint((xx >= x0) & (xx <= x1) & (yy >= top) & (yy <= base), col)
    if roof > 0 and not broken:
        tri = (yy < top) & (yy >= top - roof) & (np.abs(xx - x) <= (yy - (top - roof)) * (w / 2) / roof)
        paint(tri, col)
        paint((xx == x) & (yy >= top - roof - 4) & (yy < top - roof), col)       # the finial
    if broken:
        jag = (yy < top) & (yy >= top - 6) & (xx >= x0) & (xx <= x1) & (noise1(W, 60, x)[xx] * 6 > top - yy)
        paint(jag, col)
    if windows:
        for wy in range(top + 6, base - 8, 14):
            paint((np.abs(xx - x) <= 0) & (yy >= wy) & (yy < wy + 6), windows)

far = (74, 80, 102)
base_far = 170
for x, w, h, roof, br in ((112, 10, 58, 22, False), (128, 16, 44, 14, False), (146, 9, 70, 26, False), (162, 14, 40, 0, True),
                          (306, 12, 64, 24, False), (322, 8, 46, 18, False), (342, 18, 52, 0, True), (362, 9, 76, 28, False)):
    tower(x, w, h, base_far, roof, far, br, windows=(122, 88, 108))
# cathedral nave between the spires (pointed gable, rose window)
paint((xx >= 118) & (xx <= 160) & (yy >= 140) & (yy <= base_far), far)
paint((yy < 140) & (yy >= 124) & (np.abs(xx - 139) <= (yy - 124) * 21 / 16), far)
paint(((xx - 139) ** 2 + (yy - 142) ** 2 <= 9) & ((xx - 139) ** 2 + (yy - 142) ** 2 >= 4), (122, 88, 108))
fog1 = np.clip((yy - 120) / 60, 0, 1)
blend(fog1 * 0.55, (96, 98, 120))
soft[(fog1 > 0.05)] = True

# Mid hills with dead trees, then a fog bank.
hill = 176 - 16 * noise1(W, 6, 21) - 6 * noise1(W, 20, 22)
mid = (44, 50, 68)
paint(yy > hill[xx], mid)
for tx in range(40, W, 7):
    if rng.random() < 0.5:
        th = int(rng.integers(8, 22))
        y0 = int(hill[tx])
        paint((xx == tx) & (yy <= y0) & (yy > y0 - th), mid)
        for k in range(3):
            by = y0 - th + 2 + k * 4
            L = int(rng.integers(2, 6))
            dx = 1 if rng.random() < 0.5 else -1
            for j in range(L):
                X, Y = tx + dx * j, by - j // 2
                if 0 <= X < W and 0 <= Y < H:
                    img[Y, X] = mid
                    soft[Y, X] = False
fog2 = np.clip((yy - 160) / 40, 0, 1) * np.clip(0.6 + 0.4 * noise2(16, 23), 0, 1)
blend(fog2 * 0.6, (86, 88, 110))
soft[fog2 > 0.05] = True

# --- A ruined cathedral wall behind the heroes with one tall pointed window: the moon shows through it. ---------
hw, spring = 66, 92                       # half-width of the opening, spring line of its arch
R = hw * 1.25                             # arch radius (two-centred pointed arch)
inside_sides = (np.abs(xx - mx) <= hw) & (yy >= spring)
inside_arch = (yy < spring) & (np.sqrt((xx - (mx - hw + R)) ** 2 + (yy - spring) ** 2) <= R) &               (np.sqrt((xx - (mx + hw - R)) ** 2 + (yy - spring) ** 2) <= R)
opening = inside_sides | inside_arch
# the wall's ruined outline: jagged broken top, crumbling left edge
wall_top = 2 + 16 * noise1(W, 7, 71) + 6 * noise1(W, 30, 72) + np.clip((178 - np.arange(W)) * 2.2, 0, 200)
wall_left = 150 + 14 * noise1(H, 9, 73)[yy]
wall = (yy > wall_top[xx]) & (xx > wall_left) & ~opening
stone = (32, 36, 50)
paint(wall, stone)
# stone courses and joints
course = wall & (((yy % 9) == 0) | (((xx + (yy // 9) * 11) % 22) == 0))
paint(course, (22, 25, 36))
weather = wall & (noise2(5, 74) > 0.66)
paint(weather & ~course, (44, 50, 68))
# the opening's jambs: a moulded frame lit rose by the moon, deep shadow on the far side
dist_in = np.full((H, W), 99.0)
for k in range(1, 5):
    grown = opening.copy()
    grown |= np.roll(opening, k, 0) | np.roll(opening, -k, 0) | np.roll(opening, k, 1) | np.roll(opening, -k, 1)
    dist_in = np.where(wall & grown & (dist_in == 99), k, dist_in)
paint(wall & (dist_in == 1) & (xx < mx), (122, 88, 108))
paint(wall & (dist_in == 1) & (xx >= mx), (14, 16, 24))
paint(wall & (dist_in == 3), (22, 25, 36))
paint(wall & ~np.roll(wall, 1, 0) & (yy < 150), (86, 62, 82))     # moonlit broken top edge
# a broken stone mullion
paint((np.abs(xx - mx) <= 1) & (yy > 150) & (yy < 200), stone)
paint((np.abs(xx - mx) <= 1) & (yy > 147) & (yy <= 150) & (noise1(W, 50, 75)[xx] > 0.3), stone)
# ivy creeping over the wall and down its edges
ivy_m = wall & (noise2(4, 76) > 0.7) & (noise2(13, 77) > 0.55)
paint(ivy_m, (36, 54, 48))
paint(ivy_m & (noise2(2, 78) > 0.7), (64, 90, 76))
for _ in range(9):
    x = int(rng.integers(160, W - 2))
    y0 = int(wall_top[x]) + 1
    for k in range(int(rng.integers(10, 40))):
        X = x + (1 if (k // 5) % 2 else 0)
        if wall[min(H - 1, y0 + k), min(W - 1, X)]:
            img[y0 + k, X] = (36, 54, 48)
            soft[y0 + k, X] = False
        if rng.random() < 0.12:
            img[y0 + k, X] = (148, 34, 40)          # a few blood-red leaves

# --- The stone ledge the heroes stand on, rose rim from the moon, lilies. ---------------------------------------
ledge_top = (198 + 1.2 * np.sin(np.arange(W) / 11.0) + 1.5 * noise1(W, 10, 41)).astype(int)
left_edge = 150 + 10 * noise1(H, 6, 42)[yy]
ledge = (yy > ledge_top[xx]) & (xx > left_edge)
paint(ledge, (14, 16, 24))
blocks = ledge & ((((xx + (yy // 6) * 7) % 16) == 0) | ((yy - 200) % 6 == 0)) & (yy > ledge_top[xx] + 2)
paint(blocks, (8, 9, 14))
rim = ledge & ~np.roll(ledge, 1, axis=0)
paint(rim, (222, 110, 106))
paint(ledge & ~np.roll(ledge, 2, axis=0) & ~rim, (86, 62, 82))
paint(ledge & ~np.roll(ledge, 1, axis=1), (44, 50, 68))


def lily(x, y, big=False):
    """A white lily on a dark stem (stem base at x, y)."""
    h = 6 if big else 4
    for k in range(h):
        img[y - k, x] = (36, 54, 48)
        soft[y - k, x] = False
    if big:
        img[y - 2, x + 1] = (64, 90, 76)
    fy = y - h
    for (dx, dy, c) in ((0, 0, (232, 234, 240)), (-1, 0, (198, 204, 216)), (1, 0, (232, 234, 240)), (-1, -1, (232, 234, 240)),
                        (1, -1, (232, 234, 240)), (0, -1, (164, 170, 188)), (-2, 1, (198, 204, 216)), (2, 1, (198, 204, 216)),
                        (0, 1, (240, 170, 160))):
        X, Y = x + dx, fy + dy
        if 0 <= X < W and 0 <= Y < H:
            img[Y, X] = c
            soft[Y, X] = False

# grass first, lilies on top
for gx in range(156, W, 2):
    if rng.random() < 0.5:
        hgt = int(rng.integers(2, 5))
        for k in range(hgt):
            X = gx - k // 2
            img[ledge_top[gx] - k, X] = (36, 54, 48) if k < hgt - 1 else (64, 90, 76)
            soft[ledge_top[gx] - k, X] = False


# --- Heroes: reduced, snapped to the palette, ink outline. -------------------------------------------------------
def hero(path, scale, flip=False):
    im = Image.open(path).convert("RGBA")
    if flip:
        im = im.transpose(Image.FLIP_LEFT_RIGHT)
    a = np.asarray(im, np.float32) / 255.0
    a[..., :3] *= a[..., 3:4]
    small = Image.fromarray((a * 255).astype(np.uint8), "RGBA").resize((round(im.width * scale), round(im.height * scale)), Image.BOX)
    s = np.asarray(small, np.float32) / 255.0
    alpha = s[..., 3]
    rgb = np.where(alpha[..., None] > 0, s[..., :3] / np.maximum(alpha[..., None], 1e-3), 0) * 255
    rgb = np.clip(rgb * 1.15, 0, 255)
    solid = alpha > 0.45
    pad = np.pad(solid, 1)
    outline = (pad[:-2, 1:-1] | pad[2:, 1:-1] | pad[1:-1, :-2] | pad[1:-1, 2:]) & ~solid
    return snap(rgb), solid, outline


def place(path, scale, feet_x, feet_y, flip=False):
    rgb, solid, outline = hero(path, scale, flip)
    ys, xs = np.nonzero(solid)
    bottom = ys.max()
    x0 = feet_x - int(xs[ys >= bottom - 2].mean())
    y0 = feet_y - bottom
    for (a, b) in zip(*np.nonzero(solid | outline)):
        Y, X = a + y0, b + x0
        if 0 <= Y < H and 0 <= X < W:
            img[Y, X] = rgb[a, b] if solid[a, b] else INK
            soft[Y, X] = False


# Dead branch framing the top right (behind the heroes), a few crimson leaves hanging.
def branch(x, y, ang, length, thick, depth):
    for k in range(int(length)):
        x += np.cos(ang)
        y += np.sin(ang)
        ang += rng.normal(0, 0.07)
        r = max(1, int(round(thick * (1 - 0.6 * k / length))))
        xi, yi = int(x) - r // 2, int(y) - r // 2
        if 0 <= yi < H and xi < W:
            img[max(0, yi):yi + r, max(0, xi):xi + r] = INK
            soft[max(0, yi):yi + r, max(0, xi):xi + r] = False
        if depth > 0 and rng.random() < 0.07:
            branch(x, y, ang + rng.choice([-0.7, 0.7]), length * 0.45, thick * 0.6, depth - 1)
    if depth <= 1:
        for _ in range(4):
            lx, ly = int(x + rng.normal(0, 3)), int(min(y, 40) + rng.normal(0, 2))
            if 0 <= lx < W and 0 <= ly < H - 2:
                img[ly:ly + 2, lx] = (148, 34, 40)
                soft[ly:ly + 2, lx] = False


place(reaper_png, 0.40, 214, ledge_top[214] + 1, flip=True)   # faces the Ronin; the scythe rises across the moon
place(ronin_png, 0.40, 318, ledge_top[318] + 1)

# Lilies around their feet and along the ledge (in front of the heroes).
for lx in (166, 172, 181, 196, 203, 229, 238, 252, 263, 279, 290, 300, 337, 346, 358, 371, 378):
    lily(lx + int(rng.integers(-1, 2)), ledge_top[lx] - 1, big=rng.random() < 0.45)

# --- Drifting motes (pale) and a few crimson petals. --------------------------------------------------------------
for _ in range(70):
    x, y = int(rng.integers(120, W - 1)), int(rng.integers(6, H - 24))
    c = (232, 234, 240) if rng.random() < 0.5 else (164, 170, 188)
    img[y, x] = c
    soft[y, x] = False
    if rng.random() < 0.15 and y > 0:
        img[y - 1, x] = (104, 112, 134)          # a faint trail: the motes rise
for _ in range(14):
    x, y = int(rng.integers(160, W - 2)), int(rng.integers(10, H - 30))
    img[y, x:x + 2] = (148, 34, 40)
    soft[y, x:x + 2] = False

# --- Foreground: a dark grass silhouette along the bottom edge (depth). -------------------------------------------
fg = H - 4 - 6 * noise1(W, 24, 61) - 4 * (np.abs(np.sin(np.arange(W) * 0.9)) ** 6)
paint((yy > fg[xx]) & (xx > 140), INK)

# --- Snap to the palette, then dissolve the left third into the menu ground. -------------------------------------
img = np.where(soft[..., None], snap(img, dither), snap(img))
fade = np.clip((xx - 105) / 60, 0, 1)
img = np.where((dither > fade)[..., None], C(10, 10, 14), img)

out_img = Image.fromarray(np.clip(img, 0, 255).astype(np.uint8), "RGB").resize((W * S, H * S), Image.NEAREST)
out_img.save(out)
print("key art", out_img.size, "->", out)
