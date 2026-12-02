from PIL import Image, ImageDraw, ImageFont, ImageFilter

S = 512
FB = "/tmp/proj/assets/f/kufi_b.ttf"
SIL = (36, 13, 4)
BASE = int(S * 0.91)


def sky(im):
    d = ImageDraw.Draw(im)
    top, mid, bot = (255, 186, 74), (226, 112, 26), (52, 18, 5)
    for y in range(S):
        if y < S * 0.60:
            t = y / (S * 0.60)
            c = tuple(int(top[i] + (mid[i] - top[i]) * t) for i in range(3))
        else:
            t = (y - S * 0.60) / (S * 0.40)
            c = tuple(int(mid[i] + (bot[i] - mid[i]) * t) for i in range(3))
        d.line([(0, y), (S, y)], fill=c)
    glow = Image.new("RGB", (S, S), (0, 0, 0))
    ImageDraw.Draw(glow).ellipse([S * 0.16, S * 0.40, S * 0.84, S * 1.02], fill=(255, 226, 150))
    glow = glow.filter(ImageFilter.GaussianBlur(52))
    return Image.blend(im, Image.blend(im, glow, 0.5), 0.9)


def skyline(im, col=SIL, alpha=255):
    d = ImageDraw.Draw(im, "RGBA")
    c = (col[0], col[1], col[2], alpha)

    def pyramid(cx, w, h):
        d.polygon([(cx - w / 2, BASE), (cx + w / 2, BASE), (cx, BASE - h)], fill=c)

    def tower(cx, base, h, shaft_w):
        top = base - h
        d.polygon([(cx - shaft_w * 0.60, base), (cx + shaft_w * 0.60, base),
                   (cx + shaft_w * 0.30, top + h * 0.30), (cx - shaft_w * 0.30, top + h * 0.30)], fill=c)
        dy = top + h * 0.30
        d.ellipse([cx - shaft_w * 1.35, dy - h * 0.035, cx + shaft_w * 1.35, dy + h * 0.035], fill=c)
        d.polygon([(cx - shaft_w * 0.32, dy - h * 0.02), (cx + shaft_w * 0.32, dy - h * 0.02),
                   (cx + shaft_w * 1.28, top + h * 0.12), (cx - shaft_w * 1.28, top + h * 0.12)], fill=c)
        d.rectangle([cx - shaft_w * 1.34, top + h * 0.06, cx + shaft_w * 1.34, top + h * 0.13], fill=c)
        d.polygon([(cx - shaft_w * 0.12, top + h * 0.03), (cx + shaft_w * 0.12, top + h * 0.03), (cx, top)], fill=c)

    pyramid(S * 0.06, S * 0.26, S * 0.17)
    pyramid(S * 0.22, S * 0.17, S * 0.11)
    d.rectangle([0, BASE - S * 0.06, S * 0.16, BASE], fill=c)
    d.rectangle([S * 0.15, BASE - S * 0.09, S * 0.27, BASE], fill=c)
    d.pieslice([S * 0.155, BASE - S * 0.155, S * 0.265, BASE - S * 0.045], 180, 360, fill=c)
    d.rectangle([S * 0.285, BASE - S * 0.22, S * 0.302, BASE], fill=c)
    d.pieslice([S * 0.277, BASE - S * 0.265, S * 0.310, BASE - S * 0.195], 180, 360, fill=c)
    d.rectangle([S * 0.33, BASE - S * 0.10, S * 0.44, BASE], fill=c)
    d.rectangle([S * 0.43, BASE - S * 0.07, S * 0.54, BASE], fill=c)
    d.rectangle([S * 0.52, BASE - S * 0.13, S * 0.62, BASE], fill=c)
    tower(S * 0.775, BASE, S * 0.30, S * 0.050)
    d.rectangle([S * 0.82, BASE - S * 0.09, S * 0.95, BASE], fill=c)
    d.rectangle([0, BASE, S, S], fill=c)


GOLD = Image.new("RGB", (S, S))
_gg = ImageDraw.Draw(GOLD)
for y in range(S):
    t = y / S
    _gg.line([(0, y), (S, y)], fill=(int(255 - 26 * t), int(238 - 96 * t), int(168 - 120 * t)))


