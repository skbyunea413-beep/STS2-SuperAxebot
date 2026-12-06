"""Asks an image model on Runware for a sheet of ideas: what the Axebot looks like in 블랙홀 형상 (Black Hole
Form), after its own furnace hatch has opened on a black hole, swallowed it and turned it inside out. Four
ideas in one picture, so one request pays for all of them. Ideas only: nothing here goes into the game as it
is; the form is to be built in the game from the Axebot's own rig, a shader and shapes drawn in code.

    python art/tools/runware_blackhole.py                  # one sheet from GPT Image (about $0.05)
    python art/tools/runware_blackhole.py --model recraft  # one in the reference's own paint (about $0.04)
    python art/tools/runware_blackhole.py --set head       # the second sheet: a black hole for a head
    python art/tools/runware_blackhole.py --dry-run        # print the request, send nothing

The key, the models and the reference picture (the whole robot and its head) are those of runware_heads.py.
Sheets land in art/gen/blackhole/ with the request and what it cost beside them.
"""

import argparse
import base64
import json
import sys
import time
import urllib.request
import uuid

from runware_heads import MODELS, OUT as HEADS, REPO, api_key, build_reference, call

OUT = REPO / "art" / "gen" / "blackhole"

PROMPT = (
    "The reference picture shows a rusty iron robot from a hand-painted 2D game on the left (a round ball of "
    "a body with glowing round joint sockets and a grate over a furnace in its belly, an anvil for a head, "
    "two cone-shaped legs with grey claw toes, one arm ending in a grey double axe and one in a grey stone "
    "hammer), and on the right its anvil head alone.\n"
    "Draw a concept sheet of 4 ideas, in a tidy grid of 2 columns and 2 rows, one idea centred in each cell "
    "with clear empty space around it. Every idea is this same robot in its BLACK HOLE FORM: the furnace in "
    "its belly opened on a black hole, the black hole swallowed the robot whole, and the robot came back out "
    "turned INSIDE OUT, a cosmic being that bends the space around it. It must still read at a glance as "
    "the same robot: same build and proportions, the anvil head with its horn, the ball body, the cone legs, "
    "the axe arm and the hammer arm. Standing upright in the same calm pose as the reference, whole figure "
    "in view, seen from the same side. No text, no labels, no numbers, no borders, no people.\n"
    "Paint it the way the reference is painted, as if the same artist made it by hand: loose, slightly rough "
    "digital brushwork; big simple chunky shapes; flat colour with only two or three tones per surface; "
    "soft dark outlines. No smooth airbrushed gradients, no glossy highlights, no photo-real space "
    "photographs, no tiny details, no 3D-render shading. Colours: black and deep violet-blue for the void, "
    "a few flat stars, and hot orange to pale gold for the ring of burning matter round a black hole."
    "{background}\n"
    "The ideas, left to right, top to bottom:\n"
    "1. A window into space: the robot keeps its exact outline, but every iron surface is now flat black "
    "night sky with a few stars in it, as if the robot were a hole cut in the picture; what used to glow "
    "inside (the eye slits, the joint sockets, the furnace) now burns on the OUTSIDE as a thin hot "
    "orange-gold rim all along its outline. Where the belly grate was there is a round black hole with a "
    "bright tilted ring of fire around it.\n"
    "2. Event horizon: the ball body is gone and in its place is a perfectly black sphere with a wide, "
    "flat, tilted ring of burning orange-gold matter round it, like a ringed planet. The anvil head, the "
    "two arms and the two legs have come loose and hang in the air in their usual places around it, each "
    "one pulled long and thin toward the black sphere like stretched toffee, with thin streaks of light "
    "bending round the sphere.\n"
    "3. Inside out: the robot is literally turned inside out. Its glowing molten furnace insides are now "
    "its outer skin, white-gold hot and cracked like cooling lava, and its dark iron plates are sunk "
    "inside, seen through the cracks; the outline wobbles and ripples as if seen through hot air or "
    "water, with a second, fainter, shifted copy of the outline beside it; the belly is a black disc that "
    "the ripples circle around.\n"
    "4. Cosmic giant: the robot is made of dark violet-blue nebula with flat stars, its joints marked by "
    "bright stars joined with thin straight lines like a constellation; behind its anvil head stands a "
    "thin bright ring like a halo, the light of a black hole seen from the front, with a black disc in "
    "its middle; dust trails off its shoulders and curls into that ring."
)

