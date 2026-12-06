"""Builds the Axebot's "hand" for the relic contest of a multiplayer run (pointing at a relic, then rock,
paper, scissors): its hammer arm, straight up, in the shape of the game's own hand pictures (422x1200, the
arm coming up from the bottom and fading out there). There is ONE picture for all four: whatever the Axebot
throws, it is the hammer, and nobody can tell which it was. That is the joke (the user's, 2026-12-06).

    python art/tools/make_hand.py     # -> SuperAxebot/images/charui/hand_axebot.png, and the joke laid out
                                      #    (the four "different" hands, named) in art/render/hand_axebot.jpg

The arm is put together from three pieces of the Axebot's own atlas (the rod of the upper arm, the cone of
the forearm, the hammer), read from a local copy of the game's files, turned upright and enlarged; the same
rig is what the mod's other character pictures are made from (make_ui_images.py). Free; no model is asked.
"""

from pathlib import Path

import cv2
import numpy as np
from PIL import Image, ImageDraw, ImageFont

REPO = Path(__file__).resolve().parents[2]
GAME = Path.home() / "Documents" / "STS2BetaPck_0.111.0_Recovered_20260825"
ATLAS = GAME / "animations" / "monsters" / "axebot" / "axe_bot.png"
OUT = REPO / "SuperAxebot" / "images" / "charui" / "hand_axebot.png"
LOOK = REPO / "art" / "render" / "hand_axebot.jpg"
FONT = GAME / "fonts" / "kor" / "GyeonggiCheonnyeonBatangBold.ttf"  # the game's, for the look only
NAMES = ["가리키기", "가위", "바위", "보"]

SIZE = (422, 1200)
AXIS = 205  # the arm's middle, from the left
GROW = 3.0  # how many times larger than in the atlas

# The pieces in the atlas (left, top, wide, tall) and the turn, in degrees clockwise, that stands each upright:
# the hammer's head up, the cone's wide end (where the hammer's shaft sits) up, the rod straight.
HAMMER = ((995, 179, 155, 130), 100.2)
CONE = ((995, 100, 108, 77), 115.0)
ROD = ((1105, 80, 62, 97), -27.8)


def piece(atlas: Image.Image, cut: tuple, turn: float, grow: float = GROW, tall: float = 1.0) -> Image.Image:
    """One piece, turned upright and enlarged (and made `tall` times longer). The enlarging keeps the flat
    paint flat and the outline crisp: colour and coverage are enlarged apart, the colour is smoothed without
    crossing its edges, and the coverage is steepened back into a clean edge."""
    left, top, wide, high = cut
    small = atlas.crop((left - 4, top - 4, left + wide + 4, top + high + 4))
    # Only this piece: its neighbours in the atlas come into the margin.
    mask = np.zeros((small.height, small.width), np.uint8)
    mask[4:-4, 4:-4] = 255
    small.putalpha(Image.fromarray(np.minimum(np.asarray(small)[..., 3], mask)))

    data = np.asarray(small).astype(np.float32) / 255.0
    cover = data[..., 3]
    paint = data[..., :3] * cover[..., None]
    size = (round(small.width * grow * 2), round(small.height * grow * 2))  # twice over, brought down at the end
    cover = cv2.resize(cover, size, interpolation=cv2.INTER_CUBIC)
    paint = cv2.resize(paint, size, interpolation=cv2.INTER_CUBIC)
    paint = np.clip(paint / np.maximum(cover[..., None], 0.02), 0.0, 1.0)
    paint = cv2.bilateralFilter(paint, 9, 0.06, 4.0)
    soft = cv2.GaussianBlur(paint, (0, 0), 3.0)
    paint = np.clip(paint + (paint - soft) * 0.6, 0.0, 1.0)
    cover = np.clip((cover - 0.5) * 3.0 + 0.5, 0.0, 1.0)

    big = Image.fromarray((np.dstack([paint, cover]) * 255).astype(np.uint8), "RGBA")
    big = big.rotate(-turn, resample=Image.BICUBIC, expand=True)
    big = big.crop(big.getbbox())
    return big.resize((round(big.width / 2), round(big.height / 2 * tall)), Image.LANCZOS)


def main() -> None:
    atlas = Image.open(ATLAS).convert("RGBA")
    hammer = piece(atlas, *HAMMER)
    cone = piece(atlas, *CONE)
    rod = piece(atlas, *ROD, tall=1.85)

    hand = Image.new("RGBA", SIZE, (0, 0, 0, 0))
    # The cone, the hammer in the notch of its wide end, and over them the rod, its round end on the hole
    # near the cone's narrow end (the elbow), as the rig has it.
    cone_top = 416
    hand.alpha_composite(cone, (AXIS - cone.width // 2, cone_top))
    hand.alpha_composite(hammer, (AXIS - hammer.width // 2, 14))
    hand.alpha_composite(rod, (AXIS - rod.width // 2 + 4, cone_top + cone.height - 112))

    # The arm fades out towards the bottom in a grain, as the game's do.
    data = np.asarray(hand).astype(np.float32)
    rows = np.arange(SIZE[1], dtype=np.float32)[:, None]
    fade = np.clip((1150.0 - rows) / 230.0, 0.0, 1.0)
    grain = np.random.default_rng(7).random((SIZE[1], SIZE[0]), dtype=np.float32)
    grain = cv2.GaussianBlur(grain, (0, 0), 0.8)
    grain = (grain - grain.min()) / (grain.max() - grain.min())
    keep = np.clip((fade * 1.6 - grain) * 4.0 + 0.5, 0.0, 1.0) * np.clip(fade * 3.0, 0.0, 1.0)
    data[..., 3] *= np.where(fade >= 1.0, 1.0, keep)
    hand = Image.fromarray(data.astype(np.uint8), "RGBA")

    OUT.parent.mkdir(parents=True, exist_ok=True)
    hand.save(OUT)
    LOOK.parent.mkdir(parents=True, exist_ok=True)
    # The four hands side by side, each with its name: the same picture four times.
    half = hand.resize((SIZE[0] * 2 // 3, SIZE[1] * 2 // 3), Image.LANCZOS)
    ground = Image.new("RGBA", (half.width * 4 + 100, 760), (30, 26, 34, 255))
    draw = ImageDraw.Draw(ground)
    font = ImageFont.truetype(str(FONT), 46)
    for i, name in enumerate(NAMES):
        left = 20 + i * (half.width + 20)
        ground.alpha_composite(half.crop((0, 0, half.width, 640)), (left, 20))
        draw.text((left + half.width // 2, 712), name, font=font, fill=(255, 244, 220), anchor="mm",
                  stroke_width=4, stroke_fill=(8, 6, 8))
    ground.convert("RGB").save(LOOK, quality=92)
    print(OUT, hand.getbbox())


if __name__ == "__main__":
    main()
