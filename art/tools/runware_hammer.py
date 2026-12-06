"""Asks an image model on Runware for the golden hammer of 황금 망치 타격 (Golden Hammer Strike): a giant
mechanical hammer of gold with rocket engines on the back of its head, a nod to the hammers of super robot
shows, of our own design. Four designs in one picture, so one request pays for all of them; one of them is
then cut out and goes into the game as the picture the move swings (its rocket fire is drawn in code).

    python art/tools/runware_hammer.py                  # one sheet from GPT Image (about $0.08)
    python art/tools/runware_hammer.py --model recraft  # one in the reference's own paint (about $0.04)
    python art/tools/runware_hammer.py --dry-run        # print the request, send nothing
    python art/tools/runware_hammer.py cut <sheet.png> 3   # the third design (left to right, top to bottom)
                                                            # into SuperAxebot/images/moves/golden_hammer.png,
                                                            # doubled by Real-ESRGAN on the way (about $0.001)

The key, the models and the reference picture (the whole robot and its head, for the paint only) are those
of runware_heads.py. Sheets land in art/gen/hammer/ with the request and what it cost beside them.
"""

import argparse
import base64
import json
import sys
import time
import urllib.request
import uuid
from pathlib import Path

from runware_heads import MODELS, OUT as HEADS, REPO, api_key, build_reference, call

OUT = REPO / "art" / "gen" / "hammer"
GAME = REPO / "SuperAxebot" / "images" / "moves" / "golden_hammer.png"
LONG = 1536  # how long the game's picture is, in pixels

PROMPT = (
    "The reference picture shows a rusty iron robot from a hand-painted 2D game on the left (a round ball of "
    "a body with glowing round joint sockets, an anvil for a head, two cone-shaped legs with grey claw toes, "
    "one arm ending in a grey double axe and one in a grey stone hammer), and on the right its anvil head "
    "alone. It is there for its paint and for scale only: do NOT draw the robot.\n"
    "Draw a sheet of 4 designs, in a tidy grid of 2 columns and 2 rows, one design centred in each cell with "
    "clear empty space around it. Every design is this robot's ULTIMATE WEAPON, alone, with nobody holding "
    "it: a GIANT MECHANICAL WAR HAMMER MADE OF GOLD, far bigger than the robot, the kind of absurdly "
    "over-built hammer a super robot calls down for its finishing blow. It is a machine, not a tool: a "
    "massive head of thick gold armour plates over dark steel works, with ROCKET ENGINES built into the "
    "back of the head to drive it down.\n"
    "Every design is laid out the same way, seen exactly from the side: the shaft lies HORIZONTAL with its "
    "grip at the LEFT end; the head is at the RIGHT end; the flat striking face is on the UNDERSIDE of the "
    "head, pointing straight DOWN; the rocket nozzles (three or four big engine bells) are on the TOP of "
    "the head, pointing straight UP. The engines are OFF: no flame, no smoke, no sparks, no glow trails, "
    "no motion lines. The whole hammer is in view, nothing cut off by the edge of its cell. The shaft is a "
    "thick dark steel tube, about as long as the head is wide times two, with a gold collar where it enters "
    "the head and a wrapped grip and a heavy pommel at the left end.\n"
    "Mechanical and proud, but readable at a glance: a few BIG details (hex bolts as big as fists, "
    "heat-sink fins, vents, a piston or two, a seam between armour plates, slits glowing orange like the "
    "robot's own), not many tiny ones. The striking face is thick, worn bright at its edge, with a pattern "
    "of blunt square teeth. No text, no letters, no numbers, no logos, no emblems, no faces, no people, no "
    "borders.\n"
    "Paint it the way the reference is painted, as if the same artist made it by hand: loose, slightly "
    "rough digital brushwork; big simple chunky shapes; flat colour with only two or three tones per "
    "surface; soft dark outlines. The gold is a warm, rich yellow gold, lit from above: pale gold on top "
    "faces, deep amber-brown in shadow; the works between the plates are dark steel and rust-red iron like "
    "the robot. No smooth gradients, no mirror-like chrome reflections, no lens flares, no sparkles, no "
    "3D-render shading.{background}\n"
    "The designs, left to right, top to bottom:\n"
    "1. A great square block of a head, like a bank vault: slab armour plates bolted at the corners, a "
    "row of four engine bells along the top, heat-sink fins on the side facing the viewer.\n"
    "2. A head like an enormous engine piston or a drum lying on its side: round end caps with a ring of "
    "bolts, a band of orange-glowing slits round the middle, three fat engine bells on top, the striking "
    "face a thick round-cornered foot under it.\n"
    "3. A head shaped after the robot's own anvil head, in gold: a long anvil block with its horn pointing "
    "right, three slits on its side glowing orange, engine bells on top where the anvil's face would be, "
    "a heavy square striking foot under it.\n"
    "4. A six-sided head with big gear teeth standing out all round its rim like a cogwheel seen side on, "
    "a round hub with a ring of bolts in the middle of the side facing the viewer, two huge engine bells "
    "on top with pipes running down into the head, a broad flat striking face under it."
)


