# Textures for the landmarks (pyramids, Cairo Tower), drawn from scratch with numpy + PIL.
# Usage: python3 landmark_tex.py <outdir> [font.ttf]
# lm_blocks.png    2048x1024  ten courses of weathered limestone blocks (one course = one row)
# lm_tread.png     1024x1024  the broken tops of the steps: rubble, sand in the joints
# lm_casing.png    1024x1024  the smooth casing stone left on Khafre's top
# lm_granite.png   2048x1024  the same blocks stained red, for Menkaure's granite courses
# lm_granite_smooth.png 1024x1024  the casing darkened red-grey, for the tower's plinth and fins
# lm_sand.png      1024x1024  wind-blown sand round the foot
# lm_concrete.png  1024x1024  the tower's pale concrete
# lm_lattice.png   1024x1024  the tower shaft: the diamond lattice as one tile, alpha = open
# lm_glass.png     1024x256   the restaurant band: dark glass between white mullions
# lm_sign.png      2048x512   «برج القاهرة» for the entrance
# lm_sphinx.png    1024x1024  the Sphinx's body rock: soft and hard limestone layers, weathered
# lm_sphinx_head.png 1024x1024 the head and headcloth: harder, paler stone with the cloth's bands
import os, sys
import numpy as np
from PIL import Image, ImageDraw, ImageFilter, ImageFont

out = sys.argv[1]
font = sys.argv[2] if len(sys.argv) > 2 else None
os.makedirs(out, exist_ok=True)
R = np.random.default_rng(7)


def fbm(h, w, octaves=6, base=8, seed=0):
    """value noise, summed octaves, 0..1"""
    rg = np.random.default_rng(seed)
    acc = np.zeros((h, w), np.float32)
    amp, tot = 1.0, 0.0
    for o in range(octaves):
        n = base * 2 ** o
        g = rg.random((n + 1, n + 1)).astype(np.float32)
        im = Image.fromarray((g * 255).astype(np.uint8)).resize((w, h), Image.BICUBIC)
        acc += amp * np.asarray(im, np.float32) / 255.0
        tot += amp
        amp *= 0.5
    return acc / tot


def save(a, name):
    a = np.clip(a, 0, 1)
    Image.fromarray((a * 255).astype(np.uint8)).save(os.path.join(out, name))
    print("TEX", name, a.shape)


# ---- limestone blocks ----------------------------------------------------------------------
W, H, ROWS = 2048, 1024, 10
row_h = H // ROWS            # 102 px a course
stone = np.array([0.80, 0.69, 0.51], np.float32)
img = np.zeros((H, W, 3), np.float32)
grain = fbm(H, W, 7, 16, 1)[..., None]
big = fbm(H, W, 4, 3, 2)[..., None]
mask_joint = np.zeros((H, W), np.float32)
for r in range(ROWS):
    y0, y1 = r * row_h, (r + 1) * row_h if r < ROWS - 1 else H
    x = -int(R.integers(0, 200))
    while x < W + 200:
        bw = int(R.integers(120, 250))          # a block 0.9 to 1.9 m long at 128 px a metre
        tint = stone * (0.84 + 0.20 * R.random()) * (1 + np.array([0.03, 0.0, -0.05]) * abs(R.normal()))
        xa, xb = max(0, x), min(W, x + bw)
        if xb > xa:
            img[y0:y1, xa:xb] = tint
            # each block's face is a little hollowed and darker at its edges, as weathered stone is
            yy, xx = np.mgrid[y0:y1, xa:xb]
            ex = np.minimum(xx - x, x + bw - xx) / 18.0
            ey = np.minimum(yy - y0, y1 - yy) / 14.0
            edge = np.clip(np.minimum(ex, ey), 0, 1)
            img[y0:y1, xa:xb] *= (0.78 + 0.22 * edge)[..., None]
            if x >= 0:
                mask_joint[y0:y1, x:min(W, x + 4)] = 1.0
        x += bw
    mask_joint[y0:min(H, y0 + 5), :] = 1.0       # the bed joint under the next course
