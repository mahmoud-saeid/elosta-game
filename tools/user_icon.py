"""Builds the Android launcher icons from the owner's own picture.

The project owner (Mahmoud Saeid) made the icon picture himself and gave it to the project:
tools/icon_src/cairo_sunset_hero.png, 1254 px square, already drawn with rounded corners and
near-black outside them. This script turns it into the four files AppIcon.cs sets:

  unity/Assets/Icons/icon_1024.png   legacy icon: his picture as he drew it, with the black
                                      corners made transparent (no black corners on old phones)
  unity/Assets/Icons/icon_round.png  round icon: the picture cut to a circle
  unity/Assets/Icons/adaptive_fg.png adaptive front layer: the picture with its corners filled in,
                                      covering the visible middle of the 108 dp layer, so each
                                      launcher's own mask (circle, squircle, rounded square) cuts
                                      it once and never shows a second, inner rounding
  unity/Assets/Icons/adaptive_bg.png adaptive back layer: the same picture, larger and blurred,
                                      only seen at the edges when a launcher moves the layers

Run: python3 tools/user_icon.py [out_dir_for_previews]
"""
import os
import sys

import numpy as np
from PIL import Image, ImageDraw, ImageFilter, ImageFont

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
SRC = os.path.join(ROOT, "tools", "icon_src", "cairo_sunset_hero.png")
OUT = os.path.join(ROOT, "unity", "Assets", "Icons")
N = 1024


def corner_mask(im):
    """True where the picture is (inside his rounded corners). The outside is flood-filled
    from the four corners through near-black pixels, so dark parts of the picture stay."""
    a = np.asarray(im.convert("RGB")).astype(int)
    h, w, _ = a.shape
    dark = a.sum(axis=2) < 40
    out = np.zeros((h, w), bool)
    stack = [(0, 0), (w - 1, 0), (0, h - 1), (w - 1, h - 1)]
    while stack:
        x, y = stack.pop()
        if x < 0 or y < 0 or x >= w or y >= h or out[y, x] or not dark[y, x]:
            continue
        out[y, x] = True
        stack += [(x + 1, y), (x - 1, y), (x, y + 1), (x, y - 1)]
    # the flood stops a pixel short of the soft edge; grow it a little
    m = Image.fromarray((out * 255).astype(np.uint8)).filter(ImageFilter.MaxFilter(7))
    return ~(np.asarray(m) > 127)


def fill_corners(im, inside):
    """Fill the outside corners from the nearby picture (normalised blur, coarse to fine)."""
    rgb = np.asarray(im.convert("RGB")).astype(float)
    known = inside.astype(float)
    filled = rgb.copy()
    for r in (160, 80, 40, 20, 10, 5, 2):
        num = np.stack([np.asarray(Image.fromarray(np.clip(filled[..., c] * known, 0, 255).astype(np.uint8))
                                   .filter(ImageFilter.GaussianBlur(r))).astype(float) for c in range(3)], -1)
        den = np.asarray(Image.fromarray((known * 255).astype(np.uint8)).filter(ImageFilter.GaussianBlur(r))).astype(float) / 255
        est = num / np.maximum(den[..., None], 1e-3)
        hole = ~inside
        filled[hole] = est[hole]
        known = np.maximum(known, (den > 0.35) * 1.0)
    return Image.fromarray(np.clip(filled, 0, 255).astype(np.uint8))


