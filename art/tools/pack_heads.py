"""Copies the head cards the mod ships from art/gen/heads/cut into SuperAxebot/images/heads, and makes the
small pictures the workshop screen lists them with (icons/<name>.png; icons/own.png is the Axebot's own head,
from art/render/head/head.png).

    python art/tools/pack_heads.py
"""
import shutil
from pathlib import Path

from PIL import Image

REPO = Path(__file__).resolve().parents[2]
CUT = REPO / "art" / "gen" / "heads" / "cut"
OWN = REPO / "art" / "render" / "head" / "head.png"
OUT = REPO / "SuperAxebot" / "images" / "heads"
# The heads in the mod, in the order the screen lists them. Keep in step with HeadStore.Ids.
HEADS = "duck hero tv toaster kettle shark cat rooster bucket traffic_light skull pot can cone flowerpot hive".split()
ICON = 256


def icon(picture: Image.Image) -> Image.Image:
    picture = picture.convert("RGBA")
    picture = picture.crop(picture.getbbox())
    picture.thumbnail((ICON, ICON), Image.LANCZOS)
    return picture


(OUT / "icons").mkdir(parents=True, exist_ok=True)
for name in HEADS:
    shutil.copy(CUT / f"{name}.png", OUT / f"{name}.png")
    icon(Image.open(CUT / f"{name}.png")).save(OUT / "icons" / f"{name}.png")
icon(Image.open(OWN)).save(OUT / "icons" / "own.png")
print(len(HEADS), "heads packed into", OUT)
