"""Asks image models on Runware for the paintings of the character-select screen.

    python art/tools/runware_select.py front                # the robot whole, front-on, see-through (about $0.08)
    python art/tools/runware_select.py background           # the foundry, no see-through parts
    python art/tools/runware_select.py front --dry-run      # print the request, send nothing
    python art/tools/runware_select.py strip <front.png> arms    # the same painting without its arms (about $0.06)
    python art/tools/runware_select.py strip <no_arms.png> rest  # ... and without head and legs: the body alone
    python art/tools/runware_select.py place <picture.png> <hero|fist|background>   # into the mod

The robot on the select screen moves on bones, so its painting is needed in pieces. Asking a model for a piece
alone fails (it repaints the piece at another size and design); asking it to take ONE thing off a painting it
otherwise leaves alone comes back lined up to the pixel, so a piece is the difference between two such
pictures. "strip" asks for those; art/tools/select_parts.py does the cutting.

"hero" and "fist" are the first try's pictures (one still painting knocked to pieces by a fist); kept so that
try can be made again.

The game's own select screens are large soft paintings, not the flat drawings of its cards, so these are asked
for in the painted look of the Axebot itself: the reference is the picture of the real robot that
runware_cards.py builds (art/gen/cards/robot.png). The show that moves them is SuperAxebotCode/Select.

The key and the models are those of runware_heads.py. Pictures land in art/gen/select/ with the request and
what it cost beside them.
"""

import argparse
import base64
import io
import json
import sys
import time
import urllib.request
import uuid
from pathlib import Path

from PIL import Image

from runware_cards import DESIGN, ROBOT
from runware_heads import MODELS, REPO, api_key, call

OUT = REPO / "art" / "gen" / "select"
# Where the mod's select screen looks for its pictures.
MOD = REPO / "SuperAxebot" / "images" / "select"
# What a model that cannot leave anything see-through is given, and asked to keep, behind the robot.
GREEN = (0, 255, 0)

PAINTED = (
    "in exactly the reference's hand-painted style: soft painterly brushwork with visible strokes, the same "
    "rusty red-brown iron, grey steel and grey stone, the same warm orange glow from inside, the same level of "
    "detail. It is a painting, NOT a flat cartoon: no black outlines, no cel shading."
)

REFERENCE = (
    "The reference picture shows a robot three times: standing, with its arms spread and its belly grate "
    "open, and its head alone.\n"
)

