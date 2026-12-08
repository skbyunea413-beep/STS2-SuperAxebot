"""Puts together the mod's picture for the Steam Workshop: the Axebot and the word AXEBOT, lettered after the
game's own title (gold paint, barbed ends, a grey shadow down and to the left). Nothing is asked of an image
model: the Axebot is the preview's own render, the backdrop is the mod's own, the letters are the game's
Kreon Bold (an open font; read from a local copy of the game's files, not kept here) with barbs grown on
their corners.

    python art/tools/make_thumbnail.py            # the picture: art/render/thumbnail/thumbnail.png (and .jpg) and,
                                                  # at 420 x 420, SuperAxebot/mod_image.png: 초합금 장갑, the gold
                                                  # Axebot under the seven gems (alloy_gems, chosen 2026-12-08);
                                                  # wants `pwsh tools/workshop_preview/run.ps1 thumb -Move alloy_awakening` first
    python art/tools/make_thumbnail.py hammer     # the picture before that one: the Axebot standing before the golden hammer
    python art/tools/make_thumbnail.py letters    # the lettering alone
    python art/tools/make_thumbnail.py drafts     # the three first layouts (forge, burst, hammer)
    python art/tools/make_thumbnail.py swing      # the hammer on its way down instead (turned down: "just standing
                                                  # may be best"); wants `pwsh tools/workshop_preview/run.ps1 thumb` first
    python art/tools/make_thumbnail.py alloy      # three drafts of 초합금 장갑 (the seven gems, then the gold):
                                                  # alloy_gems.png, alloy_ring.png, alloy_split.png; wants
                                                  # `pwsh tools/workshop_preview/run.ps1 thumb -Move alloy_awakening` first
    python art/tools/make_thumbnail.py alloy_ring # another of those as the picture
"""

import math
import random
import sys
from pathlib import Path

import cv2
import numpy as np
from PIL import Image, ImageChops, ImageDraw, ImageFilter, ImageFont

REPO = Path(__file__).resolve().parents[2]
OUT = REPO / "art" / "render" / "thumbnail"
GAME = Path.home() / "Documents" / "STS2BetaPck_0.111.0_Recovered_20260825"
FONT = GAME / "fonts" / "kreon_bold.ttf"
SIZE = 1024
MOD_IMAGE = 420

GOLD_TOP = (255, 236, 84)
GOLD_LOW = (255, 170, 16)
GOLD_STREAK = (255, 248, 150)
GOLD_DEEP = (236, 128, 8)
SHADOW = (88, 76, 70)
RIM = (46, 24, 16)


def letter_mask(letter: str, height: int, squeeze: float, seed: int) -> Image.Image:
    """One letter, white on black, with barbs grown out of its sharp corners."""
    font = ImageFont.truetype(str(FONT), height)
    box = font.getbbox(letter)
    pad = height // 3
    mask = Image.new("L", (box[2] - box[0] + 2 * pad, box[3] - box[1] + 2 * pad), 0)
    ImageDraw.Draw(mask).text((pad - box[0], pad - box[1]), letter, font=font, fill=255)
    mask = mask.resize((max(1, round(mask.width * squeeze)), mask.height), Image.LANCZOS)

    rng = random.Random(seed)
    grid = np.array(mask)
    # The outsides only: a barb inside a letter's hole would close it.
    contours, _ = cv2.findContours((grid > 127).astype(np.uint8), cv2.RETR_EXTERNAL, cv2.CHAIN_APPROX_NONE)
    draw = ImageDraw.Draw(mask)
    for contour in contours:
        points = cv2.approxPolyDP(contour, height * 0.012, True).reshape(-1, 2).astype(float)
        count = len(points)
        if count < 3:
            continue
        # Which way round it runs says which side is the letter's inside.
        winding = cv2.contourArea(points.astype(np.float32), oriented=True)
        for i in range(count):
            before, here, after = points[i - 1], points[i], points[(i + 1) % count]
            to_before, to_after = before - here, after - here
            long_before, long_after = np.linalg.norm(to_before), np.linalg.norm(to_after)
            if min(long_before, long_after) < height * 0.035:
                continue
            to_before, to_after = to_before / long_before, to_after / long_after
            angle = math.degrees(math.acos(float(np.clip(np.dot(to_before, to_after), -1, 1))))
            turn = to_before[0] * to_after[1] - to_before[1] * to_after[0]
            # Only corners that stick out of the letter, and only sharp ones.
            if angle > 112 or turn * winding > 0 or rng.random() < 0.2:
                continue
            out = -(to_before + to_after)
            out /= max(np.linalg.norm(out), 1e-6)
            # A barb runs on sideways from the end of a stroke, a little up or down: the end is drawn out
            # to a point, as the title's are, rather than sprouting a thorn straight out of the corner.
            tip_way = np.array([1.0 if out[0] >= 0 else -1.0, out[1] * 0.5])
            tip_way /= np.linalg.norm(tip_way)
            reach = height * rng.uniform(0.06, 0.11)
            wide = height * rng.uniform(0.05, 0.065)
            tip = here + tip_way * reach
            draw.polygon([tuple(here + to_before * wide), tuple(tip), tuple(here + to_after * wide), tuple(here - out * wide * 0.5)], fill=255)
    return mask


