"""Asks an image model on Runware (runware.ai) for a sheet of new Axebot heads, many heads in one picture so
one request pays for all of them.

    python art/tools/runware_heads.py reference          # only builds the reference picture (free)
    python art/tools/runware_heads.py sheet close        # one sheet of heads near the original (costs money)
    python art/tools/runware_heads.py sheet silly --model seedream
    python art/tools/runware_heads.py sheet silly --model recraft --grid 3x2 --part 2   # heads 7-12, drawn bigger

The key is read from the RUNWARE_API_KEY environment variable, or from the file art/tools/.runware_key
(git-ignored). Sheets land in art/gen/heads/ with the request and what it cost beside them.

The reference picture is made from art/render/head/{body,head}.png, which
`pwsh tools/workshop_preview/run.ps1 head` renders from the real rig.
"""

import argparse
import base64
import json
import os
import sys
import time
import urllib.error
import urllib.request
import uuid
from pathlib import Path

from PIL import Image

REPO = Path(__file__).resolve().parents[2]
RENDER = REPO / "art" / "render" / "head"
OUT = REPO / "art" / "gen" / "heads"
KEY_FILE = Path(__file__).with_name(".runware_key")
API = "https://api.runware.ai/v1"

# Request shapes and prices from https://runware.ai/docs/models/<id>/schema.json on 2026-12-04.
MODELS = {
    # Billed by tokens ($30 per million image-output tokens): bigger and higher quality costs more, steeply.
    # 2048x1152 at medium quality cost $0.049 on 2026-12-04; "high" would be several times that.
    "gpt": {
        "air": "openai:gpt-image@2.6-sunburst", "width": 2048, "height": 1152, "estimate": 0.05,
        "settings": {"background": "transparent", "quality": "medium", "thinkingLevel": "high"},
    },
    # $0.035 per picture between 2.61 and 4.63 megapixels, plus $0.008 per reference picture.
    "seedream": {
        "air": "bytedance:seedream@5.5", "width": 2816, "height": 1584, "estimate": 0.043,
        "settings": {"background": "transparent"},
    },
    # The models below cannot leave the background see-through: they are asked for flat green instead.
    # $0.0504 per 2K picture. "resolution" takes the shape of the reference picture (16:9).
    "nanobanana": {
        "air": "google:nano-banana@2.1", "resolution": "2K", "estimate": 0.05, "flat_background": True,
        "settings": {"thinkingLevel": "high"},
    },
    # $0.04 per picture, 1K only. Takes its drawing style from the reference pictures.
    "recraft": {
        "air": "recraft:v4@styles", "width": 1344, "height": 768, "estimate": 0.04, "flat_background": True,
        "settings": {"styleMatch": "precise", "backgroundColor": {"rgb": [0, 255, 0]}},
    },
    # $0.03 per picture plus $0.003 per reference picture.
    "qwen": {
        "air": "alibaba:qwen-image@3.0", "width": 2048, "height": 1152, "estimate": 0.033, "flat_background": True,
        "settings": {"promptExtend": False},
    },
    # $0.0404 per picture plus $0.003 per reference picture.
    "luma": {
        "air": "luma:uni@1", "width": 2784, "height": 1504, "estimate": 0.043, "flat_background": True,
        "settings": {},
    },
}

# How many heads go on one sheet unless --grid says otherwise. A set holds twelve.
GRID = (4, 3)

SHARED = (
    "The reference picture shows a rusty iron robot from a hand-painted 2D game on the left, and on the right "
    "its head alone: an anvil with a long horn, glowing orange slits for eyes, sitting on a round collar plate. "
    "Draw a sprite sheet of {count} replacement heads for this robot, in a tidy grid of {columns} columns and "
    "{rows} rows, one head centred in each cell with clear empty space around it. No text, no labels, no "
    "numbers, no borders, no bodies: heads only.\n"
    "Paint them exactly the way the reference is painted, as if the same artist made them by hand: loose, "
    "slightly rough digital brushwork with visible uneven strokes; big simple chunky shapes; flat colour with "
    "only two or three tones per surface; soft dark outlines of uneven thickness; a little wobble and "
    "asymmetry. The same dark rust-red iron as the reference, with orange light glowing through a few slits, "
    "lit from the upper left. Avoid the look of generated game assets: no smooth airbrushed gradients, no "
    "glossy highlights or rim light, no dense rivets, scratches or tiny mechanical details, no perfect "
    "symmetry, no 3D-render shading.\n"
    "Every head is seen from the same three-quarter side view as the reference, facing right, is about as big "
    "as the reference head, and sits on the same plain round rust-red collar plate at the bottom, so any of "
    "them can be dropped onto the body in place of the original.{background}\n"
    "The heads, left to right, top to bottom:\n{heads}"
)

