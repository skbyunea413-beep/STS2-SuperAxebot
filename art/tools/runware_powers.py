"""Asks an image model on Runware for a sheet of power icons (the small pictures beside a creature that mark a
buff), drawn the way the game's own power icons are drawn. Twelve icons in one sheet, one for each of the
mod's powers, so one request pays for all of them.

    python art/tools/runware_powers.py reference --game <unpacked game folder>   # builds the reference (free)
    python art/tools/runware_powers.py sheet a                # one sheet from GPT Image (about $0.07)
    python art/tools/runware_powers.py sheet b --model seedream
    python art/tools/runware_powers.py sheet c                # the second twelve (see MORE)
    python art/tools/runware_powers.py sheet d                # the barrier in its true colour, and spares (see SPARE)
    python art/tools/runware_powers.py sheet a --dry-run      # print the request, send nothing
    python art/tools/runware_powers.py cut <sheet.png>        # the twelve icons, each 256x256
    python art/tools/runware_powers.py show <sheet.png> ... --game <folder>   # a board to choose from
    python art/tools/runware_powers.py place <icon.png> <power>   # into the mod (barrier_power, ...)
    python art/tools/runware_powers.py place <sheet.png>      # all twelve of a cut sheet, by its set

A power icon in the game is one 256x256 picture with a see-through background (the mod also wants a 64x64
one). The sets hold a different idea for each power, in the order of POWERS. The reference is twenty of the
game's own icons, for the way they are drawn: they are only read from the unpacked game folder and never
copied into this repository (art/gen/powers/reference.png and compare_*.png are git-ignored).

The key and the models are those of runware_heads.py. Sheets land in art/gen/powers/ with the request and
what it cost beside them.
"""

import argparse
import base64
import json
import sys
import time
import urllib.request
import uuid
from pathlib import Path

import numpy as np
from PIL import Image, ImageDraw, ImageFilter, ImageFont

from runware_heads import MODELS, REPO, api_key, call

OUT = REPO / "art" / "gen" / "powers"
ICONS = REPO / "SuperAxebot" / "images" / "powers"
REFERENCE = OUT / "reference.png"
GRID = (4, 3)
SIZES = {"gpt": (2048, 1536), "seedream": (2304, 1728), "recraft": (1152, 896)}

# The mod's powers in the order they stand on a sheet: file name, and the name the player reads.
POWERS = [
    ("barrier_power", "배리어"),
    ("furnace_charge_power", "용광로 출력"),
    ("wide_eruption_power", "광역 분출"),
    ("furnace_wall_power", "용광로 방벽"),
    ("overload_eruption_power", "과부하 주입"),
    ("superheated_core_power", "초열 노심"),
    ("double_eruption_power", "이중 분화"),
    ("gear_sync_power", "장비 동기화"),
    ("super_alloy_power", "초합금 장갑"),
    ("shadow_protocol_power", "쉐도우 프로토콜"),
    ("assembly_line_power", "양산 라인"),
    ("barrier_feedback_power", "역장 반사"),
]

# The second twelve (2026-12-06), the powers that came after the first sheets: set "c".
MORE = [
    ("absolute_domain_power", "절대영역"),
    ("black_hole_form_power", "블랙홀 형상"),
    ("combine_protocol_power", "합체 프로토콜"),
    ("dual_resonance_power", "양팔 공명"),
    ("field_converter_power", "역장 변환기"),
    ("guts_circuit_power", "근성 회로"),
    ("heavy_armor_power", "중량 장갑"),
    ("infinite_factory_power", "무한 공장"),
    ("iron_fortress_power", "철벽 요새"),
    ("overdrive_engine_power", "폭주 엔진"),
    ("steel_bond_power", "강철 연대"),
    ("supernova_reflect_power", "초신성 반사"),
]


