"""Gathers the funnier card pictures for the mod's Steam Workshop page: two sheets of twelve, each picture
with its card's name under it, in art/render/steam/ (cards_1.png, cards_2.png), and the pictures themselves
at full size in art/render/steam/cards/.

    python art/tools/make_card_sheets.py        # names in Korean
    python art/tools/make_card_sheets.py eng    # names in English (cards_1_eng.png, ...)

The names are set in the game's own fonts, read from a local copy of the game's files and not kept here.
"""

import json
import shutil
import sys
from pathlib import Path

from PIL import Image, ImageDraw, ImageFont

REPO = Path(__file__).resolve().parents[2]
ART = REPO / "SuperAxebot" / "images" / "card_portraits" / "big"
NAMES = REPO / "SuperAxebot" / "localization"
OUT = REPO / "art" / "render" / "steam"
GAME = Path.home() / "Documents" / "STS2BetaPck_0.111.0_Recovered_20260825"
FONTS = {"kor": GAME / "fonts" / "kor" / "GyeonggiCheonnyeonBatangBold.ttf", "eng": GAME / "fonts" / "kreon_bold.ttf"}

# The pictures with a joke in them (picked 2026-12-06 out of all 111; the user named the washing one).
SHEETS = [
    ["scrap_cleanse", "preheat_defend", "emergency_cool", "emp_jam",
     "golden_hammer_strike", "megaton_strike", "mass_deploy", "rush_order",
     "reserve_deploy", "sacrifice_cannon", "hot_swap", "field_repair"],
    ["lance_arm_part_card", "globe_arm_part_card", "crossbow_arm_part_card", "gripper_arm_part_card",
     "sword_arm_part_card", "scrap_dredge", "iron_fortress", "synchro_kick",
     "boot_up", "buddy_fetch", "hammer_uppercut", "force_reboot"],
]

WIDE, ACROSS = 1920, 4
EDGE, GAP, LABEL = 28, 18, 58
GROUND = (22, 16, 18)
INK = (255, 244, 220)


def sheet(cards: list[str], names: dict, font: ImageFont.FreeTypeFont) -> Image.Image:
    cell = (WIDE - 2 * EDGE - (ACROSS - 1) * GAP) // ACROSS
    tall = round(cell * 760 / 1000)
    rows = -(-len(cards) // ACROSS)
    picture = Image.new("RGB", (WIDE, 2 * EDGE + rows * (tall + LABEL) + (rows - 1) * GAP), GROUND)
    draw = ImageDraw.Draw(picture)
    for i, card in enumerate(cards):
        left = EDGE + (i % ACROSS) * (cell + GAP)
        top = EDGE + (i // ACROSS) * (tall + LABEL + GAP)
        art = Image.open(ART / f"{card}.png").convert("RGB").resize((cell, tall), Image.LANCZOS)
        draw.rectangle((left - 4, top - 4, left + cell + 3, top + tall + 3), fill=(6, 4, 5))
        picture.paste(art, (left, top))
        name = names[f"SUPERAXEBOT-{card.upper()}.title"]
        draw.text((left + cell // 2, top + tall + LABEL // 2 + 2), name, font=font, fill=INK, anchor="mm",
                  stroke_width=4, stroke_fill=(6, 4, 5))
    return picture


def main() -> None:
    language = sys.argv[1] if len(sys.argv) > 1 else "kor"
    names = json.loads((NAMES / language / "cards.json").read_text(encoding="utf-8"))
    font = ImageFont.truetype(str(FONTS[language]), 36)
    (OUT / "cards").mkdir(parents=True, exist_ok=True)
    for number, cards in enumerate(SHEETS, 1):
        target = OUT / (f"cards_{number}.png" if language == "kor" else f"cards_{number}_{language}.png")
        sheet(cards, names, font).save(target)
        print(target, f"{target.stat().st_size / 1e6:.1f} MB")
        for card in cards:
            shutil.copyfile(ART / f"{card}.png", OUT / "cards" / f"{card}.png")


if __name__ == "__main__":
    main()
