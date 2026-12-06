#!/usr/bin/env python3
"""Add the Arabic words the game's C# strings use to the HUD glyph atlas.

The HUD draws Arabic from pre-shaped runs (Resources/UiAtlas.json) and glyph bitmaps
(Resources/UiAtlasTex.png, 8-bit coverage). A word that is not in the atlas is drawn letter
by letter from isolated forms, or as a placeholder when a form is missing, so every new
string has to be added here. This keeps every existing run and glyph where it is, shapes the
missing words with HarfBuzz in Noto Kufi (assets/f/kufi.ttf, the font the atlas was cut from,
"k" keys), renders their new glyphs with FreeType at the atlas size (96 px) and packs them
below the existing rows, growing the texture as needed.

    pip install uharfbuzz freetype-py pillow numpy
    python3 tools/ui_atlas.py            # from the repo root
"""
import json, re, sys, glob, os
import numpy as np
import uharfbuzz as hb
import freetype
from PIL import Image

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
RES = os.path.join(ROOT, "unity/Assets/Resources")
FONT = os.path.join(ROOT, "assets/f/kufi.ttf")


def is_ar(ch):
    o = ord(ch)
    return 0x0621 <= o <= 0x0652 or 0x0671 <= o <= 0x06D3 or o == 0x0640


def words_in_sources():
    words, singles = set(), set()
    for path in glob.glob(os.path.join(ROOT, "unity/Assets/Scripts/*.cs")):
        src = open(path, encoding="utf-8").read()
        for lit in re.findall(r'"((?:[^"\\\n]|\\.)*)"', src):
            i = 0
            while i < len(lit):
                if is_ar(lit[i]):
                    j = i
                    while j < len(lit) and is_ar(lit[j]):
                        j += 1
                    words.add(lit[i:j])
                    i = j
                else:
                    if lit[i] != " " and ord(lit[i]) > 0x7F:
                        singles.add(lit[i])
                    i += 1
    return words, singles


def main():
    d = json.load(open(os.path.join(RES, "UiAtlas.json"), encoding="utf-8"))
    img = np.array(Image.open(os.path.join(RES, "UiAtlasTex.png")).convert("L"))
    runs = {r["s"]: r for r in d["runs"]}
    glyphs = {g["key"]: g for g in d["glyphs"]}
    size = d["refSize"]

    words, singles = words_in_sources()
    missing = sorted(w for w in words | singles if w not in runs)
    if not missing:
        print("atlas already has every word")
        return

    face = hb.Face(hb.Blob.from_file_path(FONT))
    font = hb.Font(face)
    k = size / face.upem
    ft = freetype.Face(FONT)
    ft.set_pixel_sizes(0, size)

    new_runs, need = [], []
    for w in missing:
        buf = hb.Buffer()
        buf.add_str(w)
        buf.guess_segment_properties()
        hb.shape(font, buf)
        g = []
        for info, pos in zip(buf.glyph_infos, buf.glyph_positions):
            if info.codepoint == 0:
                print("no glyph in the font for", repr(w))
            key = "k%d" % info.codepoint
            g.append({"id": key, "adv": round(pos.x_advance * k, 3),
                      "xo": round(pos.x_offset * k, 3), "yo": round(pos.y_offset * k, 3)})
            if key not in glyphs and key not in need:
                need.append(key)
        new_runs.append({"s": w, "f": "k", "g": g})

    # render and shelf-pack the new glyphs under the existing rows
    used_bottom = max(gl["y"] + gl["h"] for gl in d["glyphs"]) + 4
    x, y, row_h, W = 2, used_bottom, 0, d["w"]
    placed = []
    for key in need:
        ft.load_glyph(int(key[1:]), freetype.FT_LOAD_RENDER)
        bm = ft.glyph.bitmap
        w, h = bm.width, bm.rows
        a = np.array(bm.buffer, dtype=np.uint8).reshape(h, bm.pitch)[:, :w] if w and h else np.zeros((0, 0), np.uint8)
        if x + w + 2 > W:
            x, y, row_h = 2, y + row_h + 3, 0
        placed.append((key, x, y, w, h, ft.glyph.bitmap_left, ft.glyph.bitmap_top, ft.glyph.advance.x / 64.0, a))
        x += w + 3
        row_h = max(row_h, h)
    need_h = y + row_h + 4
    H = d["h"]
    while H < need_h:
        H *= 2
    if H != d["h"]:
        grown = np.zeros((H, W), np.uint8)
        grown[: img.shape[0], :] = img
        img = grown
        # the solid-colour texel sits at the same pixel; its v is measured from the top
        wv_px = (1.0 - d["wv"]) * d["h"]
        d["wv"] = 1.0 - wv_px / H
        d["h"] = H
    for key, gx, gy, w, h, left, top, adv, a in placed:
        if w and h:
            img[gy:gy + h, gx:gx + w] = a
        glyphs[key] = {"key": key, "x": gx, "y": gy, "w": w, "h": h, "left": left, "top": top, "adv": round(adv, 3)}

    d["glyphs"] = list(glyphs.values())
    d["runs"] = d["runs"] + new_runs
    json.dump(d, open(os.path.join(RES, "UiAtlas.json"), "w", encoding="utf-8"), ensure_ascii=False, separators=(",", ":"))
    Image.fromarray(img, "L").save(os.path.join(RES, "UiAtlasTex.png"))
    print("added %d runs, %d glyphs, atlas %dx%d" % (len(new_runs), len(placed), W, d["h"]))
    print(" ".join(missing))


if __name__ == "__main__":
    main()
