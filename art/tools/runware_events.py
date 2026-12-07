"""Asks an image model on Runware for an event's picture: the wide illustration the game shows beside an
event's text, drawn the way the game's own event pictures are drawn.

    python art/tools/runware_events.py reference --game <unpacked game folder>   # builds the references (free)
    python art/tools/runware_events.py draw scrap_head_dealer               # one picture from GPT Image
    python art/tools/runware_events.py draw scrap_head_dealer --model flux  # the same from FLUX 3.1 Image
    python art/tools/runware_events.py draw scrap_head_dealer --dry-run     # print the request, send nothing
    python art/tools/runware_events.py screen <picture.png>   # what a 16:9 screen shows of it
    python art/tools/runware_events.py shift <picture.png> 240   # the whole scene 240 pixels to the right
    python art/tools/runware_events.py shift <picture.png> 340 --scale 0.75 --down 170   # and smaller
    python art/tools/runware_events.py shift <picture.png> 440 --scale 0.7 --down 200 --stretch   # edges drawn out
    python art/tools/runware_events.py place <picture.png> <event>   # into the mod

SIZE MATTERS HERE. The game's event pictures are 3440x1616 and its layout shows them about 2660 pixels wide
on a 1080p screen (twice that on a 4K one): a picture drawn smaller is stretched and looks soft. An event
picture tried in another mod looked "oddly low quality" for three reasons at once: it was saved as a 164 KB
WebP, and its .import had compress/mode=1 (lossy) and process/size_limit=2048. So: draw at 3440x1616 itself
(both models can), save as PNG, and leave the import lossless with no size limit (this project's default).

How the game shows it (scenes/events/default_event_layout.tscn): in a 2560x1200 box scaled 1.04 whose middle
sits 5 pixels below the middle of a 1920x1080 screen (44 down in a layout that is itself 39 up). A 16:9 screen
therefore shows only the middle 72% of the picture's width and loses 6% at the top and 7% at the bottom; an
ultrawide screen shows it all. The title, text and choices start 38 pixels left of the screen's middle and
run 800 pixels to the right: the subject has to end before the picture's middle, and begin after its first
seventh. GPT Image put its subjects too far left for a 16:9 screen (cut at the edge); FLUX kept them inside.

A picture goes to SuperAxebot/images/events/<event>.png (the event's id without the mod's prefix, in small
letters); until one is there the event borrows one of the game's pictures. The reference of four game
pictures is only read from the unpacked game folder and never copied into this repository
(art/gen/events/reference.png is git-ignored). The key is that of runware_heads.py. Pictures land in
art/gen/events/ with the request and what it cost beside them.
"""

import argparse
import base64
import json
import sys
import time
import urllib.request
import uuid
from pathlib import Path

from PIL import Image, ImageChops, ImageDraw, ImageStat

from runware_cards import DESIGN, ROBOT
from runware_heads import REPO, api_key, call

OUT = REPO / "art" / "gen" / "events"
EVENTS = REPO / "SuperAxebot" / "images" / "events"
HEADS = REPO / "SuperAxebot" / "images" / "heads"
REFERENCE = OUT / "reference.png"
HEADS_REFERENCE = OUT / "reference_heads.png"
SIZE = (3440, 1616)

# GPT Image is billed by what it draws (a picture this size at medium quality: see the cost printed);
# FLUX 3.1 Image by size (5.6 megapixels falls in its "2.5K" step).
MODELS = {
    "gpt": {"air": "openai:gpt-image@2.6-sunburst", "settings": {"quality": "medium", "thinkingLevel": "high"}},
    "flux": {"air": "bfl:flux@3.1-image", "settings": {"mode": "quality"}},
}

# The game's pictures the look is taken from: a heap, a trader, a burning creature, a glowing machine.
STYLE = ["trash_heap", "relic_trader", "amalgamator", "infested_automaton"]
# The mod's own heads the dealer has for sale.
WARES = ["duck", "hero", "kettle", "toaster", "tv", "skull", "cat", "shark"]

