"""Asks an image model on Runware for the close-up pictures shown in the middle of a move (a "cut-in").

    python art/tools/runware_cutin.py faces             # 싱크로 킥: the two heads, diving (about $0.08)
    python art/tools/runware_cutin.py kick              # 싱크로 킥: the double kick coming at the viewer
    python art/tools/runware_cutin.py faces --dry-run   # print the request, send nothing
    python art/tools/runware_cutin.py place <picture.png> <faces|kick>   # into the mod

Each picture is the robots alone on a see-through background: the fire tearing past behind them and the
streaks over them are drawn by the move itself (SuperAxebotCode/Moves/View/SynchroKick.cs), so that they move.

The look, the reference, the key and the models are those of runware_select.py. Pictures land in art/gen/cutin/
with the request and what it cost beside them.
"""

import argparse
import sys
import time
import uuid
from pathlib import Path

from PIL import Image

from runware_cards import DESIGN, ROBOT
from runware_heads import MODELS, REPO
from runware_select import PAINTED, REFERENCE, send

OUT = REPO / "art" / "gen" / "cutin"
# Where the mod's moves look for their pictures.
MOD = REPO / "SuperAxebot" / "images" / "moves"

TWINS = (
    "There are TWO robots in the picture: two identical copies of this exact robot, twins, doing the same "
    "thing in perfect unison. Each must be exactly the robot of the reference:\n" + DESIGN
)

PICTURES = {
    "faces": {
        "size": (1536, 1024),
        "prompt": REFERENCE + (
            "Paint ONE new illustration, " + PAINTED + "\n"
            "It is the dramatic close-up before a finishing move: an EXTREME CLOSE-UP of the heads of two of "
            "these robots as they dive side by side through the air, toward the lower RIGHT of the picture. "
            "Only the two anvil heads, their collars and the top curve of each ball body are in the picture, "
            "enormous, cut off by the picture's edges; no arms, no tools, no legs in view. Both heads are "
            "tilted steeply the same way, horns thrust forward and down toward the lower right corner, like "
            "two divers leaning into the wind. The nearer robot is in the lower right and larger; the other is "
            "just behind it in the upper left, overlapped by it, the same pose exactly.\n"
            "The mood is fierce and heroic: the slits on the sides of the heads blaze orange-white, the iron "
            "is lit hard from the lower right by a fierce orange-yellow fire that is out of the picture, and "
            "the far sides fall into deep maroon shadow. Strong contrast.\n"
            + TWINS +
            "Do NOT paint speed lines, wind streaks, flames, smoke or sparks: those are added later.\n"
            "See-through background: only the two robots. No scenery, no text, no border."
        ),
    },
    "kick": {
        "size": (1536, 1024),
        "prompt": REFERENCE + (
            "Paint ONE new illustration, " + PAINTED + "\n"
            "It is the finishing move itself: two of these robots in a flying double kick, side by side, their "
            "poses the same like synchronized divers, plunging diagonally from the upper LEFT of the picture "
            "to the lower RIGHT, feet first. The viewer is just in front of and below their feet, looking up "
            "along the kick with strong perspective: each robot thrusts ONE leg dead straight toward the lower "
            "right corner, so that the undersides of the two leading clawed feet are huge in the lower right "
            "foreground, side by side; its other leg is tucked up under the ball body. The ball bodies are "
            "further off toward the upper left and smaller, the heads beyond them with their horns pointing "
            "down along the kick, and the arms are flung back and up toward the upper left, axe and hammer "
            "trailing behind. The whole of both robots fits in the picture except that the two leading feet "
            "may run off the lower right edge.\n"
            "The mood is fierce and heroic: belly grates, sockets and head slits blaze orange-white, the iron "
            "is lit hard from the lower right by a fierce orange-yellow fire that is out of the picture, and "
            "the far sides fall into deep maroon shadow. Strong contrast.\n"
            + TWINS +
            "Do NOT paint speed lines, wind streaks, flames, smoke or sparks: those are added later.\n"
            "See-through background: only the two robots. No ground, no scenery, no text, no border."
        ),
    },
}


def place(picture: Path, name: str) -> None:
    """Into the mod, at a size the game need not shrink much: 1280 wide."""
    image = Image.open(picture).convert("RGBA")
    width = 1280
    image = image.resize((width, round(image.height * width / image.width)), Image.LANCZOS)
    MOD.mkdir(parents=True, exist_ok=True)
    target = MOD / f"synchro_{name}.png"
    image.save(target)
    print(f"{target} {image.size}")


def main() -> None:
    parser = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    parser.add_argument("picture", help="faces, kick or place")
    parser.add_argument("rest", nargs="*")
    parser.add_argument("--dry-run", action="store_true", help="print the request and its cost, send nothing")
    arguments = parser.parse_args()

    if arguments.picture == "place":
        place(Path(arguments.rest[0]), arguments.rest[1])
        return

    picture = PICTURES[arguments.picture]
    settings = MODELS["gpt"]
    width, height = picture["size"]
    task = {
        "taskType": "imageInference",
        "taskUUID": str(uuid.uuid4()),
        "outputFormat": "PNG",
        "outputType": "URL",
        "includeCost": True,
        "deliveryMethod": "async",
        "model": settings["air"],
        "positivePrompt": picture["prompt"],
        "width": width,
        "height": height,
    }
    if settings["settings"]:
        task["settings"] = dict(settings["settings"])
    print(f"[{arguments.picture}] {settings['air']}, {width}x{height}, about ${settings['estimate']:.2f}", flush=True)
    if arguments.dry_run:
        print(task["positivePrompt"])
        print("(dry run: nothing sent)")
        return
    if not ROBOT.exists():
        sys.exit(f"{ROBOT} is not there yet: python art/tools/runware_cards.py robot")
    OUT.mkdir(parents=True, exist_ok=True)
    send(arguments.picture, task, [ROBOT.read_bytes()],
         OUT / f"{arguments.picture}_gpt_{time.strftime('%Y%m%d_%H%M%S')}")


if __name__ == "__main__":
    main()
