"""The Moon of the story intro (RedlineGame.Intro.cs): a pixel-art full moon and its glow, original art.

  python make_intro_moon.py <out_dir>   ->  <out_dir>/intro_moon.png (160 x 160), intro_moon_halo.png (128 x 128)

The moon is painted in pale silver greys (the game tints it: silver, dimmed by the curse, blood red in the legend);
the halo is a white glow in hard, stepped alpha rings (drawn additively, tinted the same way).
"""
import os
import sys
import numpy as np
from PIL import Image

OUT = sys.argv[1]
BAYER = np.array([[0, 8, 2, 10], [12, 4, 14, 6], [3, 11, 1, 9], [15, 7, 13, 5]], np.float32) / 16.0
PAL = [(132, 140, 160), (164, 170, 188), (198, 204, 216), (222, 226, 234), (240, 242, 246)]


def noise(n, cell, seed):
    rng = np.random.default_rng(seed)
    g = rng.random((n // cell + 2, n // cell + 2))
    y, x = np.mgrid[0:n, 0:n] / cell
    x0, y0 = x.astype(int), y.astype(int)
    fx, fy = x - x0, y - y0
    fx, fy = fx * fx * (3 - 2 * fx), fy * fy * (3 - 2 * fy)
    a = g[y0, x0] * (1 - fx) + g[y0, x0 + 1] * fx
    b = g[y0 + 1, x0] * (1 - fx) + g[y0 + 1, x0 + 1] * fx
    return a * (1 - fy) + b * fy


def moon():
    N, R = 160, 70
    c = (N - 1) / 2
    yy, xx = np.mgrid[0:N, 0:N].astype(np.float32)
    dx, dy = xx - c, yy - c
    r = np.hypot(dx, dy)
    disc = r <= R
    # light: a soft limb darkening toward the lower right, bright upper left
    shade = 0.78 + 0.22 * np.clip(1 - (dx * 0.5 + dy * 0.6) / R, 0, 1) - 0.18 * (r / R) ** 4
    maria = noise(N, 26, 3) * 0.6 + noise(N, 11, 4) * 0.4
    v = shade - np.clip(maria - 0.52, 0, 1) * 0.9
    rng = np.random.default_rng(7)
    for _ in range(26):   # craters: dark bowl, bright rim on the lit side
        cx, cy = rng.uniform(c - R * 0.8, c + R * 0.8, 2)
        cr = rng.uniform(2.5, 8.5)
        d = np.hypot(xx - cx, yy - cy)
        v = np.where(d < cr * 0.8, v - 0.14, v)
        rim = (d >= cr * 0.8) & (d < cr) & ((xx - cx) * 0.5 + (yy - cy) * 0.6 < 0)
        v = np.where(rim, v + 0.10, v)
    v = v + (BAYER[(yy % 4).astype(int), (xx % 4).astype(int)] - 0.5) * 0.10
    idx = np.clip(((v - 0.35) / 0.65 * len(PAL)).astype(int), 0, len(PAL) - 1)
    img = np.zeros((N, N, 4), np.uint8)
    pal = np.array(PAL, np.uint8)
    img[..., :3] = pal[idx]
    img[..., 3] = np.where(disc, 255, 0)
    edge = disc & (r > R - 1.2)
    img[edge, :3] = PAL[1]
    Image.fromarray(img, 'RGBA').save(os.path.join(OUT, 'intro_moon.png'))


def halo():
    N = 128
    c = (N - 1) / 2
    yy, xx = np.mgrid[0:N, 0:N].astype(np.float32)
    r = np.hypot(xx - c, yy - c) / c
    a = np.clip(1 - r, 0, 1) ** 1.8
    a = a + (BAYER[(yy % 4).astype(int), (xx % 4).astype(int)] - 0.5) * 0.08
    steps = np.floor(np.clip(a, 0, 1) * 6) / 6   # hard stepped rings
    img = np.zeros((N, N, 4), np.uint8)
    v = (steps * 255).astype(np.uint8)
    img[..., :3] = v[..., None]   # premultiplied: the additive shader ignores alpha, so black = no light
    img[..., 3] = v
    Image.fromarray(img, 'RGBA').save(os.path.join(OUT, 'intro_moon_halo.png'))


os.makedirs(OUT, exist_ok=True)
moon()
halo()
print('moon ->', OUT)
