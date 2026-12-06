"""NOT USED BY THE MOD (tried 2026-12-04, dropped the same day: the finishing kick uses the ordinary close-ups
and an ending played in the fight itself). Kept for how the films were asked for.

Asks Runware for the finishing cut of 싱크로 킥: a few seconds of 1990s TV mecha anime, shown only when the
kick is the blow that ends the fight.

    python art/tools/runware_finish.py still [--look sky|lines]   # the first frame, as a picture (about $0.05)
    python art/tools/runware_finish.py video <frame.png>     # that frame set moving (about $0.27 for 4 s at 480p)
    python art/tools/runware_finish.py video <frame.png> --seconds 5 --resolution 720p   # dearer: $0.15 a second
    python art/tools/runware_finish.py video art/gen/finish/game_frame.png --game   # from the game's own picture
    ... --dry-run                                            # print the request, send nothing

The picture is made first because it is cheap and shows whether the robots and the staging are right; the film
model then starts from exactly that frame. Everything lands in art/gen/finish/ with the request and what it
cost beside it.

The style is asked for in words only (hand-inked cel animation of that decade); no frame of any real show is
sent. The robots are ours: the reference is art/gen/cards/robot.png.

Film model: Seedance 2.5 Flash, https://runware.ai/docs/models/bytedance-seedance-2-5-flash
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
from runware_select import send

OUT = REPO / "art" / "gen" / "finish"
FILM_MODEL = "bytedance:seedance@2.5-flash"
# Dollars a second, from the model's page (text/image to video).
RATES = {"480p": 0.0678, "720p": 0.152}

CEL = (
    "a single frame photographed from a 1990s Japanese TV super-robot anime, the finishing-move sequence, "
    "exactly as it looked on cel, 16 mm film and analogue video tape. It must read at once as Japanese "
    "hand-drawn cel animation of the early 1990s, not as a modern illustration in a retro style:\n"
    "- Line: hand-inked black outlines traced onto cel, a little uneven, thicker on the shadow side.\n"
    "- Metal is painted in exactly three flat tones with hard edges: the base colour, a large solid shadow "
    "shape that is nearly black, and sharp white-yellow gleam streaks that zig-zag along the edges and across "
    "the curved surfaces. Panel lines and rivets drawn in ink.\n"
    "- Everything that glows (slits, grates, sockets, the sun) blooms with soft airbrushed back-light, and the "
    "brightest points throw four-pointed cross-shaped flares.\n"
    "- Staging: wide-angle exaggeration, limbs thrust toward the viewer drawn far too large, theatrical "
    "heroic poses, as mecha animators of that decade loved.\n"
    "- Colour: saturated poster-paint cel colours, purple-blue shadows, slightly bled and soft from the "
    "transfer to video tape; film grain, a few dust specks, the faint shadow of the cel on the background.\n"
    "NOT 3D, NOT a digital painting, NOT clean vector shapes, no smooth gradients on the characters, no "
    "storybook softness."
)

SKIES = {
    "sky": (
        "Behind them a hand-painted poster-colour background: an evening sky in bands of deep violet, crimson "
        "and orange with hard-edged stylised clouds, and a huge low sun in the middle, a white-yellow disc "
        "with an airbrushed bloom."
    ),
    "lines": (
        "Behind them no scenery at all but the abstract background such a sequence used: a huge white-yellow "
        "sun disc with an airbrushed bloom in the middle, on a field of bold hand-painted streaks radiating "
        "from it in crimson, orange and black."
    ),
}

STILL = (
    "The attached image is the design reference for a robot character. Draw ONE new picture: " + CEL + "\n"
    "The frame, seen from low down looking up: TWO giant robots, twins, at the top of a leap, crossing each "
    "other in mid-air in front of the sun. Their bodies make an X, one passing in front of the other so that "
    "each hides half of the other, in mirrored poses: each thrusts one clawed foot down toward the viewer, "
    "hugely foreshortened, the other knee drawn up, arms flung wide with the tools held high. They are "
    "backlit: mostly solid shadow against the sun, a burning white-orange rim along their edges, gleam "
    "streaks on the feet and tools, belly grates and head slits blazing orange with cross flares. Heroic, "
    "needlessly grand.\n"
    "{sky}\n"
    "Keep both robots whole and inside the middle of the picture, clear of the left and right edges.\n"
    "Each of the two is exactly the robot of the reference in shape and parts, redrawn in that anime's way:\n"
    + DESIGN +
    "No text, no subtitles, no logo, no border, no letterbox: the whole picture is the frame."
)

FILM = (
    "1990s Japanese TV mecha anime, hand-drawn cel animation on film, animated on twos and threes, hand-inked "
    "outlines, flat cel shading, painted background, film grain. Keep this exact drawing style and these two "
    "robot designs for the whole shot; they are twins and move in perfect mirror symmetry.\n"
    "The two robots, crossing in mid-air in front of the sun, sweep past each other and each turns one full "
    "somersault, mirrored, the camera drifting slowly upward with them. They come out of the turn side by "
    "side, each thrusts one clawed foot straight out, and they dive together in a flying double kick straight "
    "at the viewer, speed lines streaking outward from the centre, until the soles of the two feet fill the "
    "whole frame and it flashes white. One continuous shot, no cuts, no text, no subtitles."
)

# The other way to make it: no redrawing at all. The first frame is the game's own picture of the two in the
# air (a frame filmed with tools/workshop_preview and put on a plain backdrop: art/gen/finish/game_frame.png), and
# the film is asked to carry on from it in the same look.
FILM_GAME = (
    "A 2D video game cutscene in hand-painted game art. Keep exactly this look, these two robots and their "
    "colours for the whole shot; the background stays the same plain dark gradient. The robots are rigid "
    "iron: they turn and fly as solid bodies, they never bend, stretch, melt or change shape.\n"
    "The two identical robots have just leapt and are flying upward side by side, in perfect unison. At the "
    "top of the leap they tuck their legs in and each turns one quick forward somersault in the air, exactly "
    "together. Coming out of the turn each thrusts one clawed foot straight out and they dive in a flying "
    "double kick, side by side, down toward the lower right corner, fast, and shoot out of the frame there. "
    "A few thin speed streaks trail behind them in the dive.\n"
    "One continuous shot, the camera still. No cuts, no text."
)


def four_by_three(picture: Path) -> bytes:
    """The middle of a picture, cut to 4:3: the shape of a television of the time."""
    image = Image.open(picture).convert("RGB")
    width = round(image.height * 4 / 3)
    left = (image.width - width) // 2
    image = image.crop((left, 0, left + width, image.height))
    held = io.BytesIO()
    image.save(held, "PNG")
    return held.getvalue()


def still(look: str, dry_run: bool) -> None:
    settings = MODELS["gpt"]
    task = {
        "taskType": "imageInference", "taskUUID": str(uuid.uuid4()), "outputFormat": "PNG", "outputType": "URL",
        "includeCost": True, "deliveryMethod": "async", "model": settings["air"],
        "positivePrompt": STILL.replace("{sky}", SKIES[look]),
        "width": 1536, "height": 1024,
    }
    if settings["settings"]:
        task["settings"] = dict(settings["settings"])
    print(f"[still] {settings['air']}, 1536x1024, about ${settings['estimate']:.2f}", flush=True)
    if dry_run:
        print(task["positivePrompt"])
        print("(dry run: nothing sent)")
        return
    OUT.mkdir(parents=True, exist_ok=True)
    send("still", task, [ROBOT.read_bytes()], OUT / f"still_{look}_{time.strftime('%Y%m%d_%H%M%S')}")


def film(frame: Path, seconds: int, resolution: str, dry_run: bool, game: bool = False) -> None:
    task = {
        "taskType": "videoInference", "taskUUID": str(uuid.uuid4()), "outputFormat": "MP4", "outputType": "URL",
        "includeCost": True, "deliveryMethod": "async", "model": FILM_MODEL,
        "positivePrompt": FILM_GAME if game else FILM,
        "resolution": resolution, "duration": seconds, "settings": {"audio": False},
    }
    print(f"[film] {FILM_MODEL}, {resolution}, {seconds} s, about ${RATES[resolution] * seconds:.2f}", flush=True)
    if dry_run:
        print(task["positivePrompt"])
        print("(dry run: nothing sent)")
        return
    OUT.mkdir(parents=True, exist_ok=True)
    stem = OUT / f"film_{'game_' if game else ''}{resolution}_{time.strftime('%Y%m%d_%H%M%S')}"
    record = dict(task)
    record["frame"] = str(frame)
    task["inputs"] = {"frameImages": ["data:image/png;base64," + base64.b64encode(frame.read_bytes() if game else four_by_three(frame)).decode("ascii")]}
    key = api_key()
    row = call(key, task)
    wait = 8.0
    while row.get("status", "processing") == "processing" and not row.get("videoURL"):
        time.sleep(wait)
        wait = min(wait * 1.2, 20.0)
        row = call(key, {"taskType": "getResponse", "taskUUID": task["taskUUID"]})
    record["answer"] = row
    stem.with_suffix(".json").write_text(json.dumps(record, ensure_ascii=False, indent=2), encoding="utf-8")
    if not row.get("videoURL"):
        sys.exit(f"[film] no film came back: {json.dumps(row, ensure_ascii=False)[:800]}")
    with urllib.request.urlopen(row["videoURL"], timeout=600) as response:
        stem.with_suffix(".mp4").write_bytes(response.read())
    print(f"[film] saved {stem.with_suffix('.mp4')} cost ${row.get('cost')}", flush=True)


def main() -> None:
    parser = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    parser.add_argument("what", choices=["still", "video"])
    parser.add_argument("frame", nargs="?", help="for video: the picture it starts from")
    parser.add_argument("--look", choices=sorted(SKIES), default="sky", help="for still: what is behind them")
    parser.add_argument("--game", action="store_true",
                        help="for video: the frame is the game's own picture; carry on in its look, uncropped")
    parser.add_argument("--seconds", type=int, default=4)
    parser.add_argument("--resolution", choices=sorted(RATES), default="480p")
    parser.add_argument("--dry-run", action="store_true", help="print the request and its cost, send nothing")
    arguments = parser.parse_args()
    if arguments.what == "still":
        still(arguments.look, arguments.dry_run)
    else:
        if not arguments.frame:
            sys.exit("video needs the picture it starts from")
        film(Path(arguments.frame), arguments.seconds, arguments.resolution, arguments.dry_run, arguments.game)


if __name__ == "__main__":
    main()
