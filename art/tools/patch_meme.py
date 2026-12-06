"""Mends the misspelt Korean on the joke poster GPT Image drew (art/gen/meme/proper_female_medium_20261206_205550.png):
the wrong syllable is painted out with what surrounds it and the right one is lettered in its place, in the
colours of the lettering beside it. Free; no model is asked.

    python art/tools/patch_meme.py     # -> art/render/steam/proper_female.png (and a .jpg)

What was wrong: 첨판 (첨탑), 레전도 (레전드), 절라봇 (잘라봇), 승인도 20젖! (승천 20급!) and 상건 (상인).
"""

from pathlib import Path

import cv2
import numpy as np
from PIL import Image, ImageChops, ImageDraw, ImageFilter, ImageFont

REPO = Path(__file__).resolve().parents[2]
SOURCE = REPO / "art" / "gen" / "meme" / "proper_female_medium_20261206_205550.png"
OUT = REPO / "art" / "render" / "steam"
FONT = "C:/Windows/Fonts/Apple-SD-Gothic-Neo-Bold.ttf"
UP = 4  # letters are drawn this many times larger and brought down, for smooth edges

# Each mend: the box painted out (left, top, right, bottom; None: only the dark letters inside `inked`), and the
# lines lettered in: (text, middle x, middle y, height of the letters, top colour, bottom colour, rim colour,
# rim width, how much fatter than the font).
MENDS = [
    {"erase": (400, 387, 426, 424),
     "lines": [("탑", 412, 405.5, 26.5, (255, 252, 190), (255, 204, 48), (38, 8, 48), 2.2, 0.5)]},
    {"erase": (140, 526, 186, 575),
     "lines": [("드", 161, 550.5, 36, (255, 248, 160), (255, 176, 16), (120, 8, 24), 3.0, 0.9)]},
    {"erase": (115, 750, 146, 786),
     "lines": [("잘", 131.5, 768.5, 27, (255, 244, 180), (238, 172, 62), (46, 18, 8), 2.2, 0.5)]},
    {"erase": None, "inked": (512, 698, 594, 770),
     "lines": [("승천", 553, 721, 25, (22, 10, 4), (22, 10, 4), None, 0, 0.6),
               ("20급!", 554, 750, 25, (22, 10, 4), (22, 10, 4), None, 0, 0.6)]},
    {"erase": (1322, 1461, 1351, 1502),
     "lines": [("인", 1336.5, 1481, 29, (255, 252, 240), (250, 240, 222), (12, 10, 52), 2.0, 0.5)]},
]


def paint_out(picture: np.ndarray, mend: dict) -> np.ndarray:
    mask = np.zeros(picture.shape[:2], np.uint8)
    if mend["erase"]:
        left, top, right, bottom = mend["erase"]
        mask[top:bottom, left:right] = 255
    else:
        left, top, right, bottom = mend["inked"]
        part = picture[top:bottom, left:right].astype(np.int32).sum(axis=2)
        dark = (part < 300).astype(np.uint8) * 255
        mask[top:bottom, left:right] = cv2.dilate(dark, np.ones((7, 7), np.uint8))
    return cv2.inpaint(picture, mask, 5, cv2.INPAINT_TELEA)


def letter(layer: Image.Image, line: tuple) -> None:
    text, x, y, tall, top, bottom, rim, rim_wide, fat = line
    # The font's size at which these letters are `tall` high.
    probe = ImageFont.truetype(FONT, 200)
    box = probe.getbbox(text)
    font = ImageFont.truetype(FONT, round(200 * tall * UP / (box[3] - box[1])))
    at = (round(x * UP), round(y * UP))
    shape = Image.new("L", layer.size, 0)
    ImageDraw.Draw(shape).text(at, text, font=font, fill=255, anchor="mm", stroke_width=round(fat * UP), stroke_fill=255)
    if rim:
        around = Image.new("L", layer.size, 0)
        ImageDraw.Draw(around).text(at, text, font=font, fill=255, anchor="mm", stroke_width=round((fat + rim_wide) * UP), stroke_fill=255)
        # A little soft dark under the letters too, as the poster's lettering has.
        shade = ImageChops.offset(around, 0, round(1.2 * UP)).filter(ImageFilter.GaussianBlur(1.0 * UP))
        layer.paste(Image.new("RGBA", layer.size, rim + (255,)), (0, 0), ImageChops.lighter(around, shade.point(lambda v: v * 3 // 4)))
    ys = np.nonzero(np.asarray(shape).max(axis=1))[0]
    ramp = np.clip((np.arange(layer.size[1]) - ys[0]) / max(1, ys[-1] - ys[0]), 0, 1)[:, None, None]
    colour = (np.array(top) * (1 - ramp) + np.array(bottom) * ramp).astype(np.uint8)
    fill = Image.fromarray(np.broadcast_to(colour, (layer.size[1], layer.size[0], 3)).copy(), "RGB").convert("RGBA")
    layer.paste(fill, (0, 0), shape)


def main() -> None:
    picture = cv2.imread(str(SOURCE), cv2.IMREAD_COLOR)
    for mend in MENDS:
        picture = paint_out(picture, mend)
    mended = Image.fromarray(cv2.cvtColor(picture, cv2.COLOR_BGR2RGB)).convert("RGBA")
    layer = Image.new("RGBA", (mended.width * UP, mended.height * UP), (0, 0, 0, 0))
    for mend in MENDS:
        for line in mend["lines"]:
            letter(layer, line)
    mended.alpha_composite(layer.resize(mended.size, Image.LANCZOS))
    OUT.mkdir(parents=True, exist_ok=True)
    mended.convert("RGB").save(OUT / "proper_female.png")
    mended.convert("RGB").save(OUT / "proper_female.jpg", quality=93)
    print(OUT / "proper_female.png")


if __name__ == "__main__":
    main()
