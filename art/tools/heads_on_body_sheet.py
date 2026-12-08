"""Lays the pictures of art/render/head/on_body (from `run.ps1 heads`) side by side as one picture."""
from pathlib import Path

from PIL import Image

FOLDER = Path(__file__).resolve().parents[1] / "render" / "head" / "on_body"
ORDER = "_own duck hero tv toaster kettle drill shark cat rooster bucket traffic_light skull pot can cone flowerpot".split()
BACK = (52, 46, 44)
# The part of each 1024 picture worth showing, and how many go in a row.
CROP = (130, 0, 900, 1010)
ACROSS = 7

names = [name for name in ORDER if (FOLDER / f"{name}.png").exists()]
width, height = (CROP[2] - CROP[0]) // 2, (CROP[3] - CROP[1]) // 2
down = -(-len(names) // ACROSS)
sheet = Image.new("RGB", (width * ACROSS, height * down), BACK)
for index, name in enumerate(names):
    picture = Image.open(FOLDER / f"{name}.png").convert("RGBA").crop(CROP).resize((width, height), Image.LANCZOS)
    sheet.paste(picture, ((index % ACROSS) * width, (index // ACROSS) * height), picture)
target = FOLDER.parent / "heads_on_body.png"
sheet.save(target)
print(target, sheet.size)