PICTURES = {
    # The robot the select screen moves on bones: drawn so that it can be taken apart.
    "front": {
        "size": (1536, 1536),
        "see_through": True,
        "prompt": REFERENCE + (
            "Paint ONE new illustration of this exact robot for a game's character-select screen, " + PAINTED + "\n"
            "The whole robot, from horn to claw toes, with a clear margin all round it, nothing cut off by the "
            "picture's edge. It FACES THE VIEWER, seen from the front and very slightly from below: its ball "
            "body square to the viewer with the round belly grate in the middle, a shoulder socket at each "
            "side, its two legs planted wide apart, one at each side. Its head leans toward the viewer, "
            "glaring, turned just enough that the long horn points at the viewer and a little to the viewer's "
            "left.\n"
            "It will be cut into moving pieces, so NOTHING OVERLAPS: both arms are held well out to the sides, "
            "away from the body, like a strongman showing his arms: each thin tube runs straight out sideways "
            "from its shoulder socket, and the cone forearm at its end is turned upward, the axe on the "
            "viewer's left and the stone hammer on the viewer's right, each tool held up and out, clear of the "
            "head. Empty space between each arm and the body, between each tool and the head, and between the "
            "two legs.\n"
            "It is SEETHING with heat, about to boil over: the belly grate, the head's slits, the joint "
            "sockets and the slits of the legs blaze orange-white from inside, the iron round them glows a "
            "dull red, and cracks of orange light run across the ball body. Do NOT paint steam, smoke, sparks "
            "or flames: those are added later.\n"
            "The robot must be exactly the robot of the reference:\n" + DESIGN +
            "See-through background: only the robot. No ground, no shadow, no scenery, no text."
        ),
    },
    "hero": {
        "size": (1536, 1536),
        "see_through": True,
        # It came out facing right; the select screen stands it on the right, facing the middle.
        "mirrored": True,
        "prompt": REFERENCE + (
            "Paint ONE new illustration of this exact robot for a game's character-select screen, " + PAINTED + "\n"
            "The whole robot, from horn to claw toes, with a clear margin all round it, nothing cut off by the "
            "picture's edge. Seen three-quarter from the front and a little from below, facing the viewer's "
            "LEFT, planted on wide legs, leaning forward and glaring, its axe arm raised and its hammer arm "
            "cocked back: menacing and proud.\n"
            "It is SEETHING with heat, about to boil over: the belly grate, the head's slits, the joint "
            "sockets and the slits of the legs blaze orange-white from inside, the iron round them glows a "
            "dull red, cracks of orange light run across the ball body, and thin wisps of steam curl from the "
            "slits.\n"
            "The robot must be exactly the robot of the reference:\n" + DESIGN +
            "See-through background: only the robot. No ground, no shadow, no scenery, no text."
        ),
    },
    "fist": {
        "size": (1536, 1024),
        "see_through": True,
        "prompt": REFERENCE + (
            "Paint ONE object, not the robot: a gigantic clenched iron fist, the gauntlet fist of some far "
            "bigger machine of the same make, " + PAINTED + "\n"
            "It flies to the RIGHT: seen from the side and slightly three-quarter, knuckles at the right edge "
            "of the object, a short stump of round forearm sleeve behind it at the left, cut off clean. Four "
            "thick blunt fingers curled tight under riveted plates, a thumb locked over them, scuffed and "
            "dented knuckles, orange glow in the seams between the plates. It fills the picture's width with a "
            "small margin.\n"
            "See-through background: only the fist. No flame, no smoke, no speed lines, no scenery, no text."
        ),
    },
    "background": {
        "size": (2048, 1152),
        "see_through": False,
        "prompt": REFERENCE + (
            "Paint the BACKGROUND of a game's character-select screen, with no robot and no character in it, "
            + PAINTED + "\n"
            "The inside of a huge dark foundry, seen wide and kept simple so that a figure placed in front of "
            "it stands out: deep maroon and brown gloom in big soft shapes; far away, the dim glow of furnace "
            "mouths; hanging chains and hooks as dark silhouettes near the top corners; a flat iron floor "
            "whose edge runs straight across the picture four fifths of the way down; low at the right, the "
            "floor and the haze above it glow orange as if molten metal lay just out of sight. The left half "
            "is darker and emptier than the right. Very little detail anywhere, nothing sharp, nothing "
            "bright in the middle.\n"
            "No robots, no figures, no text, no border."
        ),
    },
}

# One thing taken off, everything else left alone.
STRIP = (
    "Edit this painting of a robot on a flat green background. Make exactly ONE change: {change} "
    "Where the removed things covered the background, show the same flat pure green (#00FF00). Where they "
    "covered or joined another part of the robot, paint that part whole, as it would look with nothing in "
    "front of it{mend}. Keep EVERYTHING else exactly as it is, pixel for pixel: the same size, the same place "
    "in the picture, the same brushwork, colours, glow and cracks. Do not move, redraw, restyle or relight "
    "anything, and add nothing."
)

STRIPS = {
    "arms": {
        "change": "remove both arms completely: each thin tube from the shoulder socket outward, each cone "
                  "forearm, the axe and the stone hammer.",
        "mend": " (each shoulder socket stays on the body: a round glowing ring with a dark hole in it)",
    },
    "rest": {
        "change": "remove the head with its collar, and both legs completely: each thin tube from the hip "
                  "socket downward, each cone leg and its claw toes. Only the ball body is left.",
        "mend": " (the sockets stay on the body: round glowing rings with dark holes in them; where the "
                "collar sat, the top of the ball is plain cracked iron)",
    },
}


def fit(picture: Path, name: str) -> None:
    """A picture into the mod: cut to what is not see-through, and no bigger than the screen needs."""
    image = Image.open(picture)
    if PICTURES[name]["see_through"]:
        image = image.convert("RGBA")
        image = image.crop(image.getbbox())
        if PICTURES[name].get("mirrored"):
            image = image.transpose(Image.FLIP_LEFT_RIGHT)
        image.thumbnail((1400, 1400), Image.LANCZOS)
    else:
        image = image.convert("RGB")
    MOD.mkdir(parents=True, exist_ok=True)
    image.save(MOD / f"{name}.png")
    print("placed", MOD / f"{name}.png", image.size)


