"""Tileable asphalt detail map for Game/Road, drawn from noise here (no outside image).

R: albedo detail around 0.5 (aggregate grains, cracks, repair patches, stains)
G: height (for the normal the shader works out from three taps)
B: gloss detail around 0.5 (patches and stains a little smoother, cracks rough)
Written as a data map (linear), 1024 px, one tile = 4 m of road.
"""
import sys
import numpy as np
from PIL import Image

N = 1024
rng = np.random.default_rng(1216)


def band_noise(lo, hi, power=1.0):
    """Periodic noise from white noise kept between two frequencies (cycles per tile)."""
    w = rng.standard_normal((N, N))
    f = np.fft.fftfreq(N) * N
    fx, fy = np.meshgrid(f, f)
    r = np.sqrt(fx * fx + fy * fy)
    mask = ((r >= lo) & (r <= hi)).astype(float) / np.maximum(r, 1.0) ** power
    out = np.real(np.fft.ifft2(np.fft.fft2(w) * mask))
    out -= out.mean()
    return out / (out.std() + 1e-9)


def blur(a, rad):
    f = np.fft.fftfreq(N)
    fx, fy = np.meshgrid(f, f)
    g = np.exp(-(fx * fx + fy * fy) * (2 * np.pi * rad) ** 2 / 2)
    return np.real(np.fft.ifft2(np.fft.fft2(a) * g))


# aggregate: dense small stones, some light, some dark
grain = band_noise(120, 512, 0.0)
stones = np.zeros((N, N))
for _ in range(30000):
    x, y = rng.integers(0, N, 2)
    s = rng.uniform(-1, 1) ** 3
    rr = rng.integers(1, 4)
    for dy in range(-rr, rr + 1):
        for dx in range(-rr, rr + 1):
            if dx * dx + dy * dy <= rr * rr:
                stones[(y + dy) % N, (x + dx) % N] += s
stones = blur(stones, 1.1)
stones /= stones.std() + 1e-9

# cracks: wandering thin lines, periodic
crack = np.zeros((N, N))
for _ in range(14):
    x, y = rng.uniform(0, N, 2)
    ang = rng.uniform(0, 2 * np.pi)
    length = rng.integers(120, 420)
    for _s in range(length):
        ang += rng.normal(0, 0.18)
        x = (x + np.cos(ang)) % N
        y = (y + np.sin(ang)) % N
        crack[int(y), int(x)] = 1.0
        if rng.random() < 0.012:  # a branch
            bx, by, ba = x, y, ang + rng.choice([-1, 1]) * rng.uniform(0.6, 1.2)
            for _b in range(rng.integers(20, 90)):
                ba += rng.normal(0, 0.2)
                bx = (bx + np.cos(ba)) % N
                by = (by + np.sin(ba)) % N
                crack[int(by), int(bx)] = 0.8
crack = np.clip(blur(crack, 0.9) * 3.0, 0, 1)

# repair patches and stains: low frequency blobs
blobs = band_noise(2, 7, 0.5)
patch = np.clip((blobs - 1.1) * 3.0, 0, 1)
patch = blur(patch, 1.5)
stain = np.clip((band_noise(3, 12, 0.5) - 1.4) * 2.0, 0, 1)
macro = band_noise(1, 5, 0.5)

alb = 0.5 + 0.07 * grain + 0.045 * stones - 0.22 * crack - 0.06 * patch - 0.08 * stain + 0.04 * macro
hgt = 0.5 + 0.10 * grain + 0.20 * stones - 0.45 * crack + 0.05 * patch
gls = 0.5 - 0.05 * np.abs(stones) - 0.25 * crack + 0.22 * patch + 0.30 * stain

img = np.stack([alb, hgt, gls], -1)
img = np.clip(img, 0, 1)
out = sys.argv[1] if len(sys.argv) > 1 else "asphalt_detail_orm.png"
Image.fromarray((img * 255 + 0.5).astype(np.uint8), "RGB").save(out)
print("wrote", out, "means", img.reshape(-1, 3).mean(0).round(3))