SHARED = (
    "The first reference picture shows four scene illustrations from a card game: the wide picture the game "
    "shows beside the text when the player walks into an event.{more}\n"
    "Draw ONE new illustration of that kind for the same game: one very wide scene that fills the whole "
    "picture. No text, no letters, no numbers, no signs with writing, no borders, no frame, no interface.\n"
    "Draw it EXACTLY the way the four reference scenes are drawn, as if the same artist made it:\n"
    "- It is VERY dark. Most of the picture is black or nearly black. The background is built from a few "
    "big FLAT shapes with hard edges: silhouettes of cave walls, rock, roots, hanging chains or pipes, in "
    "black and in two or three barely lighter tones of ONE muted dark hue, with a soft dim glow of that hue "
    "behind the subject, fading to black toward every edge. The background has no detail and no texture.\n"
    "- There is ONE subject and it is fairly small: about a quarter of the picture's width and half its "
    "height. It stands LEFT of the middle: its centre is one third of the way from the left edge and "
    "halfway down. The whole right half of the picture is only dark, empty background shapes, because the "
    "game lays its text there. Nothing that matters is in the outer sixth at the left or the right, nor in "
    "the bottom eighth.\n"
    "- The subject is drawn in the game's comic style: thick black ink outlines of uneven weight, chunky "
    "angular shapes, flat colours with hard-edged darker shadow shapes, large parts of it lost in black "
    "shadow, a thin lighter rim on its lit side, and one or two small glowing accents. Its colours are muted "
    "and dusty; only the glow is bright. No smooth gradients on the subject, no painterly brushwork, no "
    "photo realism, no 3D rendering, no gloss.\n"
    "- The player is not in the picture: this is what the player sees.\n"
    "The scene: {scene}"
)

ROBOT_NOTE = (
    " The second reference picture shows a rusty iron robot from the same game three times (standing, with "
    "its arms spread, and its head alone); it is there for what the robot looks like, not for how to draw.\n"
    "The robot, where it appears, must be that robot:\n" + DESIGN
)
HEADS_NOTE = (
    " The second reference picture shows eight robot heads: rusty iron heads shaped like a duck, a hero's "
    "helmet, a kettle, a toaster, a television, a skull, a cat and a shark, each sitting on a round collar "
    "plate, with eyes that are glowing orange slits or holes. They are there for what the heads look like, "
    "not for how to draw."
)

