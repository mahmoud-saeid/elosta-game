"""Draws the front menu's two pictures (unity/Assets/Resources/Menu/):

  menu_logo.png  the title «جاتا بالمصري»: «جاتا» large in Lalezar with a gold fill, a dark
                 outline and a drop shadow, «بالمصري» white on a slanted red band under it.
                 Drawn here; the only
                 outside piece is the Lalezar font (SIL OFL 1.1, in unity/Assets/Game/f/).
  menu_art.jpg   the owner's icon picture (tools/icon_src/cairo_sunset_hero.png) with its dark
                 rounded corners filled, used full screen behind the menu.

Run: python3 tools/menu_art.py [preview_dir]
"""
import os
import sys

import numpy as np
from PIL import Image, ImageDraw, ImageFilter, ImageFont

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
FONT = os.path.join(ROOT, "unity", "Assets", "Game", "f", "lalezar.ttf")
OUT = os.path.join(ROOT, "unity", "Assets", "Resources", "Menu")
sys.path.insert(0, os.path.join(ROOT, "tools"))
import user_icon  # noqa: E402

K = 2  # drawn at twice the size, then halved, for clean edges
W, H = 1200 * K, 560 * K


def text_layer(txt, size):
    f = ImageFont.truetype(FONT, size, layout_engine=ImageFont.Layout.RAQM)
    l, t, r, b = f.getbbox(txt, direction="rtl")
    im = Image.new("L", (r - l + 40 * K, b - t + 40 * K), 0)
    ImageDraw.Draw(im).text((20 * K - l, 20 * K - t), txt, font=f, fill=255, direction="rtl")
    return im


def grow(mask, r):
    return mask.filter(ImageFilter.MaxFilter(2 * r + 1)) if r > 0 else mask


def vgrad(w, h, stops):
    a = np.zeros((h, w, 3), float)
    ys = np.linspace(0, 1, h)
    for i in range(3):
        a[..., i] = np.interp(ys, [s[0] for s in stops], [s[1][i] for s in stops])[:, None]
    return Image.fromarray(a.astype(np.uint8))


def logo():
    out = Image.new("RGBA", (W, H), (0, 0, 0, 0))
    d = ImageDraw.Draw(out)
    m = text_layer("جاتا", 300 * K)
    mw, mh = m.size
    x0, y0 = (W - mw) // 2, 0
    full = Image.new("L", (W, H), 0)
    full.paste(m, (x0, y0))
    bb = full.getbbox()
    # the letters' body (without the ج tail): the row where most ink is
    rows = np.asarray(full).sum(axis=1)
    body_bot = int(np.nonzero(rows > rows.max() * 0.25)[0].max())

    # the red band with «بالمصري», under the word; the tail of the ج runs over it
    by = body_bot + 4 * K
    bh = int(112 * K)
    bl, br = bb[0] - 70 * K, bb[2] + 70 * K
    band = [(bl + 22 * K, by + 12 * K), (br, by), (br - 22 * K, by + bh), (bl, by + bh + 12 * K)]
    d.polygon([(x + 8 * K, y + 12 * K) for x, y in band], fill=(0, 0, 0, 150))
    d.polygon(band, fill=(190, 22, 28, 255))
    d.line(band + [band[0]], fill=(255, 214, 120, 255), width=5 * K)
    s = text_layer("بالمصري", 100 * K)
    s = s.rotate(1.0, resample=Image.BICUBIC, expand=True)
    # «بالمصري» sits to the left of the ج tail
    sx = int(bl + (br - bl) * 0.31 - s.size[0] / 2)
    sy = by + bh // 2 - s.size[1] // 2 + 6 * K
    out.paste(Image.new("RGBA", s.size, (70, 0, 0, 255)), (sx + 4 * K, sy + 5 * K), s)
    out.paste(Image.new("RGBA", s.size, (255, 255, 255, 255)), (sx, sy), s)

    # «جاتا»: shadow, light rim, dark outline, gold fill, shine on the top edges
    outline = grow(full, 7 * K)
    outer = grow(full, 12 * K)
    shadow = outer.filter(ImageFilter.GaussianBlur(10 * K))
    out.paste(Image.new("RGBA", (W, H), (0, 0, 0, 190)), (10 * K, 14 * K), shadow)
    out.paste(Image.new("RGBA", (W, H), (255, 214, 120, 255)), (0, 0), outer)
    out.paste(Image.new("RGBA", (W, H), (40, 14, 4, 255)), (0, 0), outline)
    t0, t1 = bb[1], body_bot
    k = lambda f: (bb[1] + (t1 - t0) * f) / H
    fill = vgrad(W, H, [(0.0, (255, 246, 190)), (k(0.0), (255, 246, 190)), (k(0.35), (255, 205, 70)),
                        (k(0.65), (240, 140, 20)), (k(1.0), (190, 74, 10)), (1.0, (150, 44, 6))])
    out.paste(fill.convert("RGBA"), (0, 0), full)
    down = full.transform(full.size, Image.AFFINE, (1, 0, 0, 0, 1, -3 * K))
    shine = Image.fromarray((np.asarray(full).astype(int) - np.asarray(down).astype(int)).clip(0, 255).astype(np.uint8))
    out.paste(Image.new("RGBA", (W, H), (255, 255, 235, 150)), (0, 0), shine)

    bbox = out.getbbox()
    out = out.crop((bbox[0] - 8, bbox[1] - 8, bbox[2] + 8, bbox[3] + 8))
    return out.resize((out.size[0] // K, out.size[1] // K), Image.LANCZOS)


def main():
    os.makedirs(OUT, exist_ok=True)
    lg = logo()
    lg.save(os.path.join(OUT, "menu_logo.png"))
    src = Image.open(user_icon.SRC).convert("RGB")
    art = user_icon.fill_corners(src, user_icon.corner_mask(src))
    art.save(os.path.join(OUT, "menu_art.jpg"), quality=95)
    print("logo", lg.size, "art", art.size)
    if len(sys.argv) > 1:
        bg = Image.new("RGB", lg.size, (60, 70, 90))
        bg.paste(lg, (0, 0), lg)
        bg.save(os.path.join(sys.argv[1], "logo_preview.png"))


if __name__ == "__main__":
    main()
