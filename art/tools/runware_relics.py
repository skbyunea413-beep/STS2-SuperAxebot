"""Asks an image model on Runware for a sheet of relic and potion icons, drawn the way the game's own relics
and potions are drawn. Twelve icons in one sheet (the mod's nine relics and three potions), so one request
pays for all of them.

    python art/tools/runware_relics.py reference --game <unpacked game folder>   # builds the reference (free)
    python art/tools/runware_relics.py sheet a                # one sheet from GPT Image (about $0.09)
    python art/tools/runware_relics.py sheet c                # twelve relics more (see MORE): two that had no
                                                              # picture, each drawn a few ways, and spares
    python art/tools/runware_relics.py sheet a --dry-run      # print the request, send nothing
    python art/tools/runware_relics.py cut <sheet.png>        # the twelve icons, each 256x256
    python art/tools/runware_relics.py show <sheet.png> ... --game <folder>   # a board to choose from
    python art/tools/runware_relics.py place <icon.png> <name>   # into the mod (spare_battery, ...)

What the game wants of a relic: images/relics/<id>.png (94x94), <id>_outline.png (the same shape about three
pixels fatter, filled white, as the game's own are) and images/relics/big/<id>.png (256x256). Of a potion: images/potions/<id>.png and
<id>_outline.png, 80x80 like the game's own (the game stretches them to its slot, and throws the first as it
is); while those are missing the potion borrows one of the game's bottles.

The reference is twelve of the game's relics over twelve of its potions, for the way they are drawn: they are
only read from the unpacked game folder and never copied into this repository (art/gen/relics/reference.png
and compare_*.png are git-ignored). The key and the models are those of runware_heads.py; the cutting is that
of runware_powers.py. Sheets land in art/gen/relics/ with the request and what it cost beside them.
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
from runware_powers import clean, lines

OUT = REPO / "art" / "gen" / "relics"
RELICS = REPO / "SuperAxebot" / "images" / "relics"
POTIONS = REPO / "SuperAxebot" / "images" / "potions"
REFERENCE = OUT / "reference.png"
GRID = (4, 3)
SIZE = (2048, 1536)

# The mod's relics and potions in the order they stand on a sheet: file name, the name the player reads, and
# whether it is a potion.
ITEMS = [
    ("superheated_furnace", "초고열 용광로", False),
    ("primordial_furnace", "태초의 용광로", False),
    ("toolbox", "공구함", False),
    ("spare_fuel_can", "예비 연료통", False),
    ("spare_battery", "예비 배터리", False),
    ("auto_reassembler", "자동 재조립기", False),
    ("high_voltage_coil", "고전압 코일", False),
    ("hot_blooded_booster", "열혈 부스터", False),
    ("illegal_mod_kit", "불법 개조 키트", False),
    ("molten_oil_potion", "고열 윤활유", True),
    ("assembly_kit_potion", "조립 키트", True),
    ("at_ampoule_potion", "초전자 앰플", True),
]

# Set "c" (2026-12-07): the two event relics that had no picture of their own (쓸만한 팔 borrowed the mod's
# plain relic.png), each drawn more than one way to choose from, and relics nothing uses yet, kept for later.
MORE = [
    ("salvaged_arm", "쓸만한 팔 1", False),
    ("salvaged_arm", "쓸만한 팔 2", False),
    ("salvaged_arm", "쓸만한 팔 3", False),
    ("honeypot", "꿀단지 1", False),
    ("honeypot", "꿀단지 2", False),
    ("spare_scrap_cube", "여분: 고철 덩이", False),
    ("spare_gauge", "여분: 압력계", False),
    ("spare_fan", "여분: 냉각 팬", False),
    ("spare_mask", "여분: 용접 마스크", False),
    ("spare_projector", "여분: 역장 발생기", False),
    ("spare_head", "여분: 예비 머리", False),
    ("spare_bolts", "여분: 볼트 주머니", False),
]


def items_of(sheet: Path) -> list[tuple[str, str, bool]]:
    """Which twelve a sheet holds, by the set its file name starts with."""
    return MORE if sheet.name.startswith("c_") else ITEMS


# The game's pictures the style is taken from, and a few to stand beside ours on the board.
STYLE_RELICS = ["anchor", "lantern", "bellows", "power_cell", "runic_capacitor", "cracked_core", "hand_drill",
                "sturdy_clamp", "miniature_cannon", "cauldron", "whetstone", "mercury_hourglass"]
STYLE_POTIONS = ["fire_potion", "block_potion", "energy_potion", "explosive_ampoule", "bone_brew",
                 "ghost_in_a_jar", "heart_of_iron", "liquid_bronze", "blessing_of_the_forge", "fortifier",
                 "strength_potion", "stable_serum"]
BESIDE_RELICS = ["anchor", "lantern", "bellows", "power_cell", "cauldron"]
BESIDE_POTIONS = ["fire_potion", "block_potion", "energy_potion"]

SHARED = (
    "The reference picture shows icons from a card game. Its top two rows are twelve RELICS (things the "
    "player carries); its bottom two rows are twelve POTIONS (bottles the player drinks or throws).\n"
    "Draw a sheet of 12 NEW icons for that same game, in a tidy grid of 4 columns and 3 rows, one icon "
    "centred in each cell with clear empty space around it, nothing crossing from one cell into the next. No "
    "text, no letters, no numbers, no labels, no borders, no cell lines. Transparent background.\n"
    "Draw them EXACTLY the way the reference icons are drawn, as if the same artist made them: ONE chunky "
    "object per icon, seen a little from above and tilted a little, that still reads when the icon is 64 "
    "pixels wide; a thick dark outline of slightly uneven weight round the whole silhouette, in a very dark "
    "tone of the object's own colour (not pure black), and a few thinner dark lines inside; flat colour "
    "fills, each colour in two or three flat tones with simple hard-edged shadow and light shapes; loose, "
    "slightly wobbly lines drawn by hand, not by a vector tool; simplified, fat, slightly lopsided "
    "proportions; warm saturated colours. They must NOT look like polished mobile-game or stock icons: no "
    "glossy 3D rendering, no smooth airbrushed gradients, no bevels, no glow, halo or haze round the icon, "
    "no drop shadow, no ground under it, no badge, circle or square behind it, no tiny fiddly details, no "
    "rows of rivets, no cloud of sparkles or particles round it. Every icon fills about four fifths of its "
    "cell and all are about the same size.\n"
    "Each icon in the list below is marked RELIC or POTION. A RELIC is drawn like the relics of the "
    "reference. A POTION is drawn like the potions of the reference: a glass bottle whose very SHAPE tells what it does, stopped "
    "with a cork unless said otherwise, tilted, filled most of the way with one bright flat-coloured liquid "
    "with a few bubbles or specks in it; the glass is drawn as a flat pale opaque colour, not see-through, "
    "and the bottle has a thin pale rim just outside its dark outline, as the reference potions have.\n"
    "All twelve belong to one character: a rusty iron robot with a furnace in its belly, an axe for one arm "
    "and a stone hammer for the other, which fights by erupting molten metal from the furnace, calls small "
    "spare robots to its side and guards itself with a force field (a tall eight-sided pane of amber-orange "
    "light). Its colours are rust-red iron, grey steel, and orange and yellow fire. Molten metal and fire "
    "are orange with a yellow middle, never white.\n"
    "The icons, left to right, top to bottom:\n{icons}"
)

SETS = {
    "a": [
        "RELIC. The robot's belly furnace as a thing of its own: a squat round drum of rust-red iron seen from "
        "the front, with a round hatch in which five vertical slits blaze orange, and a short stub of chimney "
        "on top with one flame tongue",
        "RELIC. That same furnace, but ancient and holy: the drum is dark charcoal stone bound with two gold "
        "bands, its vertical slits blaze bright golden yellow, and a crown of three tall golden flame tongues "
        "rises from its top",
        "RELIC. A dented steel-blue metal toolbox with its lid half open and an orange latch, a big wrench and "
        "the head of a stone hammer sticking out of it",
        "RELIC. A dented red fuel can (a jerry can) with a handle on top and a short spout, one orange drop "
        "hanging from the spout, a plain flame shape stamped on its side",
        "RELIC. A fat stubby battery standing upright: sky-blue body, copper cap with a nub on top, one big "
        "yellow lightning-bolt shape on its side",
        "RELIC. A red horseshoe magnet with grey steel tips, pulling two bolts, a nut and a small gear toward "
        "its ends, with two short curved motion lines",
        "RELIC. A small tesla coil: copper wire wound round a short post on a dark iron base, a grey steel ball "
        "on top, two thick teal lightning bolts jumping from the ball",
        "RELIC. A stubby red rocket booster with a bell-shaped nozzle, a red headband tied round its middle "
        "with the two ends fluttering, and a thick jet of orange flame from the nozzle",
        "RELIC. A black hard case half open, a strip of yellow-and-black hazard tape stuck across it, a "
        "glowing orange chip and a wrench peeking out of the gap",
        "POTION. A glass bottle shaped like a workshop oil can: a squat round body with a long thin spout bent "
        "to one side and a cork in the short neck on top, filled with glowing orange oil with yellow bubbles, "
        "one drop at the tip of the spout",
        "POTION. A glass jar shaped like a big six-sided nut, corked, filled with sky-blue liquid in which two "
        "small bolts and a little gear float",
        "POTION. A sealed glass ampoule with no cork: a slim six-sided crystal tube narrowing to a thin "
        "snap-off glass tip at the top, a steel band round its neck, filled with amber-orange liquid in which "
        "one lighter flat hexagon floats",
    ],
    "b": [
        "RELIC. The robot's furnace door alone: a thick round door of rust-red iron with one heavy hinge and "
        "vertical slits, hanging half open, orange fire with a yellow middle pouring out of the opening",
        "RELIC. An ancient furnace door: a round disc of black stone rimmed with gold, cracked, golden-yellow "
        "fire shining through its vertical slits and through the cracks, short gold spikes round its rim like "
        "the rays of a sun",
        "RELIC. An open rust-red toolbox with one tray swung out to the side, holding a wrench, a screwdriver "
        "with a yellow handle and a spare grey axe blade",
        "RELIC. A small fat orange oil drum with two ribs and a little tap near the bottom, a drop of fuel "
        "falling from the tap, its lid a darker orange",
        "RELIC. A boxy battery like a car battery: sky-blue case with two stubby terminals on top, a small "
        "yellow spark jumping between them, one lightning-bolt shape on its front",
        "RELIC. A small robot claw arm standing on a round iron base, bent at one elbow, its three-fingered "
        "claw lifting a little rust-red anvil-shaped robot head",
        "RELIC. A horseshoe-shaped electromagnet: a bent grey iron bar wound with thick copper coil, two teal "
        "lightning arcs jumping between its two ends",
        "RELIC. A red engine block shaped like a heart, with two short exhaust pipes on top shooting orange "
        "flames",
        "RELIC. A fat black chip with gold legs, crudely bolted onto an orange-hot gear with one big bolt, two "
        "loose wires sticking out, three orange sparks",
        "POTION. A glass bottle shaped like one big drop (round at the bottom, pointed toward the corked neck "
        "at the top), filled with glowing orange oil with a darker rust-brown swirl in it",
        "POTION. A glass bottle shaped like a gear wheel with eight blunt teeth, a short corked neck on top, "
        "filled with sky-blue liquid with pale bubbles",
        "POTION. A glass bottle shaped like a flat six-sided shield plate with a short corked neck on top, "
        "filled with amber-orange liquid marked with a few lighter hexagon cells like a honeycomb",
    ],
    # In the order of MORE.
    "c": [
        "RELIC. A robot's arm pulled off at the shoulder, lying tilted: a round grey ball joint at the "
        "shoulder end, a short rust-red iron upper arm, an elbow ring, a rust-red forearm, and at its end a "
        "big grey double-bladed axe head. Two short loose wires hang from the ball joint",
        "RELIC. A robot's arm sticking straight up out of a small heap of dirt and scrap, like a hand raised "
        "from a grave: rust-red iron forearm with a grey double-bladed axe head on top, the ring of its "
        "shoulder socket at the bottom glowing orange",
        "RELIC. A robot's arm with a grey stone hammer head at its end, a rust-red iron tube bent at the "
        "elbow, a grey ball joint at the shoulder, with a rag tied round the upper arm in a knot and a blank "
        "paper price tag hanging from it on a string",
        "RELIC. A honey pot made from a robot's belly furnace: a squat round drum of rust-red iron seen from "
        "the front, brim-full of amber honey that runs over its rim and down its front in three thick drops, "
        "warm amber glowing behind the vertical slits of its round hatch, a wooden honey dipper stuck in the "
        "top. The honey is smooth: no honeycomb, no cells, no holes, no insects",
        "RELIC. A small spare robot's round ball body of rust-red iron without head or limbs, used as a jar: "
        "a cork lid of golden beeswax on its neck hole, amber honey glowing behind the bars of its belly "
        "grate and oozing out of it in two thick drops. The honey is smooth: no honeycomb, no cells, no "
        "holes, no insects",
        "RELIC. A cube of scrap metal pressed by a crusher: crumpled grey steel and rust-red iron plates "
        "squashed into one neat block, one bent pipe and one gear showing on its faces",
        "RELIC. A round brass pressure gauge on a short pipe stub, its thick needle swung far over into a red "
        "zone, its glass face pale blue-grey, one small puff of steam at the pipe",
        "RELIC. A small round cooling fan in a rust-red iron frame, four fat grey steel blades, two short "
        "curved motion lines beside it",
        "RELIC. A welder's mask of dark blue-grey steel with a headband, seen from the front and a little "
        "from the side, its one narrow window glowing orange",
        "RELIC. A small projector: a squat rust-red iron box on three short legs with a grey steel dish on "
        "top, and floating above the dish one small tall eight-sided pane of amber-orange light made of two "
        "concentric rings",
        "RELIC. A spare robot head on a short iron stand: an anvil-shaped head of rust-red iron with a long "
        "horn pointing to the right and dark eye slits, sitting on a round collar plate on top of the stand",
        "RELIC. A small patched brown cloth pouch tied with a cord, open at the top, heaped with grey steel "
        "bolts, nuts and one small gear, two bolts lying beside it",
    ],
}


def build_reference(game: Path) -> Path:
    """Twelve of the game's relics over twelve of its potions, six to a row, on the grey the game shows them on."""
    cell = 256
    sheet = Image.new("RGBA", (6 * cell, 4 * cell), (58, 62, 70, 255))
    pictures = ([game / "images" / "relics" / f"{name}.png" for name in STYLE_RELICS]
                + [game / "images" / "potions" / "large" / f"{name}.png" for name in STYLE_POTIONS])
    for i, path in enumerate(pictures):
        icon = Image.open(path).convert("RGBA")
        icon.thumbnail((cell - 40, cell - 40), Image.LANCZOS)
        sheet.alpha_composite(icon, ((i % 6) * cell + (cell - icon.width) // 2, (i // 6) * cell + (cell - icon.height) // 2))
    OUT.mkdir(parents=True, exist_ok=True)
    sheet.convert("RGB").save(REFERENCE)
    return REFERENCE


def cut(sheet: Path) -> list[Image.Image]:
    """The twelve icons of a sheet in the order of ITEMS, each trimmed to what is drawn and set in the middle
    of a 256x256 square. A file <sheet>.order beside the sheet says which item each cell holds, should the
    model not have kept to the order (twelve numbers from 1, left to right, top to bottom)."""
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
    """Every sheet's icons side by side under their names, big and at the size the game shows them."""
    big, small, pad, head = 176, 64, 14, 44
    label = ImageFont.truetype("C:/Windows/Fonts/malgunbd.ttf", 19)
    note = ImageFont.truetype("C:/Windows/Fonts/malgun.ttf", 16)
    column = big + pad
    row = big + small + pad * 3
    left = 70
    board = Image.new("RGBA", (left + column * len(ITEMS) + pad, head + row * len(sheets) + (100 if game else 10)),
                      (58, 62, 70, 255))
    draw = ImageDraw.Draw(board)
    for i, (_, name, _) in enumerate(items_of(sheets[0])):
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
        top = head + row * len(sheets) + 18
        draw.text((left, top + small // 2), "게임 원래 그림 (같은 크기)", font=note, fill=(170, 176, 188), anchor="lm")
        beside = ([game / "images" / "relics" / f"{name}.png" for name in BESIDE_RELICS]
                  + [game / "images" / "potions" / "large" / f"{name}.png" for name in BESIDE_POTIONS])
        for i, path in enumerate(beside):
            icon = Image.open(path).convert("RGBA")
            board.alpha_composite(icon.resize((small, small), Image.LANCZOS), (left + 250 + i * (small + 26), top))
    path = OUT / f"compare_{time.strftime('%Y%m%d_%H%M%S')}.png"
    board.convert("RGB").save(path)
    return path


def fitted(picture: Image.Image, size: int, inside: int) -> Image.Image:
    """The picture's drawn part, as big as fits in a square of `inside`, in the middle of a square of `size`."""
    box = picture.getchannel("A").point(lambda a: 255 if a > 40 else 0).getbbox()
    drawn = picture.crop(box) if box else picture
    drawn.thumbnail((inside, inside), Image.LANCZOS)
    square = Image.new("RGBA", (size, size), (0, 0, 0, 0))
    square.alpha_composite(drawn, ((size - drawn.width) // 2, (size - drawn.height) // 2))
    return square


def outline(picture: Image.Image, fatter: int) -> Image.Image:
    """The picture's shape in white, `fatter` pixels fatter all round: what the game lays behind an icon."""
    alpha = picture.getchannel("A").filter(ImageFilter.MaxFilter(2 * fatter + 1))
    white = Image.new("RGBA", picture.size, (255, 255, 255, 0))
    white.putalpha(alpha)
    return white


def place(icon: Path, name: str) -> None:
    kinds = {item: potion for item, _, potion in ITEMS + MORE if not item.startswith("spare_")}
    if name not in kinds:
        sys.exit(f"{name} is not one of the mod's relics or potions")
    picture = Image.open(icon).convert("RGBA")
    if kinds[name]:
        POTIONS.mkdir(parents=True, exist_ok=True)
        small = fitted(picture, 80, 72)
        small.save(POTIONS / f"{name}.png")
        outline(small, 3).save(POTIONS / f"{name}_outline.png")
        print(f"placed potion {name}: {POTIONS / (name + '.png')} and its outline")
        return
    (RELICS / "big").mkdir(parents=True, exist_ok=True)
    fitted(picture, 256, 244).save(RELICS / "big" / f"{name}.png")
    small = fitted(picture, 94, 86)
    small.save(RELICS / f"{name}.png")
    outline(small, 3).save(RELICS / f"{name}_outline.png")
    print(f"placed relic {name}: {RELICS / (name + '.png')}, its outline and the big one")


def main() -> None:
    parser = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    commands = parser.add_subparsers(dest="command", required=True)
    reference = commands.add_parser("reference")
    reference.add_argument("--game", type=Path, required=True, help="the unpacked game folder (holds images/relics)")
    sheet = commands.add_parser("sheet")
    sheet.add_argument("set", choices=sorted(SETS))
    sheet.add_argument("--dry-run", action="store_true", help="print the request and its cost, send nothing")
    cutter = commands.add_parser("cut")
    cutter.add_argument("sheet", type=Path)
    shower = commands.add_parser("show")
    shower.add_argument("sheets", type=Path, nargs="+")
    shower.add_argument("--game", type=Path, help="the unpacked game folder, to put real icons beside ours")
    placer = commands.add_parser("place")
    placer.add_argument("icon", type=Path)
    placer.add_argument("name", help="the relic's or potion's id without the mod's prefix, in small letters")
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
        place(arguments.icon, arguments.name)
        return

    settings = MODELS["gpt"]
    width, height = SIZE
    task = {
        "taskType": "imageInference",
        "taskUUID": str(uuid.uuid4()),
        "model": settings["air"],
        "positivePrompt": SHARED.format(icons="\n".join(f"{i + 1}. {text}" for i, text in enumerate(SETS[arguments.set]))),
        "width": width,
        "height": height,
        "outputFormat": "PNG",
        "outputType": "URL",
        "includeCost": True,
        "deliveryMethod": "async",
        "settings": settings["settings"],
    }
    stem = OUT / f"{arguments.set}_gpt_{time.strftime('%Y%m%d_%H%M%S')}"
    print(f"[gpt] {settings['air']}, {width}x{height}, 12 icons, about $0.09", flush=True)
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
        print("[gpt]  ", row.get("status", "?"), flush=True)

    record["answer"] = {name: value for name, value in row.items() if name != "imageBase64Data"}
    stem.with_suffix(".json").write_text(json.dumps(record, ensure_ascii=False, indent=2), encoding="utf-8")
    if not row.get("imageURL"):
        sys.exit(f"[gpt] no picture came back: {json.dumps(row, ensure_ascii=False)[:800]}")
    with urllib.request.urlopen(row["imageURL"], timeout=300) as response:
        stem.with_suffix(".png").write_bytes(response.read())
    print(f"[gpt] saved {stem.with_suffix('.png')} cost ${row.get('cost')}", flush=True)


if __name__ == "__main__":
    main()