# The second sheet, after the user's reaction to the first (2026-12-06): "what if the head itself were the
# black hole? The arms go in too, and giant imaginary arms of cosmic power come out."
PROMPT_HEAD = (
    "The reference picture shows a rusty iron robot from a hand-painted 2D game on the left (a round ball of "
    "a body with glowing round joint sockets and a grate over a furnace in its belly, an anvil for a head, "
    "two cone-shaped legs with grey claw toes, one arm ending in a grey double axe and one in a grey stone "
    "hammer), and on the right its anvil head alone.\n"
    "Draw a concept sheet of 4 ideas, in a tidy grid of 2 columns and 2 rows, one idea centred in each cell "
    "with clear empty space around it. Every idea is this same robot in its BLACK HOLE FORM, and in every "
    "idea three things are true. ONE: the anvil head is GONE; where the head was, a black hole floats just "
    "above the round collar plate: a perfectly black ball with a flat tilted ring of burning orange-gold "
    "matter round it. TWO: the robot's own iron arms, the axe and the hammer are GONE too, swallowed by the "
    "black hole: the round shoulder sockets are empty. THREE: in their place it has two GIANT PHANTOM ARMS "
    "made of cosmic energy, not solid: see-through night sky and nebula with stars in them, far bigger than "
    "the robot's old arms, each hand as big as the robot's whole body. The ball body and the two cone legs "
    "with their claw toes stay, standing upright in the same calm pose as the reference, whole figure and "
    "both giant arms in view, seen from the same side. No text, no labels, no numbers, no borders, no "
    "people.\n"
    "Paint it the way the reference is painted, as if the same artist made it by hand: loose, slightly rough "
    "digital brushwork; big simple chunky shapes; flat colour with only two or three tones per surface; "
    "soft dark outlines. No smooth airbrushed gradients, no glossy highlights, no photo-real space "
    "photographs, no tiny details, no 3D-render shading. Colours: black and deep violet-blue for the void, "
    "a few flat stars, and hot orange to pale gold for the ring of burning matter round the black hole."
    "{background}\n"
    "The ideas, left to right, top to bottom:\n"
    "1. The giant arms pour out of the black hole head itself, one to each side, like the arms of a titan "
    "hanging down past the small iron body, ending in huge open hands with thick blunt fingers that hover "
    "just above the ground. The body and legs are still plain rusty iron, so the cosmic arms stand out "
    "against them.\n"
    "2. The giant arms grow out of the two empty shoulder sockets, which burn orange-gold. They are "
    "violet-blue night sky with a bright thin outline, held up and bent like a strongman's, with huge "
    "fists; one fist holds an enormous phantom axe and the other an enormous phantom hammer, both only "
    "drawn in outlines of starlight, ghosts of the weapons that were swallowed.\n"
    "3. No upper arms at all: just two enormous hands floating free in the air beside the robot, cut off "
    "at the wrist, made of night sky with their finger joints marked by bright stars joined with thin "
    "lines like a constellation, one open and one a fist. The body and legs have turned to flat black "
    "night sky with a few stars and a thin burning orange-gold rim along their outline. The black hole "
    "head is large and its ring is wide, like the brim of a hat.\n"
    "4. The frightening one: the ring of burning matter round the black hole head unwinds into the arms. "
    "Two great arms of streaming orange-gold fire and dark dust spiral out of the ring, curl down round "
    "the body and end in huge clawed hands; the belly grate hangs open on blackness; thin streaks of "
    "light bend round the black hole."
)


def main() -> None:
    parser = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    parser.add_argument("--model", choices=sorted(MODELS), default="gpt")
    parser.add_argument("--set", choices=["form", "head"], default="form",
                        help="form: four different forms; head: four takes on a black hole for a head and giant phantom arms")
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
        "positivePrompt": (PROMPT if arguments.set == "form" else PROMPT_HEAD).format(background=background),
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
    stem = OUT / f"blackhole_{arguments.set}_{arguments.model}_{time.strftime('%Y%m%d_%H%M%S')}"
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