# Set "d" (2026-12-07). The barrier the game shows is not teal: it is a tall eight-sided pane of concentric
# rings in the furnace's own glow colour, orange from the factory (Moves/View/Barrier.cs), and the first
# sheets drew every force field as a teal hexagon. So: the force-field icons again in orange (three tries at
# the barrier itself), and six icons no power uses yet, kept for powers to come. Only single icons of this
# sheet are placed (`place <icon.png> <power>`), never the whole sheet.
SPARE = [
    ("barrier_power", "배리어 1"),
    ("barrier_power", "배리어 2"),
    ("barrier_power", "배리어 3"),
    ("barrier_feedback_power", "역장 반사"),
    ("absolute_domain_power", "절대영역"),
    ("field_converter_power", "역장 변환기"),
    ("spare_scrap", "여분: 고철"),
    ("spare_stock", "여분: 재고"),
    ("spare_heat", "여분: 과열"),
    ("spare_oil", "여분: 기름"),
    ("spare_buddies", "여분: 동료"),
    ("spare_vent", "여분: 배기"),
]


def powers_of(sheet: Path) -> list[tuple[str, str]]:
    """Which twelve a sheet holds, by the set its file name starts with."""
    return MORE if sheet.name.startswith("c_") else SPARE if sheet.name.startswith("d_") else POWERS

# The game's icons the style is taken from.
STYLE = ["strength", "vulnerable", "weak", "plating", "thorns", "flame_barrier", "furnace", "the_bomb",
         "automation", "barricade", "buffer", "inferno", "pyre", "rampart", "hammer_time", "steam_eruption",
         "smokestack", "galvanic", "tank", "high_voltage"]
# A few more to stand beside ours on the board, at the size the game shows them.
BESIDE = ["strength", "vulnerable", "plating", "thorns", "buffer", "the_bomb", "inferno", "galvanic"]

SHARED = (
    "The reference picture shows twenty status icons from a card game: small icons shown beside a character "
    "to mark an effect it has.\n"
    "Draw a sheet of 12 NEW status icons for that same game, in a tidy grid of 4 columns and 3 rows, one icon "
    "centred in each cell with clear empty space around it, nothing crossing from one cell into the next. No "
    "text, no letters, no numbers, no labels, no borders, no cell lines.{background}\n"
    "Draw them EXACTLY the way the reference icons are drawn, as if the same artist made them: ONE bold simple "
    "object per icon that still reads when the icon is 32 pixels wide; a thick dark navy-blue outline (the "
    "navy of the reference, not black) of slightly uneven weight round the whole silhouette, and a few "
    "thinner navy lines inside; flat colour fills, each colour in two flat tones (the colour and one darker "
    "hard-edged shadow shape), nothing more; loose, slightly wobbly lines drawn by hand, not by a vector "
    "tool; chunky simplified proportions, a little lopsided; bright saturated colours. They must NOT look like "
    "polished mobile-game or stock vector icons: no rivets, bolts or screws, no glossy highlights or shine "
    "spots, no bevels, no gradients, no glow, halo or haze round the icon or behind it, no soft shading, no "
    "3D rendering, no texture, no drop shadows, no ground, no badge, circle or square behind the object, no "
    "tiny details, no sparkles or particles scattered around it. Every icon fills about four fifths of its "
    "cell and all are the same size.\n"
    "The icons belong to one character: a rusty iron robot with a furnace in its belly, an axe for one arm "
    "and a stone hammer for the other, which fights by erupting molten metal from the furnace. Wherever its "
    "furnace appears it is a round rust-red iron hatch with a few vertical slits glowing orange. Its colours "
    "are rust-red iron, grey steel, and orange and yellow fire. Its force field is a wall of light in that "
    "same warm amber-orange (never teal, never blue): a tall eight-sided pane made of concentric eight-sided "
    "rings, flat and hard-edged. Molten metal and fire are orange with a yellow middle, never white.\n"
    "The icons, left to right, top to bottom:\n{icons}"
)

