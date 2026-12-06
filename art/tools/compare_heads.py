"""Cuts the same few heads out of each generated sheet and lines them up at game size beside the real head.

    python art/tools/compare_heads.py <tag>      e.g. v2  ->  art/gen/heads/compare_<tag>.png
    python art/tools/compare_heads.py <tag> --all      every head of every sheet, not just four
"""
import glob
import os
import re
import sys

from PIL import Image, ImageDraw

from cut_heads import cells

HERE = os.path.dirname(os.path.abspath(__file__))
HEADS = os.path.join(HERE, "..", "gen", "heads")
ORIGINAL = os.path.join(HERE, "..", "render", "head", "head.png")
BACK = (52, 46, 44)
# The head's piece in the game's own picture sheet is 244 px across; this is the size it is seen at.
GAME = 244
PICKS = ["duck", "hero", "tv", "shark"]
# Sheets that came back five heads across instead of the four asked for.
FIVE_ACROSS = {"luma"}


def fit(piece, size):
    scale = size / max(piece.width, piece.height * 1.25)
    return piece.resize((max(1, round(piece.width * scale)), max(1, round(piece.height * scale))), Image.LANCZOS)


def main():
    tag = sys.argv[1] if len(sys.argv) > 1 else "v2"
    everything = "--all" in sys.argv
    sheets = sorted(p for p in glob.glob(os.path.join(HEADS, f"silly_{tag}_*.png")) if "preview" not in p)
    original = Image.open(ORIGINAL).convert("RGBA")
    original = original.crop(original.getbbox())

    rows = []
    for path in sheets:
        name = os.path.basename(path)
        model = name.split("_")[2]
        # A sheet made with --grid says so in its name, e.g. _3x2p1_.
        size = re.search(r"_(\d)x(\d)p(\d)_", name)
        across, down = (int(size[1]), int(size[2])) if size else (5 if model in FIVE_ACROSS else 4, 3)
        picture = Image.open(path)
        grid = cells(picture, across, down)
        if everything:
            where = [(y, x) for y in range(down) for x in range(across)]
        else:
            where = [(0, 0), (0, 1), (0, 2), (1, 3) if across == 5 else (1, 2)]
        rows.append((model + (f" {size[3]}" if size else ""), [grid[y][x] for y, x in where]))

    cell, label = 300, 150
    widest = max(len(pieces) for _, pieces in rows)
    out = Image.new("RGB", (label + cell * (widest + 1), 40 + cell * len(rows)), BACK)
    pen = ImageDraw.Draw(out)
    for i, name in enumerate(["original"] + ([] if everything else PICKS)):
        pen.text((label + cell * i + 10, 12), name, fill=(230, 220, 190))
    for r, (model, pieces) in enumerate(rows):
        pen.text((10, 40 + cell * r + cell // 2), model, fill=(230, 220, 190))
        for c, piece in enumerate([original] + pieces):
            small = fit(piece, GAME)
            x = label + cell * c + (cell - small.width) // 2
            y = 40 + cell * r + (cell - small.height) // 2
            out.paste(small, (x, y), small)

    target = os.path.join(HEADS, f"compare_{tag}.png")
    out.save(target)
    print("saved", os.path.normpath(target), out.size)


main()