img *= (0.80 + 0.35 * grain) * (0.85 + 0.25 * big)
# pits and chips
pits = fbm(H, W, 5, 40, 3)
img *= (1.0 - 0.35 * np.clip((pits - 0.62) * 6, 0, 1))[..., None]
# joints: dark, softened
mj = np.asarray(Image.fromarray((mask_joint * 255).astype(np.uint8)).filter(ImageFilter.GaussianBlur(2.2)), np.float32) / 255
img = img * (1 - 0.65 * mj[..., None]) + np.array([0.30, 0.24, 0.17]) * 0.65 * mj[..., None] * 0.6
# sand caught on the bottom of each course
for r in range(ROWS):
    yb = (r + 1) * row_h - 1
    for k in range(12):
        f = 1 - k / 12
        y = yb - k
        if 0 <= y < H:
            img[y] = img[y] * (1 - 0.25 * f) + np.array([0.82, 0.70, 0.50]) * 0.25 * f
save(img, "lm_blocks.png")
# Menkaure's lower courses were faced in red Aswan granite: the same blocks, stained pink-red
save(img * np.array([0.80, 0.56, 0.50], np.float32), "lm_granite.png")

# ---- step tops: rubble and sand --------------------------------------------------------------
S = 1024
n1 = fbm(S, S, 7, 8, 11)
n2 = fbm(S, S, 6, 32, 12)
tread = np.array([0.76, 0.64, 0.46]) * (0.75 + 0.4 * n1[..., None])
sand = np.clip((n2 - 0.45) * 3, 0, 1)[..., None]
tread = tread * (1 - sand) + np.array([0.86, 0.74, 0.54]) * sand
cracks = np.abs(fbm(S, S, 5, 12, 13) - 0.5) < 0.012
tread[cracks] *= 0.55
save(tread, "lm_tread.png")

# ---- casing stone ----------------------------------------------------------------------------
c = np.array([0.88, 0.80, 0.66]) * (0.86 + 0.18 * fbm(S, S, 7, 6, 21)[..., None])
stain = fbm(S, S, 4, 4, 22)[..., None]
c = c * (1 - 0.25 * np.clip((stain - 0.5) * 3, 0, 1)) + np.array([0.55, 0.44, 0.32]) * 0.25 * np.clip((stain - 0.5) * 3, 0, 1)
for y in range(0, S, 128):
    c[y:y + 2] *= 0.82
save(c, "lm_casing.png")
# the tower's plinth and fins: polished red-grey granite, the casing stone darkened and tinted
save(c * np.array([0.60, 0.47, 0.43]), "lm_granite_smooth.png")

# ---- sand ------------------------------------------------------------------------------------
sd = np.array([0.80, 0.68, 0.49]) * (0.85 + 0.22 * fbm(S, S, 7, 10, 31)[..., None])
ripple = (np.sin(np.linspace(0, 90, S)[None, :] + 6 * fbm(S, S, 3, 4, 32)) * 0.5 + 0.5)[..., None]
sd *= 0.95 + 0.07 * ripple
save(sd, "lm_sand.png")

# ---- tower concrete --------------------------------------------------------------------------
cc = np.array([0.86, 0.83, 0.76]) * (0.88 + 0.14 * fbm(S, S, 7, 12, 41)[..., None])
streak = Image.fromarray((fbm(S, 64, 4, 8, 42) * 255).astype(np.uint8)).resize((S, S), Image.BICUBIC)
cc *= (0.93 + 0.08 * np.asarray(streak, np.float32)[..., None] / 255)
save(cc, "lm_concrete.png")