# What each event's picture shows, and what else the model is shown.
SCENES = {
    "scrap_head_dealer": {
        "more": HEADS_NOTE,
        "extra": "heads",
        "scene": "a shady junk dealer has set up a stall out of a heap of scrap iron in the corner of a dark "
                 "alley. The dealer is a small hunched figure in a patched hooded cloak, its face lost in "
                 "the hood's black shadow but for two round goggle lenses glinting yellow, rubbing its "
                 "gloved hands together. Its wares are robot HEADS like those of the second reference "
                 "picture, each as big as the dealer's own head: the duck and the television sit on the "
                 "scrap heap in front of it, the hero's helmet and the kettle hang from the hooks of a "
                 "crooked iron pole, the toaster lies half buried in the scrap. One small lantern on the "
                 "pole lights the stall in warm amber. The dark hue of the background is a dusty "
                 "teal-green; the alley is tall leaning walls and a tangle of pipes, in silhouette.",
    },
    "bootleg_disc_machine": {
        "more": "",
        "extra": None,
        "scene": "an old, battered vending terminal stands crooked against a cave wall: a tall cabinet of "
                 "dented iron with a cracked dark screen glowing sickly green, a row of chunky worn "
                 "buttons, a wide disc slot with light leaking out of it, a coin slot, and a torn blank "
                 "sticker slapped across its front (nothing written on it). Thick cables run from it into "
                 "the dark; one is broken and spits a few orange sparks. One shiny round data disc sticks "
                 "half out of the slot and two more lie spilled at the machine's foot, catching the green "
                 "light. The dark hue of the background is a deep violet; the cave is rock and hanging "
                 "cables, in silhouette.",
    },
    "assembly_graveyard": {
        "more": ROBOT_NOTE,
        "extra": "robot",
        "scene": "a scrapyard of mass-produced robots. A stopped conveyor belt comes out of the dark from "
                 "the right background and ends at the subject: a heap of a dozen wrecked small robots, all "
                 "the same model as the robot of the second reference picture, dumped on and around the "
                 "end of the belt. They are dead, broken and tangled: anvil heads with their long horn, "
                 "round ball bodies with the belly grate dark, cone legs with claw toes, loose grey axe "
                 "heads and stone hammer heads, bent arm tubes. All of it is dark rusty iron, mostly in "
                 "shadow. Only two things in the heap still glow, faintly orange: the eye slits of one "
                 "head near the top, and a small power cell lying among the wrecks. The dark hue of the "
                 "background is a deep rust-maroon; the factory is girders, hooks on chains and a broken "
                 "crane arm, in silhouette.",
    },
    # 악성재고, "the Axebot's grave": the first event of a run. Not the heap of assembly_graveyard again: a
    # graveyard, with graves, outdoors, cold.
    "dead_stock": {
        "more": ROBOT_NOTE,
        "extra": "robot",
        "scene": "a graveyard for unsold robots, outdoors at night. The subject is one grave mound: a low "
                 "heap of dirt and rusted scrap with five or six dead robots half buried in it, all the same "
                 "model as the robot of the second reference picture: an anvil head with its long horn lying "
                 "on its side, a round ball body with a dark belly grate sunk to its middle, cone legs with "
                 "claw toes sticking up out of the dirt. Planted on top of the mound stands a crooked wooden "
                 "signpost leaning to one side, its board blank and cracked (nothing written on it), with one "
                 "robot's anvil head hung on its corner. Around the foot of the mound stand three grave "
                 "markers, each made of a robot's own weapon stuck upright in the ground like a headstone: "
                 "a grey double-bladed axe, a stone hammer, another axe leaning. And out of the middle of "
                 "the mound one robot arm reaches straight up, clean and whole, its axe raised, the ring of "
                 "its shoulder socket glowing faintly orange: the one good thing left in the grave, and "
                 "the only glow in the picture. Everything else is dark rusty iron, mostly lost in shadow. "
                 "The dark hue of the background is a cold dusty blue-grey: a pale dim moon low behind the "
                 "mound, and far behind it more mounds and rows of weapon markers on bare hills, a dead "
                 "tree and a sagging iron fence, all in flat silhouette.",
    },
    # 벌집이 된 용광로: the Hive's own event (act 2). A hive without its makers: nagis asked for no insects
    # at all, and for nothing that sets off a fear of clustered holes, so the wax is smooth and the comb is a
    # few big sealed plates.
    "honeycomb_furnace": {
        "more": ROBOT_NOTE,
        "extra": "robot",
        "scene": "an abandoned robot that a wild hive has grown over and filled with honey. The subject is ONE "
                 "robot, the robot of the second reference picture, dead and long forgotten: it sits slumped "
                 "on the cave floor with its back against a rock, its cone legs stretched out in front of it, "
                 "its anvil head with the long horn sunk forward, its eye slits dark. Golden-ochre beeswax has "
                 "grown over it like melted candle wax: thick SMOOTH rounded lobes and folds of wax flow down "
                 "over one shoulder, swallow the whole arm on that side and pool around its hips, fastening it "
                 "to the rock. The other arm lies free, its grey axe resting on the floor. Its round ball body "
                 "is full of honey: the belly grate glows warm amber from inside like a lantern, and thick "
                 "slow honey oozes out between the grate's bars, hangs from them in two or three long heavy "
                 "drops and gathers in a small shining puddle between its legs. One big drop hangs from the "
                 "tip of the horn. The honey's amber glow is the only light in the picture: it lights the "
                 "robot's chest and lap and the wax from below; the rest of the robot is dark rusty iron lost "
                 "in shadow.\n"
                 "How the wax is drawn matters. It is smooth and solid, like poured candle wax or thick icing: "
                 "a few big simple shapes with ink outlines and flat shadow shapes. Where it shows comb, that "
                 "is no more than THREE OR FOUR LARGE flat six-sided plates, each as big as the robot's hand, "
                 "sealed flush with the wax and glowing faintly amber like small window panes, set well apart "
                 "from each other. There are NO open cells, no clusters of holes, no pits, no pores, no dots, "
                 "no dense honeycomb pattern anywhere, and no repeated small round shapes. There are NO "
                 "insects of any kind: no bees, no bugs, no larvae, no eggs, no wings, nothing crawling or "
                 "flying. The hive is empty and still.\n"
                 "The dark hue of the background is a deep murky olive-green; the cave is big hanging "
                 "curtains and long drips of wax like stalactites, and two or three tall six-sided rock "
                 "columns, all in flat silhouette with nothing drawn on them.",
    },
}