def on_green(picture: Path) -> bytes:
    """The picture as a model that knows no see-through gets it: on flat green."""
    image = Image.open(picture).convert("RGBA")
    flat = Image.new("RGBA", image.size, GREEN + (255,))
    flat.alpha_composite(image)
    data = io.BytesIO()
    flat.convert("RGB").save(data, "PNG")
    return data.getvalue()


def send(label: str, task: dict, references: list[bytes], stem: Path) -> None:
    OUT.mkdir(parents=True, exist_ok=True)
    record = dict(task)
    key = api_key()
    task["inputs"] = {"referenceImages": [
        "data:image/png;base64," + base64.b64encode(reference).decode("ascii") for reference in references]}
    row = call(key, task)
    wait = 4.0
    while row.get("status", "processing") == "processing" and not row.get("imageURL"):
        time.sleep(wait)
        wait = min(wait * 1.3, 15.0)
        row = call(key, {"taskType": "getResponse", "taskUUID": task["taskUUID"]})
    record["answer"] = {name: value for name, value in row.items() if name != "imageBase64Data"}
    stem.with_suffix(".json").write_text(json.dumps(record, ensure_ascii=False, indent=2), encoding="utf-8")
    if not row.get("imageURL"):
        sys.exit(f"[{label}] no picture came back: {json.dumps(row, ensure_ascii=False)[:800]}")
    with urllib.request.urlopen(row["imageURL"], timeout=300) as response:
        stem.with_suffix(".png").write_bytes(response.read())
    print(f"[{label}] saved {stem.with_suffix('.png')} cost ${row.get('cost')}", flush=True)


def main() -> None:
    parser = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    parser.add_argument("picture", help="front, background, hero, fist, strip or place")
    parser.add_argument("rest", nargs="*")
    parser.add_argument("--model", choices=["gpt", "seedream"], default="gpt")
    parser.add_argument("--dry-run", action="store_true", help="print the request and its cost, send nothing")
    arguments = parser.parse_args()

    if arguments.picture == "place":
        fit(Path(arguments.rest[0]), arguments.rest[1])
        return

    task = {
        "taskType": "imageInference",
        "taskUUID": str(uuid.uuid4()),
        "outputFormat": "PNG",
        "outputType": "URL",
        "includeCost": True,
        "deliveryMethod": "async",
    }
    if arguments.picture == "strip":
        source, what = Path(arguments.rest[0]), arguments.rest[1]
        settings = MODELS["nanobanana"]
        task["model"] = settings["air"]
        task["positivePrompt"] = STRIP.format(**STRIPS[what])
        task["resolution"] = settings["resolution"]
        task["settings"] = dict(settings["settings"])
        print(f"[strip {what}] {settings['air']}, about ${settings['estimate'] * 1.1:.2f}", flush=True)
        if arguments.dry_run:
            print(task["positivePrompt"])
            print("(dry run: nothing sent)")
            return
        send(f"strip {what}", task, [on_green(source)], OUT / f"{source.stem}_no_{what}_{time.strftime('%H%M%S')}")
        return

    picture = PICTURES[arguments.picture]
    settings = MODELS[arguments.model]
    width, height = picture["size"]
    task["model"] = settings["air"]
    task["positivePrompt"] = picture["prompt"]
    task["width"], task["height"] = width, height
    extra = {name: value for name, value in settings["settings"].items()
             if picture["see_through"] or name not in ("background", "backgroundColor")}
    if extra:
        task["settings"] = extra
    print(f"[{arguments.picture}] {settings['air']}, {width}x{height}, about ${settings['estimate'] * 1.3:.2f}", flush=True)
    if arguments.dry_run:
        print(task["positivePrompt"])
        print("(dry run: nothing sent)")
        return
    if not ROBOT.exists():
        sys.exit(f"{ROBOT} is not there yet: python art/tools/runware_cards.py robot")
    send(arguments.picture, task, [ROBOT.read_bytes()],
         OUT / f"{arguments.picture}_{arguments.model}_{time.strftime('%Y%m%d_%H%M%S')}")


if __name__ == "__main__":
    main()
