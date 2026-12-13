# Arabic lettering for the car textures (shaped right to left with PIL + raqm).
# Usage: python3 make_text.py <out.png> <font.ttf> <text> <width> <height> [fg r,g,b] [bg r,g,b]
# Without colours it writes a white-on-black mask that bake_body.py uses to paint the text.
import sys
from PIL import Image, ImageDraw, ImageFont, features
assert features.check("raqm"), "PIL needs raqm for Arabic shaping"
out, font, text, W, H = sys.argv[1], sys.argv[2], sys.argv[3], int(sys.argv[4]), int(sys.argv[5])
fg = tuple(int(float(c) * 255) for c in sys.argv[6].split(",")) if len(sys.argv) > 6 else 255
bg = tuple(int(float(c) * 255) for c in sys.argv[7].split(",")) if len(sys.argv) > 7 else 0
mode = "RGB" if isinstance(fg, tuple) else "L"
im = Image.new(mode, (W, H), bg)
d = ImageDraw.Draw(im)
size = H
while size > 4:                                   # the largest size that fits with a margin
    f = ImageFont.truetype(font, size, layout_engine=ImageFont.Layout.RAQM)
    try: f.set_variation_by_name("Bold")
    except Exception: pass
    x0, y0, x1, y1 = d.textbbox((0, 0), text, font=f, direction="rtl", language="ar")
    if x1 - x0 <= W * 0.9 and y1 - y0 <= H * 0.8: break
    size -= 2
d.text(((W - (x1 - x0)) / 2 - x0, (H - (y1 - y0)) / 2 - y0), text, font=f, fill=fg, direction="rtl", language="ar")
im.save(out)
print("TEXT", out, size)