def fit(text, max_w, start):
    size = start
    while size > 40:
        f = ImageFont.truetype(FB, size)
        bb = ImageDraw.Draw(Image.new("RGB", (10, 10))).textbbox((0, 0), text, font=f)
        if bb[2] - bb[0] <= max_w:
            return f
        size -= 4
    return ImageFont.truetype(FB, 40)


def title(im, text, font, cy, stroke_w, shadow=True):
    bb = ImageDraw.Draw(Image.new("RGB", (10, 10))).textbbox((0, 0), text, font=font)
    w, h = bb[2] - bb[0], bb[3] - bb[1]
    x, y = (S - w) / 2 - bb[0], cy - h / 2 - bb[1]
    if shadow:
        sh = Image.new("RGBA", (S, S), (0, 0, 0, 0))
        ImageDraw.Draw(sh).text((x + 2, y + 7), text, font=font, fill=(30, 8, 0, 230),
                                stroke_width=stroke_w, stroke_fill=(30, 8, 0, 230))
        sh = sh.filter(ImageFilter.GaussianBlur(8))
        im.alpha_composite(sh)
    out = Image.new("RGBA", (S, S), (0, 0, 0, 0))
    ImageDraw.Draw(out).text((x, y), text, font=font, fill=(48, 16, 2, 255),
                             stroke_width=stroke_w, stroke_fill=(48, 16, 2, 255))
    im.alpha_composite(out)
    mask = Image.new("L", (S, S), 0)
    ImageDraw.Draw(mask).text((x, y), text, font=font, fill=255)
    g = GOLD.convert("RGBA")
    g.putalpha(mask)
    im.alpha_composite(g)
    return h


def art(with_bg: bool) -> Image.Image:
    if with_bg:
        im = sky(Image.new("RGB", (S, S))).convert("RGBA")
    else:
        im = Image.new("RGBA", (S, S), (0, 0, 0, 0))
    skyline(im)
    f1 = fit("جاتا6", S * 0.80, 200)
    h1 = title(im, "جاتا6", f1, 96, 11)
    f2 = fit("المصرية", S * 0.74, 112)
    title(im, "المصرية", f2, 272, 8)
    return im


# legacy icon
leg = art(True).convert("RGB")
vig = Image.new("L", (S, S), 0)
ImageDraw.Draw(vig).ellipse([-S * 0.30, -S * 0.30, S * 1.30, S * 1.30], fill=255)
vig = vig.filter(ImageFilter.GaussianBlur(80))
leg = Image.composite(leg, Image.new("RGB", (S, S), (10, 4, 1)), vig)
leg.save("/downloads/icon_new.png")
leg.resize((48, 48), Image.LANCZOS).save("/downloads/icon_new_48.png")
leg.resize((48, 48), Image.LANCZOS).resize((288, 288), Image.NEAREST).save("/downloads/icon_new_48_zoom.png")

# adaptive layers (432x432): background gradient, foreground art inside the safe zone
A = 432
bg = sky(Image.new("RGB", (S, S))).resize((A, A), Image.LANCZOS)
bg.save("/tmp/icon_bg.png")

fg_art = art(False)
inner = int(A * 0.66)
small = fg_art.resize((inner, inner), Image.LANCZOS)
fg = Image.new("RGBA", (A, A), (0, 0, 0, 0))
fg.alpha_composite(small, ((A - inner) // 2, (A - inner) // 2))
fg.save("/tmp/icon_fg.png")

# previews: adaptive composite, round mask, and 48px
prev = bg.convert("RGBA").copy()
prev.alpha_composite(fg)
prev.convert("RGB").save("/downloads/icon_adaptive_preview.png")
mask = Image.new("L", (A, A), 0)
ImageDraw.Draw(mask).ellipse([0, 0, A, A], fill=255)
circ = Image.new("RGB", (A, A), (28, 28, 30))
circ.paste(prev.convert("RGB"), (0, 0), mask)
circ.resize((192, 192), Image.LANCZOS).save("/downloads/icon_round_preview.png")
prev.convert("RGB").resize((48, 48), Image.LANCZOS).resize((288, 288), Image.NEAREST).save("/downloads/icon_adaptive_48_zoom.png")
print("ok")
