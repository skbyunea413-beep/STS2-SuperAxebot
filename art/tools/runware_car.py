"""Asks an image model on Runware for a sheet of ideas: the Axebot come apart and put back together as a
badly built car (for the move where it turns into one and runs the enemy down). Four ideas in one picture,
so one request pays for all of them. Ideas only: nothing here goes into the game as it is.

    python art/tools/runware_car.py                  # one sheet from GPT Image (about $0.05)
    python art/tools/runware_car.py --model recraft  # one in the reference's own paint (about $0.04)
    python art/tools/runware_car.py --dry-run        # print the request, send nothing

The key, the models and the reference picture (the whole robot and its head) are those of runware_heads.py.
Sheets land in art/gen/car/ with the request and what it cost beside them.
"""

import argparse
import base64
import json
import sys
import time
import urllib.request
import uuid

from runware_heads import MODELS, OUT as HEADS, REPO, api_key, build_reference, call

OUT = REPO / "art" / "gen" / "car"

PROMPT = (
    "The reference picture shows a rusty iron robot from a hand-painted 2D game on the left (a round ball of "
    "a body with glowing round joint sockets, an anvil for a head, two cone-shaped legs with grey claw toes, "
    "one arm ending in a grey double axe and one in a grey stone hammer), and on the right its anvil head "
    "alone.\n"
    "Draw a concept sheet of 4 ideas, in a tidy grid of 2 columns and 2 rows, one idea centred in each cell "
    "with clear empty space around it. In every idea this same robot has taken itself apart and bolted "
    "itself back together as a CLUMSY, BADLY BUILT CAR, the way a child would build a car out of a robot "
    "toy: lopsided, parts in the wrong places, wheels of different sizes, obviously the same robot. It is "
    "built only from the robot's own parts, nothing new added: the ball body, the joint sockets, the two "
    "cone legs, the claw toes, the two arms, the axe, the hammer. The anvil head is NOT changed at all: it "
    "sits on top of the car exactly as it is in the reference, horn pointing forward, like a driver's cab.\n"
    "Seen from the side, driving to the right, all wheels on the ground. No text, no labels, no numbers, no "
    "borders, no people.\n"
    "Paint it exactly the way the reference is painted, as if the same artist made it by hand: loose, "
    "slightly rough digital brushwork; big simple chunky shapes; flat colour with only two or three tones "
    "per surface; soft dark outlines; the same dark rust-red iron, grey stone and steel, and orange light "
    "glowing through slits. No smooth gradients, no glossy highlights, no dense rivets or tiny mechanical "
    "details, no 3D-render shading.{background}\n"
    "The ideas, left to right, top to bottom:\n"
    "1. The ball body lies low as the car's body and its four round glowing joint sockets have become the "
    "four wheels; the cone legs stick out of the back like two exhaust pipes; both arms still stick out of "
    "the front, holding the axe and the hammer up, ready to hit.\n"
    "2. A hot rod: the two cone legs lie flat side by side as a long bonnet in front, claw toes as a toothy "
    "front bumper; the ball body is the cabin at the back; the round axe head is one wheel and the hammer "
    "head is a clumsy square-ish wheel, so it limps.\n"
    "3. A three-wheeler: the ball body itself is one huge wheel in the middle that the whole thing rolls "
    "on, with the two cone legs as outriggers that each end in a small wheel made of claw toes; the arms "
    "swing the axe and the hammer on either side.\n"
    "4. A battering truck: the cone legs are folded under as a chassis rolling on four small joint-socket "
    "wheels; the hammer is fixed to the front as a ram and the axe as a plough blade under it; the ball "
    "body sits on top like a boiler."
)


def main() -> None:
    parser = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    parser.add_argument("--model", choices=sorted(MODELS), default="gpt")
    parser.add_argument("--dry-run", action="store_true", help="print the request and its cost, send nothing")
    arguments = parser.parse_args()

    settings = MODELS[arguments.model]
    background = (
        " Plain flat pure green (#00FF00) background everywhere."
        if settings.get("flat_background")
        else " Plain flat mid-grey background."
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
    extra = {name: value for name, value in settings["settings"].items() if name != "background"}
    if extra:
        task["settings"] = extra
    if "resolution" in settings:
        task["resolution"] = settings["resolution"]
    else:
        task["width"], task["height"] = settings["width"], settings["height"]
    print(f"[{arguments.model}] {settings['air']}, 4 ideas, about ${settings['estimate']:.2f}", flush=True)
    if arguments.dry_run:
        print(task["positivePrompt"])
        print("(dry run: nothing sent)")
        return

    reference = HEADS / "reference.png"
    if not reference.exists():
        reference = build_reference()
    OUT.mkdir(parents=True, exist_ok=True)
    stem = OUT / f"car_{arguments.model}_{time.strftime('%Y%m%d_%H%M%S')}"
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