SETS = {
    "a": [
        "a force-field shield: one flat hexagon pane of teal energy built from a few thick straight facets with "
        "sharp corners and a lighter rim",
        "the round furnace hatch seen from the front, its vertical slits blazing orange, three flame tongues "
        "rising from its top",
        "three thick jets of orange molten metal fanning out wide from one small iron nozzle at the bottom, "
        "like spread fingers",
        "a kite shield of rust-red iron with the furnace's glowing orange vertical slits across its middle",
        "a fat iron injector syringe full of glowing orange fuel, tilted, with one yellow lightning-bolt spark "
        "at its needle",
        "a round ball of yellow-orange molten core gripped by a rust-red iron ring with three claws, two heat "
        "squiggles above it",
        "two bursts of orange molten metal erupting side by side from a pair of short iron pipes, the second "
        "burst a little smaller",
        "a grey axe head and a small blue shield joined in a circle by two thick curved arrows chasing each "
        "other",
        "a chunky bent plate of blue-grey steel armour with a notch at the top and one four-pointed star mark "
        "on it",
        "the shadow of a small round robot holding up a little axe, as a flat violet-purple silhouette with a "
        "lighter lavender rim just inside its outline so that it shows on a dark background, two orange slit "
        "eyes",
        "a short conveyor belt seen from the side with two identical small rust-red anvils riding on it, a "
        "gear at each end",
        "a teal hexagon force-field pane with a thick orange arrow bouncing off it in a sharp V",
    ],
    "b": [
        "a teal energy shield shaped like a big cut gem seen from the front: a pointed-bottom shield of large "
        "flat angular facets",
        "a round iron pressure gauge, its thick needle swung far over into an orange zone, a small flame on "
        "top of it",
        "a wide low cone of rust-red iron like a volcano, erupting a broad arc of orange molten metal with "
        "three big droplets",
        "a short wall of four big rust-red iron bricks with orange molten light in the joints between them",
        "a squat iron fuel canister bulging and cracked, orange light in the cracks, a red warning band round "
        "it and two yellow lightning-bolt sparks",
        "a yellow-orange hot ball inside two crossed rust-red iron rings, like a small atom or gyroscope",
        "two identical flame-shaped bursts of orange molten metal overlapping, the one behind darker, like a "
        "doubled flame",
        "two meshing gears with their teeth locked together, one orange and one blue-grey",
        "a knight's breastplate of blue-grey steel with a gold rim and a small rust-red furnace hatch in its "
        "middle",
        "a grey double-bladed axe with a flat violet-purple shadow copy of itself offset behind it",
        "an open iron crate with three identical little rust-red anvil-shaped robot heads poking out of it in "
        "a row",
        "a teal hexagon force-field pane cracked and breaking into four big angular shards, an orange burst "
        "behind it",
    ],
    # The second twelve, in the order of MORE.
    "c": [
        "a big dome of teal force field built from a few flat angular facets, standing over one tiny rust-red "
        "iron anvil",
        "a black hole: a flat black disc with a thick tilted ring round it, the ring orange on one side and "
        "violet on the other, like a planet's ring",
        "two chunky jigsaw-puzzle pieces of iron snapping together, one rust-red and one blue-grey, one "
        "yellow lightning-bolt spark where they meet",
        "a grey double axe and a grey stone hammer crossed in an X, with one thick orange arc on the left of "
        "them and one on the right, like sound waves",
        "a kite shield split down its middle: the left half teal force-field facets, the right half grey "
        "steel, one thick orange arrow curving across it from left to right",
        "a heart made of rust-red iron plates, like a little engine, with one thick yellow lightning bolt "
        "across it",
        "a heavy iron weight: a fat dark blue-grey trapezoid block with a thick ring handle on top and a "
        "small shield shape on its front",
        "a small factory of rust-red iron with a saw-tooth roof and one fat chimney, the orange smoke from "
        "the chimney curling into a figure-of-eight loop",
        "a squat castle tower of rust-red iron with three square battlements on top and a gate glowing teal",
        "a chunky iron engine block with two short exhaust pipes on top, each shooting a tall orange flame",
        "two thick chain links locked together, one rust-red and one blue-grey",
        "a spiky eight-pointed star burst, orange with a yellow middle, with one thick teal U-turn arrow "
        "curving round in front of it",
    ],
    # The force field in its true colour, and six spares, in the order of SPARE. (Sets a to c above still
    # say teal in their own lines: they are what was drawn then.)
    "d": [
        "a force-field wall seen from the front: a tall eight-sided pane (an octagon stretched upward) of "
        "amber-orange light, built of three concentric eight-sided rings, lighter yellow-orange rings and "
        "darker orange rings by turns, a small eight-sided spot in the very middle",
        "the same force-field wall seen a little from the side, so the tall eight-sided pane looks narrow: "
        "two concentric eight-sided rings of amber-orange light with a pale yellow rim",
        "one single flat tall eight-sided plate of amber-orange light with a lighter yellow rim just inside "
        "its outline and one darker orange hard-edged shadow shape across its lower corner, nothing else",
        "a tall eight-sided force-field pane of amber-orange concentric rings with a thick steel-blue arrow "
        "bouncing off it in a sharp V",
        "a big dome of amber-orange force field built from a few flat eight-sided facets with lighter rims, "
        "standing over one tiny rust-red iron anvil",
        "a kite shield split down its middle: the left half amber-orange concentric force-field rings, the "
        "right half grey steel, one thick steel-blue arrow curving across it from left to right",
        "a jagged lump of scrap metal: a crumpled grey steel plate, a bent rust-red pipe and one fat bolt "
        "squashed together into one chunky clump",
        "an open wooden crate with one small round rust-red robot with an anvil-shaped head sitting in it, "
        "looking out over the edge, two orange slit eyes",
        "a fat thermometer of grey steel, its bulb and column filled orange right up to the top, two short "
        "heat squiggles beside it",
        "one fat drop of dark amber oil with a small grey gear inside it",
        "two small round rust-red robots with anvil-shaped heads standing shoulder to shoulder, the one "
        "behind a little darker, both with orange slit eyes",
        "a short bent rust-red iron exhaust pipe blowing out one big puffy pale grey cloud of steam",
    ],
}