# ---- the lattice tile: one diamond, ribs opaque, the openings show the dark core ---------------
L = 1024
yy, xx = np.mgrid[0:L, 0:L].astype(np.float32) / L
# a diamond grid: |x-0.5| + |y-0.5|/aspect; ribs where a diagonal coordinate is near an integer
u = xx + yy * 0.5
v = xx - yy * 0.5
du = np.abs(u - np.round(u))
dv = np.abs(v - np.round(v))
rib = np.clip((0.085 - np.minimum(du, dv)) / 0.02, 0, 1)
col = np.array([0.90, 0.87, 0.80]) * (0.9 + 0.12 * fbm(L, L, 6, 8, 51)[..., None])
# the rib edges shaded, as if rounded
shade = 0.8 + 0.2 * np.clip(1 - np.minimum(du, dv) / 0.085, 0, 1)
col *= shade[..., None]
rgba = np.concatenate([col, rib[..., None]], -1)
Image.fromarray((np.clip(rgba, 0, 1) * 255).astype(np.uint8), "RGBA").save(os.path.join(out, "lm_lattice.png"))
print("TEX lm_lattice.png")

# ---- restaurant glass band -------------------------------------------------------------------
g = np.zeros((256, 1024, 3), np.float32)
g[:] = np.array([0.10, 0.15, 0.20])
sky = np.linspace(0.35, 0.05, 256)[:, None, None]
g += sky * np.array([0.5, 0.7, 0.9])
for x in range(0, 1024, 64):
    g[:, x:x + 6] = [0.85, 0.84, 0.80]
g[:10] = [0.85, 0.84, 0.80]
g[-10:] = [0.85, 0.84, 0.80]
save(g, "lm_glass.png")

# ---- the Sphinx: bedrock in layers, the soft ones eaten back and darker ----------------------
S2 = 1024
v = np.linspace(0, 1, S2, dtype=np.float32)[:, None]
warp = fbm(S2, S2, 4, 3, 61) - 0.5
lay = np.sin((v + 0.025 * warp) * 2 * np.pi * 7.0)            # seven layers a tile
soft = np.clip(lay * 1.6, -1, 1)
base = np.array([0.72, 0.62, 0.47], np.float32)
sp = base * (0.86 + 0.16 * fbm(S2, S2, 7, 10, 62)[..., None])
sp *= (0.93 + 0.07 * soft[..., None])                          # hard layers pale, soft ones dark
pit = fbm(S2, S2, 5, 48, 63)
sp *= (1 - 0.18 * np.clip((pit - 0.6) * 5, 0, 1) * np.clip(-soft, 0, 1))[..., None]
crack = np.abs(fbm(S2, S2, 5, 6, 64) - 0.5) < 0.006
sp[crack] *= 0.82
save(sp, "lm_sphinx.png")
hd = np.array([0.78, 0.69, 0.54], np.float32) * (0.88 + 0.14 * fbm(S2, S2, 7, 8, 66)[..., None])
band = (np.sin(v * 2 * np.pi * 16) > 0.55).astype(np.float32)   # the headcloth's pleats, as carved bands
band = np.asarray(Image.fromarray((band[:, 0:1].repeat(S2, 1) * 255).astype(np.uint8)).filter(ImageFilter.GaussianBlur(3)), np.float32) / 255
hd *= (1 - 0.12 * band[..., None])
hd *= (0.92 + 0.08 * soft[..., None])
save(hd, "lm_sphinx_head.png")

# ---- the sign ----------------------------------------------------------------------------------
if font:
    from PIL import features
    im = Image.new("RGB", (2048, 512), (40, 34, 28))
    d = ImageDraw.Draw(im)
    f = ImageFont.truetype(font, 260, layout_engine=ImageFont.Layout.RAQM)
    try: f.set_variation_by_name("Bold")
    except Exception: pass
    t = "برج القاهرة"
    x0, y0, x1, y1 = d.textbbox((0, 0), t, font=f, direction="rtl", language="ar")
    d.text(((2048 - (x1 - x0)) / 2 - x0, (512 - (y1 - y0)) / 2 - y0), t, font=f, fill=(246, 222, 160), direction="rtl", language="ar")
    im.save(os.path.join(out, "lm_sign.png"))
    print("TEX lm_sign.png raqm", features.check("raqm"))
