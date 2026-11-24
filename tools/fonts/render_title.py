"""Renders the main-menu title "REDLINE" as a blood-red brush-stroke title (pixel art), from the Yuji Syuku font (OFL).

The font's letter shapes are thickened and then "painted": edges frayed by a noise displacement, dry-brush streaks
running along the stroke direction, a few ink drops flicked off the strokes, a dark crimson rim and a soft ink shadow.
Drawn large, reduced 3x and kept as hard-edged pixels so it matches the game's pixel art. Only the PNG ships.
Run with Blender's bundled Python (PIL + numpy): python render_title.py <font.ttf> <out.png>
"""
import sys
import numpy as np
from PIL import Image, ImageDraw, ImageFilter, ImageFont

font_path, out = sys.argv[1], sys.argv[2]
text = "REDLINE"
size = 300
rng = np.random.default_rng(7)
font = ImageFont.truetype(font_path, size)
l, t, r, b = font.getbbox(text)
pad = 70
W, H = (r - l) + pad * 2, (b - t) + pad * 2

# Letter mask, thickened into heavy brush strokes.
m = Image.new("L", (W, H), 0)
ImageDraw.Draw(m).text((pad - l, pad - t), text, font=font, fill=255, stroke_width=7, stroke_fill=255)
m = m.filter(ImageFilter.MaxFilter(7)).filter(ImageFilter.GaussianBlur(2))
M = np.asarray(m, dtype=np.float32) / 255.0


def smooth_noise(h, w, cell, seed):
    g = np.random.default_rng(seed).random((h // cell + 2, w // cell + 2)).astype(np.float32)
    im = Image.fromarray((g * 255).astype(np.uint8)).resize((w + cell * 2, h + cell * 2), Image.BICUBIC)
    return np.asarray(im, dtype=np.float32)[:h, :w] / 255.0


# Frayed edges: displace the mask with low-frequency noise (more along x, the brush direction).
dx = (smooth_noise(H, W, 18, 1) - 0.5) * 16
dy = (smooth_noise(H, W, 18, 2) - 0.5) * 7
yy, xx = np.mgrid[0:H, 0:W]
sx = np.clip(xx + dx, 0, W - 1).astype(int)
sy = np.clip(yy + dy, 0, H - 1).astype(int)
M = M[sy, sx]

# Dry brush: horizontal streaks that thin the paint, strongest toward the stroke edges.
streak_rows = smooth_noise(H, 1, 3, 3)[:, :1] * np.ones((1, W), np.float32)
streak = np.clip((streak_rows - 0.28) * 3.0, 0.0, 1.0) * 0.85 + smooth_noise(H, W, 6, 4) * 0.3
edge = np.clip((0.75 - M) * 3.0, 0.0, 1.0)
paint = np.clip(M * (1.0 - edge * (1.0 - streak)), 0.0, 1.0)

# Ink drops flicked off the strokes.
img = np.zeros((H, W, 4), np.float32)
ys, xs = np.nonzero(M > 0.6)
for _ in range(26):
    k = rng.integers(len(xs))
    cx = xs[k] + rng.normal(0, 40)
    cy = ys[k] + rng.normal(0, 25)
    rr = rng.uniform(3, 9)
    d = (xx - cx) ** 2 + (yy - cy) ** 2 < rr * rr
    paint = np.maximum(paint, d.astype(np.float32))

# Colour: dark crimson where the paint is thin, blood red in the body, a fresher red highlight on top.
thick = np.clip(paint, 0, 1)
body = np.array([150, 14, 22], np.float32)
rim = np.array([58, 4, 10], np.float32)
hi = np.array([214, 46, 44], np.float32)
hl = smooth_noise(H, W, 10, 5)
col = rim[None, None, :] * (1 - thick[..., None]) + body[None, None, :] * thick[..., None]
col = col * (1 - (hl[..., None] * 0.35 * (thick[..., None] > 0.9))) + hi[None, None, :] * (hl[..., None] * 0.35 * (thick[..., None] > 0.9))
img[..., :3] = col
img[..., 3] = np.clip(paint * 1.4, 0, 1) * 255

title = Image.fromarray(img.astype(np.uint8), "RGBA")
# Soft ink shadow under it.
sh = Image.new("RGBA", (W, H), (8, 4, 6, 0))
sh.putalpha(title.getchannel("A").filter(ImageFilter.GaussianBlur(9)).point(lambda a: int(a * 0.75)))
canvas = Image.new("RGBA", (W, H), (0, 0, 0, 0))
canvas.alpha_composite(sh, (12, 14))
canvas.alpha_composite(title)

# Pixel art: reduce 3x, snap alpha.
small = canvas.resize((W // 3, H // 3), Image.LANCZOS)
a = np.asarray(small).copy()
alpha = a[..., 3]
a[..., 3] = np.where(alpha < 60, 0, np.where(alpha > 165, 255, alpha))
Image.fromarray(a, "RGBA").save(out)
print("title", small.size, "->", out)