def main():
    prev_dir = sys.argv[1] if len(sys.argv) > 1 else None
    src = Image.open(SRC).convert("RGB")
    inside = corner_mask(src)
    alpha = Image.fromarray((inside * 255).astype(np.uint8)).filter(ImageFilter.GaussianBlur(1.2))
    square = fill_corners(src, inside)

    legacy = src.copy()
    legacy.putalpha(alpha)
    legacy.resize((N, N), Image.LANCZOS).save(os.path.join(OUT, "icon_1024.png"))

    sq = square.resize((N, N), Image.LANCZOS)
    circ = Image.new("L", (N * 4, N * 4), 0)
    ImageDraw.Draw(circ).ellipse([0, 0, N * 4 - 1, N * 4 - 1], fill=255)
    rnd = sq.copy()
    rnd.putalpha(circ.resize((N, N), Image.LANCZOS))
    rnd.save(os.path.join(OUT, "icon_round.png"))

    # adaptive: 108 dp layer, launchers show the middle 72 dp. The picture covers 74 dp so the
    # mask edge never lands on the back layer.
    vis = round(N * 74 / 108)
    fg = Image.new("RGBA", (N, N), (0, 0, 0, 0))
    fg.paste(square.resize((vis, vis), Image.LANCZOS), ((N - vis) // 2, (N - vis) // 2))
    fg.save(os.path.join(OUT, "adaptive_fg.png"))
    bg = square.resize((N, N), Image.LANCZOS).filter(ImageFilter.GaussianBlur(18))
    bg.save(os.path.join(OUT, "adaptive_bg.png"))
    print("icons written to", OUT)

    if prev_dir:
        previews(prev_dir, legacy, rnd, fg, bg)


def previews(d, legacy, rnd, fg, bg):
    os.makedirs(d, exist_ok=True)
    layer = bg.convert("RGBA")
    layer.alpha_composite(fg)
    vis = layer.crop((N * 18 // 108, N * 18 // 108, N * 90 // 108, N * 90 // 108)).resize((512, 512), Image.LANCZOS)

    def masked(shape):
        m = Image.new("L", (2048, 2048), 0)
        dr = ImageDraw.Draw(m)
        if shape == "circle":
            dr.ellipse([0, 0, 2047, 2047], fill=255)
        elif shape == "rounded":
            dr.rounded_rectangle([0, 0, 2047, 2047], radius=2048 * 0.18, fill=255)
        else:  # squircle
            n = 4.0
            pts = []
            for i in range(720):
                t = i / 720 * 2 * np.pi
                c, s = np.cos(t), np.sin(t)
                pts.append((1024 + 1023 * np.sign(c) * abs(c) ** (2 / n), 1024 + 1023 * np.sign(s) * abs(s) ** (2 / n)))
            dr.polygon(pts, fill=255)
        im = vis.copy()
        im.putalpha(m.resize((512, 512), Image.LANCZOS))
        return im

    font = ImageFont.truetype(os.path.join(ROOT, "unity", "Assets", "Game", "f", "cairo.ttf"), 30,
                              layout_engine=ImageFont.Layout.RAQM)
    tiles = [("شكل دائرة", masked("circle")), ("شكل سامسونج", masked("squircle")),
             ("مربع بحواف مدورة", masked("rounded")), ("الأيقونة القديمة", legacy.resize((512, 512), Image.LANCZOS))]
    W = 4 * 300 + 40
    sheet = Image.new("RGB", (W, 420), (28, 30, 36))
    dr = ImageDraw.Draw(sheet)
    for i, (name, t) in enumerate(tiles):
        x = 40 + i * 300
        sheet.paste(t.resize((220, 220), Image.LANCZOS), (x, 50), t.resize((220, 220), Image.LANCZOS))
        dr.text((x + 110, 300), "جاتا بالمصري", font=font, fill=(240, 240, 240), anchor="mm", direction="rtl")
        dr.text((x + 110, 360), name, font=ImageFont.truetype(font.path, 22, layout_engine=ImageFont.Layout.RAQM),
                fill=(150, 155, 165), anchor="mm", direction="rtl")
    sheet.save(os.path.join(d, "icon_on_phone.png"))
    # real launcher size check: 48 px, zoomed
    small = masked("squircle").resize((48, 48), Image.LANCZOS).resize((240, 240), Image.NEAREST)
    small.save(os.path.join(d, "icon_48px_zoom.png"))


if __name__ == "__main__":
    main()
