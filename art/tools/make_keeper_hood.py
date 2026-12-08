"""The hood of the Axebot that keeps shop, made out of the merchant's own: the merchant wears a mask in its
hood, and the Axebot wears the hood with its own head out of it and has put the mask down on the floor (the
user, 2026-12-08: "살라봇이 머리를 내놓고 후드를 제대로 쓴 모습으로 ... 가면은 바닥에 두고").

The merchant's hood and mask are one picture in its atlas ("head"). Three are cut from it, nothing is asked
of an image model:

    keeper_hood_back.png    the hood with the mask painted out: the dark inside of it. Goes behind the head.
    keeper_hood_front.png   the cloth alone, with a hole where the opening is. Goes in front of the head,
                            which shows through the hole and sticks out of it. Same size as the back, so that
                            one place fits both.
    keeper_hood_outline.png the hood's shape, a little larger, in the yellow of the outline the merchant gets
                            under the pointer. Goes behind the robe then, so that the hood is outlined with it.
    keeper_mask.png         the mask alone, laid flat on the floor, with its cords and its shadow.

    python art/tools/make_keeper_hood.py          # writes them to SuperAxebot/images/shop
    python art/tools/make_keeper_hood.py look     # and a sheet of them, art/render/shop/keeper_hood.png

The atlas read is the one of game 0.111 (a local copy of the game's files, not kept here): its pieces are
larger than 0.114's, which were exported again at 0.625.
"""

import sys
from pathlib import Path

import cv2
import numpy as np
from PIL import Image, ImageDraw, ImageFilter

REPO = Path(__file__).resolve().parents[2]
GAME = Path.home() / "Documents" / "STS2BetaPck_0.111.0_Recovered_20260825"
RIG = GAME / "animations" / "backgrounds" / "merchant_room" / "top" / "shop_merchant_top"
OUT = REPO / "SuperAxebot" / "images" / "shop"
PAD = 10
OUTLINE = (240, 200, 82)   # the merchant's outline skin, as the room shows it
OUTLINE_WIDE = 7           # in the hood's pixels: as wide as the robe's outline at the size the hood is worn
CORD = (66, 44, 46)
INSIDE_DEEP = np.array([17, 36, 78], np.float32)
INSIDE_LIT = np.array([27, 56, 112], np.float32)


def region(name: str) -> Image.Image:
    """One picture of the atlas, upright."""
    lines = (RIG.with_suffix(".atlas")).read_text(encoding="utf-8").splitlines()
    at = lines.index(name)
    bounds, turned = None, False
    for line in lines[at + 1:]:
        if ":" not in line:
            break
        key, value = line.split(":", 1)
        if key.strip() == "bounds":
            bounds = [int(number) for number in value.split(",")]
        elif key.strip() == "rotate":
            turned = value.strip() in ("90", "true")
    x, y, wide, tall = bounds
    page = Image.open(RIG.with_suffix(".png")).convert("RGBA")
    if turned:
        # Kept on its side in the page: as wide there as it is tall.
        return page.crop((x, y, x + tall, y + wide)).rotate(-90, expand=True)
    return page.crop((x, y, x + wide, y + tall))


def parts(hood: Image.Image):
    """Where the mask is, and where the opening is (the mask and the dark inside round it), as 0..1."""
    rgba = np.array(hood).astype(np.float32)
    rgb, alpha = rgba[..., :3], rgba[..., 3] / 255
    red, green, blue = rgb[..., 0], rgb[..., 1], rgb[..., 2]
    solid = alpha > 0.5
    # The cloth is blue through and through; the mask is cream, teal, pink and grey: not much bluer than red,
    # and light (the dark inside of the hood is nearly grey too).
    mask = solid & (blue - red < 70) & (rgb.max(axis=2) > 125)
    mask = cv2.morphologyEx(mask.astype(np.uint8), cv2.MORPH_OPEN, np.ones((3, 3), np.uint8))
    count, labels, stats, _ = cv2.connectedComponentsWithStats(mask)
    mask = labels == 1 + int(np.argmax(stats[1:, cv2.CC_STAT_AREA]))
    plain = mask.copy()
    mask = cv2.morphologyEx(mask.astype(np.uint8), cv2.MORPH_CLOSE, np.ones((7, 7), np.uint8)).astype(bool)
    # The inside: the dark blue that touches the mask.
    dark = solid & ~mask & (rgb.max(axis=2) < 118)
    near = cv2.dilate(mask.astype(np.uint8), np.ones((5, 5), np.uint8)).astype(bool)
    count, labels = cv2.connectedComponents((dark | near).astype(np.uint8))
    inside = np.zeros_like(mask)
    for label in np.unique(labels[mask]):
        if label:
            inside |= labels == label
    opening = cv2.morphologyEx((inside | mask).astype(np.uint8), cv2.MORPH_CLOSE, np.ones((9, 9), np.uint8)).astype(bool) & solid
    # The mask's far edge is the picture's edge: what little is left beyond the opening on that side is the
    # mask's own rim, not cloth, and goes with the opening.
    for y in range(opening.shape[0]):
        across = np.flatnonzero(opening[y])
        if len(across):
            left = np.flatnonzero(solid[y, :across[0]])
            if 0 < len(left) <= 10:
                opening[y, left] = True
    # The mask to lift out: its own colours only, none of the dark inside that the filling-in took along.
    return plain, opening, alpha