def build_references(game: Path) -> None:
    """Four of the game's event pictures, two by two; and eight of the mod's own heads on plain grey."""
    OUT.mkdir(parents=True, exist_ok=True)
    cell = (1280, 601)
    sheet = Image.new("RGB", (cell[0] * 2, cell[1] * 2), (0, 0, 0))
    for i, name in enumerate(STYLE):
        picture = Image.open(game / "images" / "events" / f"{name}.png").convert("RGB").resize(cell, Image.LANCZOS)
        sheet.paste(picture, ((i % 2) * cell[0], (i // 2) * cell[1]))
    sheet.save(REFERENCE)
    heads = Image.new("RGBA", (4 * 360, 2 * 360), (96, 92, 90, 255))
    for i, name in enumerate(WARES):
        head = Image.open(HEADS / f"{name}.png").convert("RGBA")
        head = head.crop(head.getchannel("A").getbbox())
        head.thumbnail((320, 320), Image.LANCZOS)
        heads.alpha_composite(head, ((i % 4) * 360 + (360 - head.width) // 2, (i // 4) * 360 + (360 - head.height) // 2))
    heads.convert("RGB").save(HEADS_REFERENCE)


def screen(picture: Path) -> Path:
    """What a 16:9 screen shows of the picture, at 1920x1080, with the half the text takes marked."""
    image = Image.open(picture).convert("RGB")
    # The layout's box is 2560x1200; the picture keeps its shape inside it, then all of it is scaled 1.04.
    scale = min(2560 / image.width, 1200 / image.height) * 1.04
    shown = image.resize((round(image.width * scale), round(image.height * scale)), Image.LANCZOS)
    view = Image.new("RGB", (1920, 1080), (0, 0, 0))
    view.paste(shown, (960 - shown.width // 2, 540 + 5 - shown.height // 2))
    # Where the text begins.
    ImageDraw.Draw(view).line([(960 - 38, 0), (960 - 38, 1080)], fill=(90, 90, 90), width=1)
    path = picture.with_name(picture.stem + "_screen.png")
    view.save(path)
    return path


def shift(picture: Path, by: int, scale: float = 1.0, down: int = 0, stretch: bool = False) -> Path:
    """The scene moved `by` pixels to the right (and `down` pixels down), for a subject that stands too far
    left for a 16:9 screen. What moves off the right edge is cut (dark, under the text); the room at the left
    and the top is filled with the scene's own edge strip mirrored and darkened toward the picture's edge. A
    16:9 screen shows little or nothing of those strips; an ultrawide one shows dark background shapes there.
    With a scale below 1 the scene is first made that much smaller, for a subject too wide to stand left of
    the text: the room this leaves at the right and the bottom is black, which is what those edges are
    anyway (the brightness printed says how true that is; the scene's end is faded to black besides).
    With `stretch` the room at the left and the top is filled with the scene's outermost pixels drawn out to
    the picture's edge instead of a mirrored strip: for a scene whose subject begins at its left edge (the
    mirror showed a second wax heap) or has things hanging from the top (mirrored drips point upward)."""
    image = Image.open(picture).convert("RGB")
    size = image.size
    edges = [image.crop((size[0] - 40, 0, size[0], size[1])), image.crop((0, size[1] - 40, size[0], size[1]))]
    print("right and bottom edges: mean brightness", ", ".join(f"{ImageStat.Stat(edge.convert('L')).mean[0]:.1f}" for edge in edges), "of 255")
    if scale != 1.0:
        image = image.resize((round(size[0] * scale), round(size[1] * scale)), Image.LANCZOS)
        # The smaller scene ends inside the picture: its last fifth at the right and last tenth at the bottom
        # go down to black, so that no straight seam shows where the scene's own edge was not quite black
        # (the grave's night sky was not: an ultrawide screen showed the cut).
        ramp = Image.linear_gradient("L")
        shade = Image.new("L", image.size, 255)
        wide, tall = image.width // 5, image.height // 10
        shade.paste(ramp.rotate(270, expand=True).resize((wide, image.height)), (image.width - wide, 0))
        low = Image.new("L", image.size, 255)
        low.paste(ramp.transpose(Image.FLIP_TOP_BOTTOM).resize((image.width, tall)), (0, image.height - tall))
        shade = ImageChops.multiply(shade, low)
        image = ImageChops.multiply(image, Image.merge("RGB", [shade] * 3))

    def faded(strip: Image.Image, turn: int) -> Image.Image:
        # Dark at the picture's edge, as it is at the seam.
        shade = Image.linear_gradient("L").rotate(turn, expand=True).resize(strip.size).point(lambda v: 90 + v * 165 // 255)
        return Image.composite(strip, Image.new("RGB", strip.size, (0, 0, 0)), shade)

    moved = Image.new("RGB", size)
    moved.paste(image, (by, down))
    if down:
        strip = (image.crop((0, 0, image.width, 4)).resize((image.width, 1), Image.BOX).resize((image.width, down))
                 if stretch else image.crop((0, 0, image.width, down)).transpose(Image.FLIP_TOP_BOTTOM))
        moved.paste(faded(strip, 0), (by, 0))
    if by:
        strip = (moved.crop((by, 0, by + 4, size[1])).resize((1, size[1]), Image.BOX).resize((by, size[1]))
                 if stretch else moved.crop((by, 0, 2 * by, size[1])).transpose(Image.FLIP_LEFT_RIGHT))
        moved.paste(faded(strip, 90), (0, 0))
    name = (f"{picture.stem}_shift{by}" + (f"_x{round(scale * 100)}" if scale != 1.0 else "")
            + (f"_down{down}" if down else "") + ("_stretch" if stretch else ""))
    path = picture.with_name(name + ".png")
    moved.save(path)
    return path


def place(picture: Path, event: str) -> None:
    if event not in SCENES:
        sys.exit(f"{event} is not one of the mod's events")
    image = Image.open(picture).convert("RGB")
    if abs(image.width / image.height - SIZE[0] / SIZE[1]) > 0.01:
        sys.exit(f"{picture} is {image.width}x{image.height}: not the shape of an event picture ({SIZE[0]}x{SIZE[1]})")
    if image.width < SIZE[0]:
        print(f"WARNING: {picture} is only {image.width} wide; stretched to {SIZE[0]} it will look soft in the game")
    EVENTS.mkdir(parents=True, exist_ok=True)
    if image.size != SIZE:
        image = image.resize(SIZE, Image.LANCZOS)
    image.save(EVENTS / f"{event}.png")
    print(f"placed {event}: {EVENTS / (event + '.png')}")


def main() -> None:
    parser = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    commands = parser.add_subparsers(dest="command", required=True)
    reference = commands.add_parser("reference")
    reference.add_argument("--game", type=Path, required=True, help="the unpacked game folder (holds images/events)")
    draw = commands.add_parser("draw")
    draw.add_argument("event", choices=sorted(SCENES))
    draw.add_argument("--model", choices=sorted(MODELS), default="gpt")
    draw.add_argument("--dry-run", action="store_true", help="print the request, send nothing")
    screener = commands.add_parser("screen")
    screener.add_argument("picture", type=Path)
    shifter = commands.add_parser("shift")
    shifter.add_argument("picture", type=Path)
    shifter.add_argument("by", type=int, help="pixels to the right")
    shifter.add_argument("--scale", type=float, default=1.0, help="make the scene this much smaller first (0.75)")
    shifter.add_argument("--down", type=int, default=0, help="pixels down")
    shifter.add_argument("--stretch", action="store_true", help="fill the room with the scene's edge drawn out, not mirrored")
    placer = commands.add_parser("place")
    placer.add_argument("picture", type=Path)
    placer.add_argument("event", help="the event's id without the mod's prefix, in small letters")
    arguments = parser.parse_args()

    if arguments.command == "reference":
        build_references(arguments.game)
        print("references:", REFERENCE, HEADS_REFERENCE)
        return
    if arguments.command == "screen":
        print("screen:", screen(arguments.picture))
        return
    if arguments.command == "shift":
        print("shifted:", shift(arguments.picture, arguments.by, arguments.scale, arguments.down, arguments.stretch))
        return
    if arguments.command == "place":
        place(arguments.picture, arguments.event)
        return

    what = SCENES[arguments.event]
    settings = MODELS[arguments.model]
    task = {
        "taskType": "imageInference",
        "taskUUID": str(uuid.uuid4()),
        "model": settings["air"],
        "positivePrompt": SHARED.format(more=what["more"], scene=what["scene"]),
        "width": SIZE[0],
        "height": SIZE[1],
        "outputFormat": "PNG",
        "outputType": "URL",
        "includeCost": True,
        "deliveryMethod": "async",
        "settings": settings["settings"],
    }
    references = [REFERENCE] + ([HEADS_REFERENCE] if what["extra"] == "heads" else [ROBOT] if what["extra"] == "robot" else [])
    stem = OUT / f"{arguments.event}_{arguments.model}_{time.strftime('%Y%m%d_%H%M%S')}"
    tag = f"[{arguments.event} {arguments.model}]"
    print(f"{tag} {settings['air']}, {SIZE[0]}x{SIZE[1]}, {len(references)} reference pictures", flush=True)
    if arguments.dry_run:
        print(task["positivePrompt"])
        print("(dry run: nothing sent)")
        return
    for path in references:
        if not path.exists():
            sys.exit(f"{path} is not there yet: build it first (the reference command; the robot: runware_cards.py robot).")

    record = dict(task)
    key = api_key()
    task["inputs"] = {"referenceImages": [
        "data:image/png;base64," + base64.b64encode(path.read_bytes()).decode("ascii") for path in references]}
    row = call(key, task)
    wait = 4.0
    while row.get("status", "processing") == "processing" and not row.get("imageURL"):
        time.sleep(wait)
        wait = min(wait * 1.3, 15.0)
        row = call(key, {"taskType": "getResponse", "taskUUID": task["taskUUID"]})
        print(tag, " ", row.get("status", "?"), flush=True)

    record["answer"] = {name: value for name, value in row.items() if name != "imageBase64Data"}
    stem.with_suffix(".json").write_text(json.dumps(record, ensure_ascii=False, indent=2), encoding="utf-8")
    if not row.get("imageURL"):
        sys.exit(f"{tag} no picture came back: {json.dumps(row, ensure_ascii=False)[:800]}")
    with urllib.request.urlopen(row["imageURL"], timeout=300) as response:
        stem.with_suffix(".png").write_bytes(response.read())
    print(f"{tag} saved {stem.with_suffix('.png')} cost ${row.get('cost')}", flush=True)


if __name__ == "__main__":
    main()