SETS = {
    # Near the original: the same anvil idea, pushed in different directions.
    "close": [
        "the original anvil head redrawn, as the baseline",
        "an anvil with two horns, one pointing forward and one back",
        "a taller, narrower anvil with a single wide glowing visor slit instead of the small slits",
        "a blacksmith's vise as a head, its jaws as the mouth, glowing slits above",
        "a furnace door head: a round riveted hatch with fire glowing behind a grille",
        "a heavy sledgehammer head lying sideways, glowing slits on its face",
        "an anvil head with a welder's mask flipped down over the face, one narrow glowing window",
        "a cast-iron bell as a head, a crack glowing orange",
        "an anvil head with a bent chimney pipe on top, a wisp of smoke",
        "a big iron padlock as a head, the keyhole glowing",
        "a knight's great helm of the same rusty iron, cross-shaped glowing visor",
        "a stubby anvil head with one huge round glowing eye like a furnace peephole",
    ],
    # Jokes, but still built from the same rusty iron so they sit on the same body.
    "silly": [
        "a duck's head hammered out of rusty iron plates, a wide flat bill, round glowing eyes, deadly serious",
        "a heroic toy-robot head: a helmet with a V-shaped crest on the brow, cheek vents, a face plate, glowing "
        "eye slit (an original design, not any existing character)",
        "an old tube television as a head, bent antenna, the screen glowing orange with a simple smiling face",
        "a toaster as a head with two slices of toast popping out, glowing coils as eyes",
        "a kettle as a head, the spout as the nose, steam puffing out",
        "a big spiral drill bit lying on its side as the whole head, its sharp point aimed to the right, two "
        "small glowing eyes near its thick end",
        "a shark's head of riveted iron plates, jagged sheet-metal teeth, a glowing eye",
        "a cat-eared helmet of rusty iron, glowing slit eyes, sheet-metal whiskers",
        "a rooster's head of scrap iron, a comb cut from a saw blade, glowing eye",
        "a rusty bucket turned upside down as a head, its flat bottom on top and its handle hanging down, two "
        "crude holes cut for glowing eyes",
        "a traffic light as a head, the three lamps glowing orange",
        "a skull forged from iron, glowing orange eye sockets, a riveted jaw",
    ],
    # Heads that pair with things in the mod (2026-12-07): six, for one 3x2 sheet. The first two are the
    # Hive head the Honeycomb Furnace event gives, two ways. nagis asked for no insects and nothing that
    # sets off a fear of clustered holes: smooth wax, at most one big sealed plate.
    "pairs": [
        "the robot's anvil head buried under smooth golden beeswax like a melted candle: thick rounded lobes "
        "of wax flow over its top and down its sides so only the tip of the horn and the front of the face "
        "show, ONE single big flat six-sided plate of glowing amber set in the wax on its side like a "
        "window, one thick drop of honey hanging from the horn's tip, the eye slits glowing amber. The wax "
        "is smooth and solid: no honeycomb pattern, no open cells, no holes, no dots, no insects",
        "an old dome-shaped beehive as a head: four fat smooth rounded rings of golden-ochre wax stacked one "
        "on another, each smaller than the one below, like a soft cone, banded with two thin rusty iron "
        "hoops; one small arched doorway at its front glowing amber as its single eye, a thick run of honey "
        "dripping down one side. Smooth and solid: no honeycomb pattern, no open cells, no holes, no dots, "
        "no insects",
        "the robot's anvil head wearing the hood of a patched, faded cloth cloak pulled up over it, the long "
        "horn poking out under the hood's edge, the face lost in the hood's shadow but for two glowing "
        "orange eye slits, one big clumsy stitched patch on the hood",
        "a boar's head hammered out of rusty iron plates: a flat round snout, two curved grey steel tusks "
        "pointing up, small pointed ears, small glowing orange eyes, grumpy",
        "two rough grey stone blocks stacked a little askew, moss on their top edges, the upper block with "
        "ONE big round eye in the middle of its front face glowing orange",
        "a black hole as a head: a flat pure-black ball with a thick tilted ring round it like a planet's "
        "ring, the ring glowing orange on one side and violet on the other, no face at all",
    ],
    # In the taste of the bucket, the head players wear most (2026-12-07): one plain found thing put on as
    # it is, a little askew, with no designed face, only crude holes for the glow to show through. Each sits
    # straight on the collar plate with no neck (a thin neck makes cut_heads.py blow the head up).
    "found": [
        "a dented old cooking pot worn upside down as a head: its flat closed bottom is on top and its open "
        "rim is at the bottom, its two small side handles stick out low down like ears, it sits a little "
        "askew, two crude round holes cut in its side for glowing eyes, nothing else",
        "a big rusty tin can as a head, its jagged cut-open lid bent up at the front like the peak of a cap, "
        "two crude round holes punched for glowing eyes, nothing else",
        "a clay flowerpot turned upside down as a head, chipped at the rim, one small green sprout with two "
        "leaves growing out of the drain hole on top, two crude round holes for glowing eyes, nothing else",
        "a battered traffic cone as a head, its tip bent over a little, one pale band round it, two crude "
        "round holes cut for glowing eyes, nothing else",
        "a wide tin funnel turned upside down as a head like a tin woodman's hat, its spout pointing up and "
        "bent a little, the wide rim resting on the collar, two crude round holes for glowing eyes, nothing "
        "else",
        "a small dented iron mailbox as a head, a round-topped box with its little flag raised at the side, "
        "its letter slot glowing orange as the eyes, nothing else",
    ],
}