def lettering(text: str, height: int, seed: int = 7) -> Image.Image:
    """The word, painted: see-through outside it. About `height` * 1.5 tall with its barbs and shadow."""
    rng = random.Random(seed)
    pieces = []
    for i, letter in enumerate(text):
        # The first letter stands taller, as the title's does; the rest wobble a little, as hand lettering does.
        scale = 1.2 if i == 0 else rng.uniform(0.94, 1.04)
        mask = letter_mask(letter, round(height * scale), 0.84, seed * 31 + i)
        mask = mask.rotate(rng.uniform(-3, 3), resample=Image.BICUBIC, expand=True)
        mask = mask.crop(mask.getbbox())
        pieces.append((mask, rng.uniform(-0.025, 0.025) * height))

    gap = -round(height * 0.035)  # the barbs of neighbours just reach into each other
    width = sum(mask.width for mask, _ in pieces) + gap * (len(pieces) - 1)
    tall = max(mask.height for mask, _ in pieces) + round(height * 0.2)
    word = Image.new("L", (width, tall), 0)
    x = 0
    for mask, lift in pieces:
        # Letters sit on one line: their feet are level, give or take.
        word.paste(ImageChops.lighter(word.crop((x, 0, x + mask.width, tall)), _fit(mask, tall, round(tall - mask.height - height * 0.08 + lift))), (x, 0))
        x += mask.width + gap
    word = word.crop(word.getbbox())
    # Fattened, so that it still reads when the picture is shown small; specks are closed up on the way.
    fat = max(1, height // 90)
    word = word.filter(ImageFilter.MaxFilter(fat * 2 + 1))
    margin = round(height * 0.14)
    full = Image.new("L", (word.width + 2 * margin, word.height + 2 * margin), 0)
    full.paste(word, (margin, margin))
    word = full

    # The paint: gold going to orange down the letters, in flat patches with a brush's streaks across them.
    w, h = word.size
    ys = np.linspace(0, 1, h)[:, None]
    xs = np.linspace(0, 1, w)[None, :]
    noise = _smooth_noise(w, h, max(8, height // 2), seed)
    fall = np.clip(ys * 1.15 - 0.1 + (noise - 0.5) * 0.3, 0, 1)
    fall = np.round(fall * 5) / 5  # flat steps
    paint = np.zeros((h, w, 3), np.float32)
    for c in range(3):
        paint[..., c] = GOLD_TOP[c] + (GOLD_LOW[c] - GOLD_TOP[c]) * fall
    # Streaks of the brush, running down to the left.
    slant = (xs * w * 0.55 + ys * h) / max(height * 0.5, 1)
    streak = ((slant + noise * 0.5) % 1.0 < 0.13) & (noise > 0.4)
    deep = ((slant * 0.8 + noise * 0.6 + 0.45) % 1.0 < 0.09) & (noise < 0.55)
    paint[streak] = GOLD_STREAK
    paint[deep] = GOLD_DEEP
    gold = Image.fromarray(paint.astype(np.uint8), "RGB")

    grow = max(2, height // 40)
    rim = word.filter(ImageFilter.MaxFilter(grow * 2 + 1))
    shade = word.filter(ImageFilter.MaxFilter(grow * 4 + 1))
    out = Image.new("RGBA", (w, h), (0, 0, 0, 0))
    drop = (-round(height * 0.045), round(height * 0.06))
    out.paste(Image.new("RGB", (w, h), SHADOW), drop, ImageChops.offset(shade, 0, 0))
    out.paste(Image.new("RGB", (w, h), RIM), (0, 0), rim)
    out.paste(gold, (0, 0), word)
    return out


def _fit(mask: Image.Image, tall: int, top: int) -> Image.Image:
    column = Image.new("L", (mask.width, tall), 0)
    column.paste(mask, (0, top))
    return column


def _smooth_noise(w: int, h: int, cell: int, seed: int) -> np.ndarray:
    rng = np.random.default_rng(seed)
    small = rng.random((h // cell + 2, w // cell + 2)).astype(np.float32)
    return cv2.resize(small, (w, h), interpolation=cv2.INTER_CUBIC).clip(0, 1)


def hero(tall: int) -> Image.Image:
    picture = Image.open(REPO / "art" / "render" / "idle.png").convert("RGBA")
    # The preview's label in the corner is not part of the Axebot.
    picture.paste((0, 0, 0, 0), (0, picture.height - 40, 200, picture.height))
    picture = picture.crop(picture.getbbox())
    return picture.resize((round(picture.width * tall / picture.height), tall), Image.LANCZOS)


def glow(size: int, colour, power: float, at=(0.5, 0.5), reach: float = 0.6) -> Image.Image:
    ys, xs = np.mgrid[0:size, 0:size].astype(np.float32) / size
    gone = np.sqrt((xs - at[0]) ** 2 + (ys - at[1]) ** 2) / reach
    alpha = np.clip(1 - gone, 0, 1) ** 1.6 * power
    layer = np.zeros((size, size, 4), np.uint8)
    layer[..., :3] = colour
    layer[..., 3] = (alpha * 255).astype(np.uint8)
    return Image.fromarray(layer, "RGBA")


def rays(size: int, light, dark, count: int = 18, at=(0.5, 0.5)) -> Image.Image:
    ys, xs = np.mgrid[0:size, 0:size].astype(np.float32)
    angle = np.arctan2(ys - at[1] * size, xs - at[0] * size)
    on = ((angle / (2 * math.pi) * count) % 1.0) < 0.5
    picture = np.zeros((size, size, 3), np.uint8)
    picture[:] = dark
    picture[on] = light
    return Image.fromarray(picture, "RGB")


def place(canvas: Image.Image, piece: Image.Image, middle, turn: float = 0.0) -> None:
    if turn:
        piece = piece.rotate(turn, resample=Image.BICUBIC, expand=True)
    canvas.alpha_composite(piece, (round(middle[0] - piece.width / 2), round(middle[1] - piece.height / 2)))


def word_wide(width: int, turn_seed: int = 7) -> Image.Image:
    word = lettering("AXEBOT", 420, turn_seed)
    return word.resize((width, round(word.height * width / word.width)), Image.LANCZOS)


def forge() -> Image.Image:
    """The Axebot in its forge, the word across its feet."""
    back = Image.open(REPO / "SuperAxebot" / "images" / "select" / "background.png").convert("RGB")
    side = back.height
    back = back.crop((back.width - side - 60, 0, back.width - 60, side)).resize((SIZE, SIZE), Image.LANCZOS)
    canvas = back.convert("RGBA")
    canvas.alpha_composite(glow(SIZE, (255, 150, 40), 0.75, (0.5, 0.42), 0.62))
    place(canvas, hero(760), (SIZE * 0.5, SIZE * 0.4))
    place(canvas, word_wide(1000), (SIZE * 0.5, SIZE * 0.82), 3)
    return canvas


def burst() -> Image.Image:
    """Rays behind, the word on top, the Axebot standing over its lower edge."""
    canvas = rays(SIZE, (255, 196, 84), (226, 120, 30), 20, (0.5, 0.58)).convert("RGBA")
    canvas.alpha_composite(glow(SIZE, (255, 240, 170), 0.9, (0.5, 0.58), 0.5))
    edge = glow(SIZE, (90, 30, 10), 1.0, (0.5, 0.5), 0.75)
    edge.putalpha(ImageChops.invert(edge.getchannel("A")).point(lambda value: int(value * 0.55)))
    canvas.alpha_composite(edge)
    place(canvas, word_wide(990), (SIZE * 0.5, SIZE * 0.19), 4)
    place(canvas, hero(730), (SIZE * 0.5, SIZE * 0.63))
    return canvas


def hammer() -> Image.Image:
    """The golden hammer across the back, the Axebot before it, the word below."""
    canvas = Image.new("RGBA", (SIZE, SIZE), (52, 22, 30, 255))
    canvas.alpha_composite(rays(SIZE, (104, 40, 40), (70, 28, 36), 16, (0.5, 0.45)).convert("RGBA"))
    canvas.alpha_composite(glow(SIZE, (255, 170, 50), 0.85, (0.5, 0.42), 0.6))
    gold = Image.open(REPO / "SuperAxebot" / "images" / "moves" / "golden_hammer.png").convert("RGBA")
    gold = gold.resize((1060, round(gold.height * 1060 / gold.width)), Image.LANCZOS)
    place(canvas, gold, (SIZE * 0.52, SIZE * 0.31), 22)
    place(canvas, hero(680), (SIZE * 0.4, SIZE * 0.5))
    place(canvas, word_wide(1004), (SIZE * 0.5, SIZE * 0.84), 3)
    return canvas


def swing(shot: str = "58") -> Image.Image:
    """The golden hammer on its way down, rockets lit (a still from the preview), the word across the foot
    of the picture."""
    canvas = Image.new("RGBA", (SIZE, SIZE), (52, 22, 30, 255))
    canvas.alpha_composite(rays(SIZE, (112, 42, 40), (72, 28, 36), 16, (0.46, 0.4)).convert("RGBA"))
    canvas.alpha_composite(glow(SIZE, (255, 170, 50), 0.9, (0.48, 0.4), 0.62))
    action = Image.open(OUT / "shots" / f"{shot}.png").convert("RGBA")
    # The scraps flying off behind are left out of the measure: the Axebot and its hammer fill the picture.
    solid = action.getchannel("A").point(lambda value: 255 if value > 40 else 0)
    box = solid.crop((round(action.width * 0.2), 0, action.width, action.height)).getbbox()
    left = round(action.width * 0.2) + box[0] - 220
    action = action.crop((max(0, left), max(0, box[1] - 40), min(action.width, round(action.width * 0.2) + box[2] + 20), box[3] + 20))
    wide = 1010
    action = action.resize((wide, round(action.height * wide / action.width)), Image.LANCZOS)
    place(canvas, action, (SIZE * 0.5, SIZE * 0.43))
    place(canvas, word_wide(1010), (SIZE * 0.5, SIZE * 0.835), 3)
    return canvas


# 초합금 장갑, from the preview's stills (art/render/thumbnail/shots/alloy_<frame>.png, 2048 square). The middle
# of the chest, where the rays and the ring come from, and the feet, in a still's own pixels.
CHEST = (1000, 1021)
RAINBOW = [(232, 65, 60), (240, 138, 42), (242, 212, 58), (79, 200, 80), (56, 200, 216), (63, 120, 232), (154, 82, 224)]
INK = (23, 20, 28)
NIGHT = (30, 22, 48)


def still(frame: int) -> Image.Image:
    return Image.open(OUT / "shots" / f"alloy_{frame:03}.png").convert("RGBA")


def lay(canvas: Image.Image, picture: Image.Image, size: float, chest) -> None:
    """A still on the canvas, `size` times as big, its chest at `chest`. What falls outside is lost."""
    wide = round(picture.width * size)
    picture = picture.resize((wide, wide), Image.LANCZOS)
    left, top = round(chest[0] - CHEST[0] * size), round(chest[1] - CHEST[1] * size)
    sheet = Image.new("RGBA", canvas.size, (0, 0, 0, 0))
    sheet.paste(picture, (left, top))
    canvas.alpha_composite(sheet)


def jewel(size: int, colour, tilt: float = 0.0) -> Image.Image:
    """A cut gem as the move draws it (AlloyAwakening.Jewel): a flat top, a wide girdle and a point."""
    big = size * 4
    picture = Image.new("RGBA", (big * 3, big * 3), (0, 0, 0, 0))
    draw = ImageDraw.Draw(picture)

    def shade(to, much):
        return tuple(round(c + (t - c) * much) for c, t in zip(colour, to))

    def points(*pairs):
        return [(big * 1.5 + x * big, big * 1.5 + y * big) for x, y in pairs]

    a, b, c, d, e, f, g = (-0.5, -0.72), (0.5, -0.72), (0.92, -0.2), (0.0, 1.0), (-0.92, -0.2), (-0.3, -0.2), (0.3, -0.2)
    white, black = (255, 255, 255), (0, 0, 0)
    draw.polygon(points((a[0] * 1.22, a[1] * 1.22 + 0.02), (b[0] * 1.22, b[1] * 1.22 + 0.02), (c[0] * 1.2, c[1] * 1.2), (0, 1.22), (e[0] * 1.2, e[1] * 1.2)), fill=INK)
    draw.polygon(points(a, b, c, e), fill=shade(white, 0.38))
    draw.polygon(points(a, f, e), fill=shade(white, 0.12))
    draw.polygon(points(b, c, g), fill=shade(black, 0.12))
    draw.polygon(points(e, f, d), fill=colour)
    draw.polygon(points(f, g, d), fill=shade(white, 0.2))
    draw.polygon(points(g, c, d), fill=shade(black, 0.3))
    draw.polygon(points((-0.32, -0.62), (0.05, -0.62), (-0.08, -0.42), (-0.4, -0.42)), fill=shade(white, 0.75))
    picture = picture.rotate(-tilt, resample=Image.BICUBIC)
    return picture.resize((size * 3, size * 3), Image.LANCZOS)


def night(at=(0.5, 0.43)) -> Image.Image:
    canvas = Image.new("RGBA", (SIZE, SIZE), NIGHT + (255,))
    canvas.alpha_composite(glow(SIZE, (120, 70, 150), 0.7, at, 0.75))
    return canvas


def alloy_gems() -> Image.Image:
    """The gold Axebot in its blaze, the prism's rays behind it to the edges, the seven gems in an arch over it."""
    canvas = night()
    chest = (SIZE * 0.5, SIZE * 0.45)
    # The rays from the burst, where they are widest; the Axebot and its blaze from a later still, on top,
    # where the glint that runs across the gold has gone by and the pose is held.
    lay(canvas, still(105), 0.7, chest)
    lay(canvas, still(132), 0.7, chest)
    for i, colour in enumerate(RAINBOW):
        turn = math.radians(-162 + 24 * i)
        at = (chest[0] + math.cos(turn) * 430, chest[1] + math.sin(turn) * 370 + 10)
        halo = glow(260, (255, 255, 255), 0.75, (0.5, 0.5), 0.5)
        place(canvas, halo, at)
        place(canvas, jewel(64, colour, (i - 3) * 9), at)
    place(canvas, word_wide(1004), (SIZE * 0.5, SIZE * 0.85), 3)
    return canvas


def alloy_ring() -> Image.Image:
    """The burst as the game shows it: the rainbow's ring whole round the gold Axebot, the rays through it."""
    canvas = night((0.5, 0.45))
    lay(canvas, still(100), 0.52, (SIZE * 0.5, SIZE * 0.45))
    place(canvas, word_wide(1004), (SIZE * 0.5, SIZE * 0.86), 3)
    return canvas


def alloy_split() -> Image.Image:
    """Before and after, side by side: the rusty Axebot ringed by the gems, and the gold one in its blaze."""
    before = Image.new("RGBA", (SIZE, SIZE), (26, 24, 40, 255))
    before.alpha_composite(glow(SIZE, (70, 80, 130), 0.7, (0.27, 0.5), 0.5))
    lay(before, still(66), 0.42, (SIZE * 0.26, SIZE * 0.5))
    after = Image.new("RGBA", (SIZE, SIZE), (92, 40, 22, 255))
    after.alpha_composite(rays(SIZE, (150, 70, 30), (104, 44, 26), 18, (0.72, 0.5)).convert("RGBA"))
    after.alpha_composite(glow(SIZE, (255, 200, 80), 0.8, (0.72, 0.5), 0.5))
    lay(after, still(132), 0.58, (SIZE * 0.72, SIZE * 0.52))
    # A slanted cut between them, with a bright edge.
    cut = Image.new("L", (SIZE, SIZE), 0)
    ImageDraw.Draw(cut).polygon([(SIZE * 0.56, 0), (SIZE, 0), (SIZE, SIZE), (SIZE * 0.42, SIZE)], fill=255)
    before.paste(after, (0, 0), cut)
    ImageDraw.Draw(before).line([(SIZE * 0.56, 0), (SIZE * 0.42, SIZE)], fill=(255, 244, 200, 255), width=10)
    place(before, word_wide(1004), (SIZE * 0.5, SIZE * 0.86), 3)
    return before


ALLOY = {"alloy_gems": alloy_gems, "alloy_ring": alloy_ring, "alloy_split": alloy_split}


def main() -> None:
    OUT.mkdir(parents=True, exist_ok=True)
    if len(sys.argv) > 1 and sys.argv[1] == "alloy":
        for name, make in ALLOY.items():
            make().convert("RGB").save(OUT / f"{name}.png")
            print(OUT / f"{name}.png")
        return

    if len(sys.argv) > 1 and sys.argv[1] == "letters":
        word = lettering("AXEBOT", 420)
        back = Image.new("RGBA", word.size, (58, 34, 34, 255))
        back.alpha_composite(word)
        back.save(OUT / "letters.png")
        print(OUT / "letters.png", word.size)
        return

    if len(sys.argv) > 1 and sys.argv[1] == "drafts":
        for name, make in (("forge", forge), ("burst", burst), ("hammer", hammer)):
            picture = make().convert("RGB")
            picture.save(OUT / f"{name}.png")
            print(OUT / f"{name}.png")
        return

    which = sys.argv[1] if len(sys.argv) > 1 else "alloy_gems"
    picture = (ALLOY[which]() if which in ALLOY else swing() if which == "swing" else hammer()).convert("RGB")
    picture.save(OUT / "thumbnail.png")
    # Steam wants the picture under a megabyte.
    picture.save(OUT / "thumbnail.jpg", quality=92)
    print(OUT / "thumbnail.png", (OUT / "thumbnail.png").stat().st_size, (OUT / "thumbnail.jpg").stat().st_size)
    # The picture the game's own list of mods shows.
    picture.resize((MOD_IMAGE, MOD_IMAGE), Image.LANCZOS).save(REPO / "SuperAxebot" / "mod_image.png")


if __name__ == "__main__":
    main()