def soft(flags: np.ndarray, by: float) -> np.ndarray:
    return cv2.GaussianBlur(flags.astype(np.float32), (0, 0), by)


def hood_back(hood: Image.Image, opening: np.ndarray, alpha: np.ndarray) -> Image.Image:
    """The hood with its opening empty: dark inside, a little lighter toward the far edge where light gets in."""
    rgba = np.array(hood).astype(np.float32)
    tall, wide = opening.shape
    xs = np.linspace(0, 1, wide)[None, :]
    lit = np.clip(1 - xs * 2.2, 0, 1)[..., None]
    paint = INSIDE_DEEP + (INSIDE_LIT - INSIDE_DEEP) * lit * np.ones((tall, 1, 1), np.float32)
    # Darkest under the rim of the cloth: a shadow of the opening's edge, cast inward.
    edge = soft(~opening, 7)[..., None]
    paint = paint * (1 - 0.45 * np.clip(edge * 1.6, 0, 1))
    blend = soft(opening, 1.2)[..., None]
    rgba[..., :3] = rgba[..., :3] * (1 - blend) + paint * blend
    rgba[..., 3] = alpha * 255
    return Image.fromarray(rgba.clip(0, 255).astype(np.uint8), "RGBA")


def hood_front(hood: Image.Image, opening: np.ndarray, alpha: np.ndarray) -> Image.Image:
    rgba = np.array(hood).astype(np.float32)
    # The hole is a hair smaller than the opening, so that a rim of the dark inside shows round the head.
    hole = cv2.erode(opening.astype(np.uint8), np.ones((3, 3), np.uint8)).astype(bool)
    rgba[..., 3] = alpha * (1 - soft(hole, 0.9)) * 255
    # Nothing on the far side of the hole: the head comes out that way.
    for y in range(opening.shape[0]):
        across = np.flatnonzero(opening[y])
        if len(across):
            rgba[y, :across[0] + 4, 3] = 0
    # Specks left over from the cutting go: the cloth is one piece.
    count, labels, stats, _ = cv2.connectedComponentsWithStats((rgba[..., 3] > 40).astype(np.uint8))
    cloth = labels == 1 + int(np.argmax(stats[1:, cv2.CC_STAT_AREA]))
    rgba[..., 3] *= cv2.dilate(cloth.astype(np.uint8), np.ones((3, 3), np.uint8))
    return Image.fromarray(rgba.clip(0, 255).astype(np.uint8), "RGBA")


def mask_alone(hood: Image.Image, mask: np.ndarray) -> Image.Image:
    rgba = np.array(hood).astype(np.float32)
    rgba[..., 3] = np.minimum(rgba[..., 3], soft(mask, 0.8) * 255)
    picture = Image.fromarray(rgba.clip(0, 255).astype(np.uint8), "RGBA")
    return picture.crop(picture.getbbox())


def hood_outline(alpha: np.ndarray) -> Image.Image:
    """The hood's whole shape, larger by the outline's width, in the outline's yellow."""
    reach = 2 * OUTLINE_WIDE + 1
    wide = cv2.dilate((alpha > 0.5).astype(np.uint8), cv2.getStructuringElement(cv2.MORPH_ELLIPSE, (reach, reach)))
    rgba = np.zeros((*alpha.shape, 4), np.float32)
    rgba[..., :3] = OUTLINE
    rgba[..., 3] = soft(wide, 0.7) * 255
    return Image.fromarray(rgba.clip(0, 255).astype(np.uint8), "RGBA")