def cut(sheet: Path, which: int) -> None:
    """One design of a sheet, its backdrop see-through, trimmed and made the game's size."""
    from PIL import Image

    from cut_heads import cells

    grid = cells(Image.open(sheet), 2, 2)
    piece = grid[(which - 1) // 2][(which - 1) % 2]
    if piece.width < 64:
        sys.exit(f"design {which} was not found on {sheet}")
    # The faint haze the model leaves round a thing on a see-through backdrop is dropped.
    alpha = piece.getchannel("A").point(lambda value: 0 if value < 48 else value)
    # The hammer is shown several times the size it was drawn at: its colours are doubled by an upscaler
    # (which takes no see-through pictures, so it is laid on a dark brown that does no harm at the rim), and
    # its outline is doubled plainly.
    flat = Image.new("RGB", piece.size, (70, 42, 24))
    flat.paste(piece.convert("RGB"), mask=alpha)
    OUT.mkdir(parents=True, exist_ok=True)
    flat.save(OUT / "chosen_flat.png")
    from runware_upscale import upscale

    big = Image.open(upscale(OUT / "chosen_flat.png", "esrgan", 2)).convert("RGBA")
    big.putalpha(alpha.resize(big.size, Image.LANCZOS))
    piece = big.resize((LONG, max(1, round(big.height * LONG / big.width))), Image.LANCZOS)
    GAME.parent.mkdir(parents=True, exist_ok=True)
    piece.save(GAME)
    (OUT / "chosen.json").write_text(json.dumps({"sheet": sheet.name, "design": which, "size": piece.size}, indent=2), encoding="utf-8")
    print(f"design {which} of {sheet.name} -> {GAME} ({piece.width}x{piece.height})")


def main() -> None:
    if len(sys.argv) > 1 and sys.argv[1] == "cut":
        cut(Path(sys.argv[2]), int(sys.argv[3]))
        return

    parser = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    parser.add_argument("--model", choices=sorted(MODELS), default="gpt")
    parser.add_argument("--dry-run", action="store_true", help="print the request and its cost, send nothing")
    arguments = parser.parse_args()

    settings = MODELS[arguments.model]
    background = (
        " Plain flat pure green (#00FF00) background everywhere, with no shadow on it."
        if settings.get("flat_background")
        else " Transparent background, with no shadow under anything."
    )
    task = {
        "taskType": "imageInference",
        "taskUUID": str(uuid.uuid4()),
        "model": settings["air"],
        "positivePrompt": PROMPT.format(background=background),
        "outputFormat": "PNG",
        "outputType": "URL",
        "includeCost": True,
        "deliveryMethod": "async",
    }
    if settings["settings"]:
        task["settings"] = dict(settings["settings"])
    if "resolution" in settings:
        task["resolution"] = settings["resolution"]
    else:
        task["width"], task["height"] = settings["width"], settings["height"]
    print(f"[{arguments.model}] {settings['air']}, 4 designs, about ${settings['estimate']:.2f}", flush=True)
    if arguments.dry_run:
        print(task["positivePrompt"])
        print("(dry run: nothing sent)")
        return

    reference = HEADS / "reference.png"
    if not reference.exists():
        reference = build_reference()
    OUT.mkdir(parents=True, exist_ok=True)
    stem = OUT / f"hammer_{arguments.model}_{time.strftime('%Y%m%d_%H%M%S')}"
    record = dict(task)
    key = api_key()
    task["inputs"] = {"referenceImages": ["data:image/png;base64," + base64.b64encode(reference.read_bytes()).decode("ascii")]}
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
