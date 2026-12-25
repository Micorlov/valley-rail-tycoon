#!/usr/bin/env python3
"""Puts the TINY / TRAINS title on the icon art and writes every icon file.

    python3 Tools/icon_title.py      (reads Release/Store/icon-art.jpeg: the Gemini art of the driver and her engine)

Writes what Assets/Game/Scripts/Editor/ProjectSetup.cs (ApplyIcons) and the Mac build point at, plus the Play icon:

    Assets/Game/Art/icon-legacy.png  512 square icon with the title (legacy and round launcher slots)
    Assets/Game/Art/icon-bg.png      432 adaptive background: the art, blurred, behind the foreground
    Assets/Game/Art/icon-fg.png      432 adaptive foreground: the art in the 72 dp safe square, title inside the circle
    Assets/Game/Art/icon-mac.png     1024 the square icon on Apple's rounded-square grid
    Release/Store/app-icon-512.png   the Play Console icon
    Release/Store/feature-graphic.png 1024x500 Play feature graphic from Release/Store/feature-art.jpeg

Logs/icon-preview.png shows the adaptive icon under circle, squircle and rounded-square masks. Font: Bungee (OFL).
"""
from pathlib import Path

from PIL import Image, ImageDraw, ImageFilter, ImageFont

from make_icon import mac_icon, preview

ROOT = Path(__file__).resolve().parent.parent
FONT = str(ROOT / "Tools/fonts/Bungee-Regular.ttf")
INK = (25, 20, 60)
WHITE, YELLOW = (255, 255, 255), (255, 206, 38)
W = 1024
SAFE_R = W * 33 / 108  # adaptive icons always show this circle (66 dp of the 108 dp layer)
ART = ROOT / "Assets/Game/Art"


def fade_bottom(im, top):
    mask = Image.new("L", (1, im.height))
    for y in range(im.height):
        mask.putpixel((0, y), int(200 * max(0.0, (y - top) / (im.height - top)) ** 1.3))
    im.paste(Image.new("RGB", im.size, (20, 12, 40)), (0, 0), mask.resize(im.size))


def inside(box):
    c = W / 2
    return all((x - c) ** 2 + (y - c) ** 2 <= SAFE_R**2 for x in box[0::2] for y in box[1::2])


def title(im, text, size, y, fits, fill, stroke):
    """Draws centered text at top y, shrinking it until fits(box) holds."""
    while True:
        font = ImageFont.truetype(FONT, size)
        l, t, r, b = font.getbbox(text, stroke_width=stroke)
        x = (im.width - (r - l)) // 2 - l
        if fits((x + l, y + t, x + r, y + b)):
            break
        size -= 2
    shadow = Image.new("L", im.size, 0)
    ImageDraw.Draw(shadow).text((x + stroke * 2 // 3, y + stroke * 5 // 6), text, font=font, fill=255, stroke_width=stroke, stroke_fill=255)
    im.paste((0, 0, 0), (0, 0), shadow.filter(ImageFilter.GaussianBlur(stroke * 5 // 6)).point(lambda v: v * 0.6))
    ImageDraw.Draw(im).text((x, y), text, font=font, fill=fill, stroke_width=stroke, stroke_fill=INK)
    return x + l, y + t, x + r, y + b


art = Image.open(ROOT / "Release/Store/icon-art.jpeg").convert("RGB").resize((W, W), Image.LANCZOS)

# Square icon: Play store, legacy launchers and the Mac.
square = art.copy()
fade_bottom(square, 640)
title(square, "TINY", 150, 712, lambda bx: bx[2] - bx[0] <= W - 46, WHITE, 12)
title(square, "TRAINS", 165, 846, lambda bx: bx[2] - bx[0] <= W - 46, YELLOW, 12)
square.resize((512, 512), Image.LANCZOS).save(ART / "icon-legacy.png", optimize=True)
square.resize((512, 512), Image.LANCZOS).save(ROOT / "Release/Store/app-icon-512.png", optimize=True)
mac_icon(square.convert("RGBA")).save(ART / "icon-mac.png", optimize=True)

# Adaptive: art inset to the safe square in front, title kept inside the visible circle; blurred art behind.
inset = int(W * 72 / 108)
layer = art.resize((inset, inset), Image.LANCZOS)
fade_bottom(layer, int(inset * 0.55))
canvas = Image.new("RGB", (W, W))
canvas.paste(layer, ((W - inset) // 2, (W - inset) // 2))
top = title(canvas, "TINY", 110, 590, inside, WHITE, 8)
boxes = [top, title(canvas, "TRAINS", 120, top[3] + 4, inside, YELLOW, 8)]
assert all(inside(bx) for bx in boxes)  # self-check: the title survives the circle mask
lo, hi = (W - inset) // 2, (W + inset) // 2
fg = Image.new("RGBA", (W, W), (0, 0, 0, 0))
fg.paste(canvas.crop((lo, lo, hi, hi)), (lo, lo))
bg = art.filter(ImageFilter.GaussianBlur(24))
fg.resize((432, 432), Image.LANCZOS).save(ART / "icon-fg.png", optimize=True)
bg.resize((432, 432), Image.LANCZOS).save(ART / "icon-bg.png", optimize=True)
whole = Image.alpha_composite(bg.convert("RGBA"), fg).resize((432, 432), Image.LANCZOS).convert("RGB")
preview(whole, square.resize((512, 512), Image.LANCZOS)).save(ROOT / "Logs/icon-preview.png")
print("icons written")

# Play feature graphic (1024x500): the wide Gemini art (Release/Store/feature-art.jpeg), title in the open left half.
wide = Image.open(ROOT / "Release/Store/feature-art.jpeg").convert("RGB")
scale = 1024 / wide.width
wide = wide.resize((1024, round(wide.height * scale)), Image.LANCZOS)
top = (wide.height - 500) // 2
feature = wide.crop((0, top, 1024, top + 500))
column = feature.crop((0, 0, 540, 500))
words = title(column, "TINY", 150, 95, lambda bx: bx[2] - bx[0] <= 470, WHITE, 10)
title(column, "TRAINS", 150, words[3] + 14, lambda bx: bx[2] - bx[0] <= 480, YELLOW, 10)
feature.paste(column, (0, 0))
feature.save(ROOT / "Release/Store/feature-graphic.png", optimize=True)
print("feature graphic written")