def build_reference(game: Path) -> Path:
    """Twenty of the game's icons in a grid of five by four, on the grey the game shows them on."""
    folder = game / "images" / "powers"
    cell = 256
    sheet = Image.new("RGBA", (5 * cell, 4 * cell), (58, 62, 70, 255))
    for i, name in enumerate(STYLE):
        icon = Image.open(folder / f"{name}_power.png").convert("RGBA")
        icon.thumbnail((cell - 40, cell - 40), Image.LANCZOS)
        sheet.alpha_composite(icon, ((i % 5) * cell + (cell - icon.width) // 2, (i // 5) * cell + (cell - icon.height) // 2))
    OUT.mkdir(parents=True, exist_ok=True)
    sheet.convert("RGB").save(REFERENCE)
    return REFERENCE


def clean(picture: Image.Image) -> Image.Image:
    """The sheet with nothing but the icons on it: a flat background keyed out (whatever green the model made
    of the green it was asked for), or, where the model left the background see-through, the faint haze it
    likes to leave round each icon wiped away."""
    pixels = np.asarray(picture.convert("RGBA")).astype(np.int32)
    alpha = pixels[..., 3]
    if alpha.min() > 250:
        edge = np.concatenate([pixels[:6].reshape(-1, 4), pixels[-6:].reshape(-1, 4),
                               pixels[:, :6].reshape(-1, 4), pixels[:, -6:].reshape(-1, 4)])
        background = np.median(edge[:, :3], axis=0)
        away = np.abs(pixels[..., :3] - background).sum(axis=2)
        alpha = np.clip((away - 70) * 5, 0, 255)
        keyed = Image.fromarray(alpha.astype(np.uint8))
        # One pixel in from the edge, where the outline is still mixed with the background.
        alpha = np.asarray(keyed.filter(ImageFilter.MinFilter(3)).filter(ImageFilter.GaussianBlur(0.6))).astype(np.int32)
    else:
        alpha = np.clip((alpha - 150) * 3, 0, 255)
    pixels[..., 3] = alpha
    return Image.fromarray(pixels.astype(np.uint8), "RGBA")


def lines(empty: np.ndarray, parts: int) -> list[int]:
    """Where to cut a sheet into that many strips: through the clear space nearest to each even division."""
    size = len(empty)
    cuts = [0]
    for k in range(1, parts):
        even = size * k // parts
        reach = size // parts // 3
        best = even
        clear = [x for x in range(even - reach, even + reach) if empty[x]]
        if clear:
            # The middle of the run of clear space that the nearest clear line belongs to.
            near = min(clear, key=lambda x: abs(x - even))
            low = high = near
            while low - 1 >= 0 and empty[low - 1]:
                low -= 1
            while high + 1 < size and empty[high + 1]:
                high += 1
            best = (low + high) // 2
        cuts.append(best)
    return cuts + [size]


def cut(sheet: Path) -> list[Image.Image]:
    """The twelve icons of a sheet in the order of POWERS, each trimmed to what is drawn and set in the middle
    of a 256x256 square. A model does not always keep to the order it was given: a file <sheet>.order beside
    the sheet says which power each cell holds (twelve numbers from 1, left to right, top to bottom)."""
    picture = clean(Image.open(sheet))
    drawn = np.asarray(picture.getchannel("A")) > 40
    columns, rows = GRID
    across = lines(~drawn.any(axis=0), columns)
    down = lines(~drawn.any(axis=1), rows)
    order = sheet.with_suffix(".order")
    holds = [int(n) for n in order.read_text().split(",")] if order.exists() else list(range(1, columns * rows + 1))
    icons: list[Image.Image | None] = [None] * (columns * rows)
    for i in range(columns * rows):
        cell = picture.crop((across[i % columns], down[i // columns], across[i % columns + 1], down[i // columns + 1]))
        box = cell.getchannel("A").point(lambda a: 255 if a > 40 else 0).getbbox()
        if box:
            cell = cell.crop(box)
        cell.thumbnail((244, 244), Image.LANCZOS)
        icon = Image.new("RGBA", (256, 256), (0, 0, 0, 0))
        icon.alpha_composite(cell, ((256 - cell.width) // 2, (256 - cell.height) // 2))
        icon.save(sheet.with_name(f"{sheet.stem}_{holds[i]:02d}.png"))
        icons[holds[i] - 1] = icon
    return icons


def show(sheets: list[Path], game: Path | None) -> Path:
    """Every sheet's icons side by side under the powers' names, big and at the size the game shows them."""
    big, small, pad, head = 176, 56, 14, 44
    label = ImageFont.truetype("C:/Windows/Fonts/malgunbd.ttf", 20)
    note = ImageFont.truetype("C:/Windows/Fonts/malgun.ttf", 16)
    column = big + pad
    row = big + small + pad * 3
    left = 70
    board = Image.new("RGBA", (left + column * len(POWERS) + pad, head + row * len(sheets) + (90 if game else 10)),
                      (58, 62, 70, 255))
    draw = ImageDraw.Draw(board)
    for i, (_, name) in enumerate(powers_of(sheets[0])):
        draw.text((left + i * column + big // 2, head // 2), name, font=label, fill=(236, 226, 200), anchor="mm")
    for r, sheet in enumerate(sheets):
        top = head + r * row
        draw.text((left // 2, top + big // 2), "ABCDEFGH"[r], font=ImageFont.truetype("C:/Windows/Fonts/malgunbd.ttf", 44),
                  fill=(236, 226, 200), anchor="mm")
        for i, icon in enumerate(cut(sheet)):
            x = left + i * column
            board.alpha_composite(icon.resize((big, big), Image.LANCZOS), (x, top))
            board.alpha_composite(icon.resize((small, small), Image.LANCZOS), (x + (big - small) // 2, top + big + pad))
    if game:
        top = head + row * len(sheets) + 10
        draw.text((left, top + small // 2), "게임 원래 아이콘 (같은 크기)", font=note, fill=(170, 176, 188), anchor="lm")
        for i, name in enumerate(BESIDE):
            icon = Image.open(game / "images" / "powers" / f"{name}_power.png").convert("RGBA")
            board.alpha_composite(icon.resize((small, small), Image.LANCZOS), (left + 250 + i * (small + 22), top))
    path = OUT / f"compare_{time.strftime('%Y%m%d_%H%M%S')}.png"
    board.convert("RGB").save(path)
    return path


def place(icon: Path, power: str) -> None:
    if power not in [name for name, _ in POWERS + MORE]:
        sys.exit(f"{power} is not one of the mod's powers")
    picture = Image.open(icon).convert("RGBA")
    picture.resize((256, 256), Image.LANCZOS).save(ICONS / "big" / f"{power}.png")
    picture.resize((64, 64), Image.LANCZOS).save(ICONS / f"{power}.png")
    print(f"placed {power}: {ICONS / 'big' / (power + '.png')} and the 64x64 one beside the big folder")


def main() -> None:
    parser = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    commands = parser.add_subparsers(dest="command", required=True)
    reference = commands.add_parser("reference")
    reference.add_argument("--game", type=Path, required=True, help="the unpacked game folder (holds images/powers)")
    sheet = commands.add_parser("sheet")
    sheet.add_argument("set", choices=sorted(SETS))
    sheet.add_argument("--model", choices=sorted(SIZES), default="gpt")
    sheet.add_argument("--dry-run", action="store_true", help="print the request and its cost, send nothing")
    cutter = commands.add_parser("cut")
    cutter.add_argument("sheet", type=Path)
    shower = commands.add_parser("show")
    shower.add_argument("sheets", type=Path, nargs="+")
    shower.add_argument("--game", type=Path, help="the unpacked game folder, to put real icons beside ours")
    placer = commands.add_parser("place")
    placer.add_argument("icon", type=Path)
    placer.add_argument("power", nargs="?", help="the power's id without the mod's prefix, in small letters: "
                        "barrier_power. Left out: the first argument is a sheet, and all twelve of it go in")
    arguments = parser.parse_args()

    if arguments.command == "reference":
        print("reference:", build_reference(arguments.game))
        return
    if arguments.command == "cut":
        cut(arguments.sheet)
        return
    if arguments.command == "show":
        print("board:", show(arguments.sheets, arguments.game))
        return
    if arguments.command == "place":
        if arguments.power:
            place(arguments.icon, arguments.power)
            return
        if powers_of(arguments.icon) is SPARE:
            sys.exit("a sheet of set d holds tries and spares: place its icons one by one, with the power's name")
        cut(arguments.icon)
        for number, (power, _) in enumerate(powers_of(arguments.icon), 1):
            place(arguments.icon.with_name(f"{arguments.icon.stem}_{number:02d}.png"), power)
        return

    settings = MODELS[arguments.model]
    width, height = SIZES[arguments.model]
    flat = settings.get("flat_background", False)
    task = {
        "taskType": "imageInference",
        "taskUUID": str(uuid.uuid4()),
        "model": settings["air"],
        "positivePrompt": SHARED.format(
            background=(" Plain flat pure green (#00FF00) background everywhere, with no shadows on it." if flat
                        else " Transparent background."),
            icons="\n".join(f"{i + 1}. {text}" for i, text in enumerate(SETS[arguments.set]))),
        "width": width,
        "height": height,
        "outputFormat": "PNG",
        "outputType": "URL",
        "includeCost": True,
        "deliveryMethod": "async",
    }
    if settings["settings"]:
        task["settings"] = settings["settings"]
    stem = OUT / f"{arguments.set}_{arguments.model}_{time.strftime('%Y%m%d_%H%M%S')}"
    print(f"[{arguments.model}] {settings['air']}, {width}x{height}, 12 icons, about ${settings['estimate'] * 1.4:.2f}",
          flush=True)
    if arguments.dry_run:
        print(task["positivePrompt"])
        print("(dry run: nothing sent)")
        return
    if not REFERENCE.exists():
        sys.exit(f"{REFERENCE} is not there yet: build it first (the reference command).")

    record = dict(task)
    key = api_key()
    task["inputs"] = {"referenceImages": ["data:image/png;base64," + base64.b64encode(REFERENCE.read_bytes()).decode("ascii")]}
    row = call(key, task)
    wait = 4.0
    while row.get("status", "processing") == "processing" and not row.get("imageURL"):
        time.sleep(wait)
        wait = min(wait * 1.3, 15.0)
        row = call(key, {"taskType": "getResponse", "taskUUID": task["taskUUID"]})
        print(f"[{arguments.model}]  ", row.get("status", "?"), flush=True)

    record["answer"] = {name: value for name, value in row.items() if name != "imageBase64Data"}
    stem.with_suffix(".json").write_text(json.dumps(record, ensure_ascii=False, indent=2), encoding="utf-8")
    if not row.get("imageURL"):
        sys.exit(f"[{arguments.model}] no picture came back: {json.dumps(row, ensure_ascii=False)[:800]}")
    with urllib.request.urlopen(row["imageURL"], timeout=300) as response:
        stem.with_suffix(".png").write_bytes(response.read())
    print(f"[{arguments.model}] saved {stem.with_suffix('.png')} cost ${row.get('cost')}", flush=True)


if __name__ == "__main__":
    main()