# Said after the list of heads, per set. Without this one the model drew every found thing standing on a
# dish wider than itself, like a hat's brim.
NOTES = {
    "found": "IMPORTANT, for every one of these: the collar plate is SMALL, a short stubby ring clearly "
             "narrower than the thing sitting on it and mostly hidden under it. Never a wide dish, saucer "
             "or hat brim: nothing sticks out sideways past the thing itself at its foot. The things are "
             "big and fill their cells.",
}


def build_reference() -> Path:
    """The whole robot on the left, its head alone and larger on the right, on plain grey."""
    body = Image.open(RENDER / "body.png").convert("RGBA")
    head = Image.open(RENDER / "head.png").convert("RGBA")
    body = body.crop(body.getbbox())
    head = head.crop(head.getbbox())
    sheet = Image.new("RGBA", (1536, 864), (96, 92, 90, 255))
    body.thumbnail((640, 800), Image.LANCZOS)
    head.thumbnail((760, 520), Image.LANCZOS)
    sheet.alpha_composite(body, (40 + (640 - body.width) // 2, (864 - body.height) // 2))
    sheet.alpha_composite(head, (730 + (760 - head.width) // 2, (864 - head.height) // 2))
    OUT.mkdir(parents=True, exist_ok=True)
    path = OUT / "reference.png"
    sheet.convert("RGB").save(path)
    return path


def prompt_for(name: str, flat_background: bool, grid: tuple[int, int] = GRID, part: int = 1) -> str:
    columns, rows = grid
    every = SETS[name.split("_")[0]]
    heads = every[(part - 1) * columns * rows:part * columns * rows]
    if len(heads) != columns * rows:
        sys.exit(f"part {part} of a {columns}x{rows} grid does not fit the {len(every)} heads of this set")
    background = (
        " Plain flat pure green (#00FF00) background everywhere, with no shadows on it."
        if flat_background
        else " Transparent background, no ground and no cast shadows."
    )
    note = NOTES.get(name.split("_")[0])
    return SHARED.format(
        count=len(heads), columns=columns, rows=rows, background=background,
        heads="\n".join(f"{index + 1}. {text}" for index, text in enumerate(heads)),
    ) + (f"\n{note}" if note else "")


def api_key() -> str:
    key = os.environ.get("RUNWARE_API_KEY", "").strip()
    if not key and KEY_FILE.exists():
        key = KEY_FILE.read_text(encoding="utf-8").strip()
    if not key:
        sys.exit(f"No key: set RUNWARE_API_KEY or put the key in {KEY_FILE}")
    return key


def call(key: str, task: dict) -> dict:
    """Sends one task and returns its row of the answer."""
    request = urllib.request.Request(
        API, method="POST", data=json.dumps([task]).encode("utf-8"),
        headers={"Authorization": f"Bearer {key}", "Content-Type": "application/json"},
    )
    try:
        with urllib.request.urlopen(request, timeout=180) as response:
            answer = json.loads(response.read().decode("utf-8"))
    except urllib.error.HTTPError as error:
        sys.exit(f"{task['taskType']} failed: {error.code} {error.read().decode('utf-8', 'replace')[:800]}")
    if answer.get("errors"):
        sys.exit(f"{task['taskType']} failed: {json.dumps(answer['errors'], ensure_ascii=False)[:800]}")
    rows = answer.get("data") or [{}]
    return rows[0]


def make_sheet(name: str, model: str, dry_run: bool, grid: tuple[int, int] = GRID, part: int = 1) -> None:
    settings = MODELS[model]
    # Not rebuilt when it is there: several of these run side by side, and one would read a half-written file.
    reference = OUT / "reference.png"
    if not reference.exists():
        reference = build_reference()
    task = {
        "taskType": "imageInference",
        "taskUUID": str(uuid.uuid4()),
        "model": settings["air"],
        "positivePrompt": prompt_for(name, settings.get("flat_background", False), grid, part),
        "outputFormat": "PNG",
        "outputType": "URL",
        "includeCost": True,
        "deliveryMethod": "async",
    }
    if settings["settings"]:
        task["settings"] = settings["settings"]
    if "resolution" in settings:
        task["resolution"] = settings["resolution"]
    else:
        task["width"], task["height"] = settings["width"], settings["height"]
    size = settings.get("resolution") or f"{settings['width']}x{settings['height']}"
    piece = "" if grid == GRID else f"_{grid[0]}x{grid[1]}p{part}"
    stem = OUT / f"{name}_{model}{piece}_{time.strftime('%Y%m%d_%H%M%S')}"
    print(f"[{model}] {settings['air']}, {size}, {grid[0] * grid[1]} heads, "
          f"about ${settings['estimate']:.2f}", flush=True)
    if dry_run:
        print(task["positivePrompt"])
        print("(dry run: nothing sent)")
        return

    record = dict(task)
    key = api_key()
    encoded = base64.b64encode(reference.read_bytes()).decode("ascii")
    task["inputs"] = {"referenceImages": ["data:image/png;base64," + encoded]}
    row = call(key, task)
    wait = 4.0
    while row.get("status", "processing") == "processing" and not row.get("imageURL"):
        time.sleep(wait)
        wait = min(wait * 1.3, 15.0)
        row = call(key, {"taskType": "getResponse", "taskUUID": task["taskUUID"]})
        print(f"[{model}]  ", row.get("status", "?"), flush=True)

    record["answer"] = {name_: value for name_, value in row.items() if name_ != "imageBase64Data"}
    stem.with_suffix(".json").write_text(json.dumps(record, ensure_ascii=False, indent=2), encoding="utf-8")
    if not row.get("imageURL"):
        sys.exit(f"[{model}] no picture came back: {json.dumps(row, ensure_ascii=False)[:800]}")
    with urllib.request.urlopen(row["imageURL"], timeout=300) as response:
        stem.with_suffix(".png").write_bytes(response.read())
    print(f"[{model}] saved {stem.with_suffix('.png')} cost ${row.get('cost')}", flush=True)


def main() -> None:
    parser = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    commands = parser.add_subparsers(dest="command", required=True)
    commands.add_parser("reference")
    sheet = commands.add_parser("sheet")
    sheet.add_argument("set", choices=sorted(SETS))
    sheet.add_argument("--model", choices=sorted(MODELS), default="gpt")
    sheet.add_argument("--tag", default="", help="extra word for the file name, to tell rounds apart")
    sheet.add_argument("--grid", default=f"{GRID[0]}x{GRID[1]}", help="heads across x heads down, e.g. 3x2")
    sheet.add_argument("--part", type=int, default=1, help="which slice of the set, when the grid holds fewer")
    sheet.add_argument("--dry-run", action="store_true", help="print the request and its cost, send nothing")
    arguments = parser.parse_args()
    if arguments.command == "reference":
        print(build_reference())
    else:
        columns, rows = (int(number) for number in arguments.grid.lower().split("x"))
        make_sheet(arguments.set + (f"_{arguments.tag}" if arguments.tag else ""), arguments.model,
                   arguments.dry_run, (columns, rows), arguments.part)


if __name__ == "__main__":
    main()