def cord(size, points) -> Image.Image:
    """A cord of the mask lying on the floor: a curve through four points (a cubic Bezier), drawn large and
    brought down so that it is smooth."""
    large = 4
    sheet = Image.new("L", (size[0] * large, size[1] * large), 0)
    pen = ImageDraw.Draw(sheet)
    (ax, ay), (bx, by), (cx, cy), (dx, dy) = points
    path = []
    for step in range(41):
        s = step / 40
        x = (1 - s) ** 3 * ax + 3 * (1 - s) ** 2 * s * bx + 3 * (1 - s) * s * s * cx + s ** 3 * dx
        y = (1 - s) ** 3 * ay + 3 * (1 - s) ** 2 * s * by + 3 * (1 - s) * s * s * cy + s ** 3 * dy
        path.append((x * large, y * large))
    pen.line(path, fill=255, width=3 * large, joint="curve")
    for x, y in (path[0], path[-1]):
        pen.ellipse((x - 1.5 * large, y - 1.5 * large, x + 1.5 * large, y + 1.5 * large), fill=255)
    return sheet.resize(size, Image.LANCZOS)


def laid_down(mask: Image.Image) -> Image.Image:
    """The mask on the floor, face up, seen from the room's height: turned on its side and flattened, its two
    cords lying where they fell, with a shadow under it."""
    lying = mask.rotate(78, resample=Image.BICUBIC, expand=True)
    lying = lying.crop(lying.getbbox())
    flat = lying.resize((lying.width, round(lying.height * 0.6)), Image.LANCZOS)
    left, top = 52, 20
    canvas = Image.new("RGBA", (flat.width + 2 * left, flat.height + top + 50), (0, 0, 0, 0))
    middle = top + flat.height * 0.5
    right = left + flat.width
    cords = Image.new("L", canvas.size, 0)
    for points in (
        [(left + 10, middle + 4), (left - 34, middle - 6), (left - 44, middle + 30), (left - 4, middle + 40)],
        [(right - 10, middle - 2), (right + 30, middle - 14), (right + 46, middle + 14), (right + 14, middle + 34)],
    ):
        cords = Image.composite(Image.new("L", canvas.size, 255), cords, cord(canvas.size, points))
    shade = Image.new("RGBA", canvas.size, (0, 0, 0, 0))
    shadow = Image.new("L", canvas.size, 0)
    shadow.paste(flat.getchannel("A"), (left + 4, top + 10))
    shadow = shadow.filter(ImageFilter.GaussianBlur(5)).point(lambda value: int(value * 0.5))
    shade.paste((18, 8, 14, 255), (0, 0), shadow)
    canvas.alpha_composite(shade)
    # The cords: a thin shadow of each, then the cord.
    under = Image.new("RGBA", canvas.size, (0, 0, 0, 0))
    under.paste((18, 8, 14, 255), (1, 3), cords.filter(ImageFilter.GaussianBlur(1.5)).point(lambda value: int(value * 0.45)))
    canvas.alpha_composite(under)
    string = Image.new("RGBA", canvas.size, (0, 0, 0, 0))
    string.paste((*CORD, 255), (0, 0), cords)
    canvas.alpha_composite(string)
    # Its thickness: the same shape again, darker, a little lower.
    rim = Image.new("RGBA", canvas.size, (0, 0, 0, 0))
    rim.paste((150, 146, 118, 255), (left, top + 7), flat.getchannel("A"))
    canvas.alpha_composite(rim)
    canvas.alpha_composite(flat, (left, top))
    return canvas


def main() -> None:
    hood = region("head")
    padded = Image.new("RGBA", (hood.width + 2 * PAD, hood.height + 2 * PAD), (0, 0, 0, 0))
    padded.paste(hood, (PAD, PAD))
    mask, opening, alpha = parts(padded)
    pieces = {
        "keeper_hood_back": hood_back(padded, opening, alpha),
        "keeper_hood_front": hood_front(padded, opening, alpha),
        "keeper_hood_outline": hood_outline(alpha),
        "keeper_mask": laid_down(mask_alone(padded, mask)),
    }
    OUT.mkdir(parents=True, exist_ok=True)
    for name, picture in pieces.items():
        picture.save(OUT / f"{name}.png")
        print(OUT / f"{name}.png", picture.size)

    if len(sys.argv) > 1 and sys.argv[1] == "look":
        size = 2
        shown = [padded, *pieces.values()]
        sheet = Image.new("RGBA", (sum(p.width for p in shown) * size + 20 * (len(shown) + 1), max(p.height for p in shown) * size + 40), (96, 70, 66, 255))
        x = 20
        for picture in shown:
            big = picture.resize((picture.width * size, picture.height * size), Image.LANCZOS)
            sheet.alpha_composite(big, (x, 20))
            x += big.width + 20
        look = REPO / "art" / "render" / "shop" / "keeper_hood.png"
        sheet.convert("RGB").save(look)
        print(look)


if __name__ == "__main__":
    main()
