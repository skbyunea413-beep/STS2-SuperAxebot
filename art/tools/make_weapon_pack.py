"""The picture of the weapon card pack (SuperAxebotCode/Cards/Token/WeaponPack.cs): a fan of five of the
arms' own card pictures on a dark ground, made from what is already in the mod, so nothing is drawn or
bought for it. Writes card_portraits/weapon_pack.png (250x190) and card_portraits/big/weapon_pack.png
(1000x760).

    python art/tools/make_weapon_pack.py
"""
from pathlib import Path

from PIL import Image, ImageDraw, ImageFilter

ROOT = Path(__file__).resolve().parents[2]
PORTRAITS = ROOT / "SuperAxebot" / "images" / "card_portraits"
ARMS = ["crossbow", "shield", "lance", "globe", "spike"]  # left to right; the middle one is on top
SIZE = (1000, 760)


def card(name: str) -> Image.Image:
    """One arm's picture as a small card: rounded, with a brass edge."""
    art = Image.open(PORTRAITS / "big" / f"{name}_arm_part_card.png").convert("RGB").resize((400, 304), Image.LANCZOS)
    width, height, edge = 330, 440, 14
    face = Image.new("RGBA", (width, height), (58, 40, 30, 255))
    draw = ImageDraw.Draw(face)
    draw.rounded_rectangle((0, 0, width - 1, height - 1), 30, fill=(196, 150, 70, 255))
    draw.rounded_rectangle((edge, edge, width - 1 - edge, height - 1 - edge), 20, fill=(48, 33, 26, 255))
    crop = art.crop((50, 0, 350, 304)).resize((width - 2 * edge - 12, 306), Image.LANCZOS)
    face.paste(crop, (edge + 6, edge + 6))
    draw.rounded_rectangle((edge + 22, 344, width - edge - 22, 408), 12, fill=(92, 66, 46, 255))
    mask = Image.new("L", (width, height), 0)
    ImageDraw.Draw(mask).rounded_rectangle((0, 0, width - 1, height - 1), 30, fill=255)
    face.putalpha(mask)
    return face


def main() -> None:
    picture = Image.new("RGBA", SIZE, (24, 15, 14, 255))
    glow = Image.new("RGBA", SIZE, (0, 0, 0, 0))
    ImageDraw.Draw(glow).ellipse((150, 120, 850, 760), fill=(255, 130, 40, 150))
    picture.alpha_composite(glow.filter(ImageFilter.GaussianBlur(120)))
    # Outer cards first, the middle one last.
    spread = [(-34, 215, 250), (34, 785, 250), (-17, 350, 205), (17, 650, 205), (0, 500, 185)]
    order = [ARMS[0], ARMS[4], ARMS[1], ARMS[3], ARMS[2]]
    for name, (turn, x, y) in zip(order, spread):
        face = card(name).rotate(-turn, expand=True, resample=Image.BICUBIC)
        shadow = Image.new("RGBA", face.size, (0, 0, 0, 0))
        shadow.putalpha(face.getchannel("A").point(lambda value: value * 150 // 255))
        at = (x - face.width // 2, y + 190 - face.height // 2)
        picture.alpha_composite(shadow.filter(ImageFilter.GaussianBlur(14)), (at[0] + 10, at[1] + 16))
        picture.alpha_composite(face, at)
    big = picture.convert("RGB")
    big.save(PORTRAITS / "big" / "weapon_pack.png")
    big.resize((250, 190), Image.LANCZOS).save(PORTRAITS / "weapon_pack.png")
    print("wrote", PORTRAITS / "weapon_pack.png")


if __name__ == "__main__":
    main()
