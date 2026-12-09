"""Asks an image model on Runware for a sheet of card pictures for the Axebot's cards, drawn the way the
game's own card pictures are drawn. Four pictures in one sheet, so one request pays for all of them.

    python art/tools/runware_cards.py reference --game <unpacked game folder>   # builds the reference (free)
    python art/tools/runware_cards.py sheet moves                # one sheet from GPT Image (about $0.07)
    python art/tools/runware_cards.py sheet attacks1             # sets: moves, attacks1, attacks2, synchro, drill,
                                                                 #   defends, furnace, furnace2, stock, buddy, tune, barrier, parts,
                                                                 #   new1 ... new7, parts2 (the second round of cards), parts3, parts4 (the third batch of arms),
                                                                 #   parts5, parts6 (the fourth batch of arms)
    python art/tools/runware_cards.py sheet moves --model recraft
    python art/tools/runware_cards.py sheet moves --dry-run      # print the request, send nothing
    python art/tools/runware_cards.py cut <sheet.png>            # the four pictures, each 1000x760 and 250x190
    python art/tools/runware_cards.py robot                      # builds the picture of the real robot (free)
    python art/tools/runware_cards.py fix <sheet.png>            # the same sheet with the robot put right (about $0.05)
    python art/tools/runware_cards.py place <picture.png> <card> # into the mod as that card's picture (strike_axebot, ...)
    python art/tools/runware_cards.py install <sheet.png> <set>  # cuts a sheet and places all four (sets with CARDS)

A card picture in the game is 1000x760 (shown small as 250x190), with no see-through parts: the card's frame
goes over it. The reference picture is four of the game's own card pictures (for the way they are drawn)
beside the Axebot (for what it looks like). The game's pictures are only read from the unpacked game folder
and never copied into this repository: the reference is built into art/gen/cards/, which is not for shipping.

A model that draws the style well still gets the robot wrong (hands, shoulders, the wrong head). "fix" hands
the sheet to a model that is good at keeping to a reference, with pictures of the real robot (the idle
stance, a frame of a move with its arms spread, its head), and asks for the same sheet with only the robot
corrected. "fix --what head" is the smaller correction, for a sheet where only the head lies the wrong way.
"fix --what change --single --note <words>" redraws one picture with only the change the note names.

An Ancient card is another thing (the user: "고대 카드는 전용 규격이 있고 그림체도 좀 달라"): its picture covers
the whole card, 606x852 (shown small as 250x350), under the card's banner and text, and the game draws those
pictures differently: darker, flatter, two or three hues, big silhouettes, no rim line.
    python art/tools/runware_cards.py reference --game <unpacked game folder>   # also builds the Ancient reference
    python art/tools/runware_cards.py ancient grand_eruption     # a sheet of four upright takes (about $0.09)
    python art/tools/runware_cards.py cut <sheet.png> --ancient  # the four takes, each 606x852 and 250x350
    python art/tools/runware_cards.py place <take.png> grand_eruption_card   # an upright picture goes in as one

The key and the models are those of runware_heads.py. Sheets land in art/gen/cards/ with the request and
what it cost beside them.
"""

import argparse
import base64
import json
import sys
import time
import uuid
from pathlib import Path

from PIL import Image

from runware_heads import MODELS, REPO, RENDER, api_key, call

OUT = REPO / "art" / "gen" / "cards"
# Where the mod looks for a card's picture: big/<card>.png at 1000x760, <card>.png at 250x190, the card being
# its id without the mod's prefix, in small letters (SuperAxebotCard.cs).
PORTRAITS = REPO / "SuperAxebot" / "images" / "card_portraits"
REFERENCE = OUT / "reference.png"
ROBOT = OUT / "robot.png"
FORM = OUT / "form.png"  # the black hole form, for the pictures whose robot has changed
FILM = REPO / "art" / "render" / "moves" / "buddy_gulp.mp4"  # 1.75 s in, the Axebot stands with its arms spread

# What the robot really looks like, in words. The models need it spelled out: left alone they give it hands
# to grip the axe with, shoulder armour, and an anvil head lying crosswise like a hat brim.
DESIGN = (
    "- It has NO hands and no fingers. Each arm is a thin plain tube from a round glowing socket in the ball "
    "body to a short cone-shaped forearm, wide end outward. A thin steel rod sticks straight out of the wide "
    "end of one forearm and carries a grey double-bladed axe head; the other forearm carries a grey stone "
    "hammer head the same way. Nothing is held: the tools grow out of the forearms.\n"
    "- No shoulder armour, no upper-arm muscles, no elbow joints: tube, then cone, then tool.\n"
    "- The body is one plain round ball of rusty iron with four round sockets (two for arms, two for legs) "
    "rimmed with orange glow, and a round grate with a few vertical slits on its belly.\n"
    "- The head is an anvil lying on a round collar on top of the ball, narrow, not wider than the body. It "
    "points FORWARD: its long axis runs from the robot's back to its front, and its single long pointed horn "
    "sticks out forward, far past the body, the way the robot faces and attacks, the same way its belly grate "
    "faces, like the beak of a bird or the bill of a cap. The short blunt square heel of the anvil is at the "
    "back. It NEVER lies crosswise like the wide brim of a hat with its ends over the shoulders. The glowing "
    "slits, two groups of three vertical slits, are on the long flat SIDE of the anvil (the robot's cheek). "
    "No face, no jaw, no neck. Where the robot faces the viewer, the horn comes toward the viewer, "
    "foreshortened.\n"
    "- Each leg is a thin tube from a socket to a big cone that widens downward, with three or four thin "
    "glowing slits on it, a rim at the bottom, and three thick grey claw toes.\n"
)

# What is being redrawn: a sheet of four, or one picture.
SHEET = {"first": "a sheet of four card illustrations of a robot, in a grid of 2 columns and 2 rows",
         "same": "the same four illustrations in the same grid"}
ONE = {"first": "one card illustration with one or more robots in it",
       "same": "the same illustration"}

REDRAW = (
    "The first picture is {first}. "
    "The second picture shows the REAL robot three times: standing, with its arms spread and its belly grate "
    "open, and its head alone.\n"
    "Redraw the first picture exactly as it is: {same}, the same "
    "compositions and poses, the same backgrounds, objects and effects, the same flat hard-edged cartoon "
    "drawing with two or three flat tones per surface, the same thick dark outlines and bright yellow rim "
    "line, the same colours. "
)

# The black hole form in words, for the pictures whose robot has changed.
FORM_DESIGN = (
    "- In place of the anvil head a perfectly black ball, a black hole, floats on the round collar, with a "
    "thin tilted ring of blazing orange-yellow fire round it like a planet's ring. No anvil, no horn, no "
    "eye slits.\n"
    "- It has no axe, no hammer and no tube arms. From the ring two ENORMOUS arms of night sky sweep out and "
    "down, one at each side, each far bigger than the robot's body: dark violet-blue with a few small "
    "four-pointed stars inside, ragged at the edges with flat tongues of orange flame, each ending in a "
    "great hand of four long curved claws.\n"
    "- The round belly hatch hangs open, its grate door swung aside on its hinge, and inside is black.\n"
    "- The rusty ball body, its sockets and its cone legs with their claw toes are those of the robot.\n"
)

# For putting the changed robot right on a sheet (fix --form): the same redraw, against the form's pictures.
FORM_FIX = (
    "The first picture is {first}. The second picture shows the robot of these pictures as it really is, "
    "twice: it has changed into its black hole form.\n"
    "Redraw the first picture exactly as it is: {same}, the same compositions and poses, the same "
    "backgrounds, objects and effects, the same flat hard-edged cartoon drawing with two or three flat tones "
    "per surface, the same thick dark outlines and bright rim line, the same colours. "
    "Change ONE thing only: wherever the robot appears, correct its design so that it is exactly the changed "
    "robot of the second picture, drawn in the first picture's style:\n"
    + FORM_DESIGN
    + "Keep the picture's size and proportions. Add no text, labels or borders.{note}"
)

# The whole design at once.
FIX = REDRAW + (
    "Change ONE thing only: wherever a robot appears, big or small, correct its design so that it is exactly "
    "the robot of the second picture, drawn in the first picture's style:\n"
    + DESIGN
    + "Keep the picture's size and proportions. Add no text, labels or borders; keep any digits that are in "
    "the first picture exactly as they are.{note}"
)

# Only which way the head points, for a sheet where the rest is already right.
HEAD = REDRAW + (
    "Change ONE thing only: the robot's head, which is turned the wrong way in the first picture.\n"
    "WRONG (the first picture): the anvil head lies CROSSWISE on the body like the wide brim of a hat, its two "
    "ends sticking out over the robot's left and right shoulders, with the glowing slits on the face that "
    "looks the way the robot looks.\n"
    "RIGHT (the second picture): the anvil head is turned 90 degrees from that. Its long axis runs from the "
    "robot's BACK to its FRONT. The single long pointed horn sticks out FORWARD, far past the body, in the "
    "direction the robot faces and attacks, the same direction its belly grate faces, like the beak of a bird "
    "or the bill of a cap. The short blunt square heel of the anvil is at the back. The glowing slits, two "
    "groups of three vertical slits, are on the long flat SIDE of the anvil (the robot's cheek), so the viewer "
    "sees them only where the robot is seen from its side. The head sits on a round collar on top of the ball "
    "body; it is narrow, not wider than the body.\n"
    "Where the robot faces right, the horn points right. Where the robot faces the viewer, the horn comes "
    "toward the viewer, foreshortened, and the head looks narrow.\n"
    "Keep the picture's size and proportions. Add no text, labels or borders; keep any digits that are in "
    "the first picture exactly as they are.{note}"
)

# One change the user asked for, in the note's words, to a picture that is otherwise kept.
CHANGE = REDRAW + (
    "Change ONE thing only:{note}\n"
    "Everything else stays exactly as it is in the first picture. The robot is the robot of the second "
    "picture:\n"
    + DESIGN
    + "Keep the picture's size and proportions. Add no text, labels or borders."
)

# The Ancient cards' pictures the other style is taken from, and the shape of one: the whole card.
ANCIENT_STYLE = ["ironclad/break", "regent/meteor_shower", "defect/quadcast", "event/neows_fury"]
ANCIENT_REFERENCE = OUT / "reference_ancient.png"
ANCIENT_SIZE = (606, 852)
ANCIENT_SMALL = (250, 350)
ANCIENT_SHEET = (1536, 2048)

ANCIENT = (
    "The first reference picture shows, on the left, four illustrations from a card game: the pictures of "
    "its rarest cards, each of which covers its whole upright card. On the right is a rusty iron robot. The "
    "second reference picture shows that robot three more times: standing, with its arms spread and its "
    "belly grate open, and its head alone.\n"
    "Draw 4 NEW illustrations of that kind for the same game, starring this robot, in a grid of 2 columns "
    "and 2 rows that fills the whole picture: four equal UPRIGHT rectangles edge to edge, each a finished "
    "illustration with its own full background. No text, no labels, no numbers, no card frames, no borders, "
    "no gaps between them.\n"
    "Draw them EXACTLY the way the four reference illustrations are drawn, as if the same artist made them. "
    "That is NOT an ordinary cartoon: it is a dark graphic poster. Flat shapes of pure colour with hard, "
    "sharp, jagged edges, like cut paper or vector art; no outlines round things, no rim lines, no blending "
    "except a faint gradient in the background. Each picture uses only two or three hues: near-black and a "
    "deep dark colour for most of it, and ONE blazing accent colour for the light. Things are big simple "
    "silhouettes: where the light does not fall they are near-black shapes, read by their outline alone, "
    "with only their glowing parts picked out. The light itself is drawn as huge flat jagged shapes, with a "
    "few small square flecks flying off it. Very little small detail. No painterly texture, no 3D "
    "rendering, no photo realism, no glossy highlights.\n"
    "Each picture is laid out for a card: the subject and everything that matters is in the UPPER TWO "
    "THIRDS; the lowest third is covered by the card's text, so there it is only dark, simple foreground "
    "shapes (rock, ground, smoke). The very top edge is covered by the card's name: keep it plain too.\n"
    "The robot must be the robot of the reference pictures, though mostly in silhouette:\n"
    + DESIGN
    + "In the dark its iron is near-black; what shows of it is its outline and the orange light glowing "
    "from its slits, its sockets and its open belly.\n"
    "The four illustrations show the same thing four ways, left to right, top to bottom. {subject}\n{takes}"
)

# What each Ancient card's picture shows, and four ways of seeing it.
ANCIENTS = {
    "grand_eruption": {
        "card": "grand_eruption_card",
        "subject": "The robot's greatest attack: its round belly hatch is wide open and out of it pours a "
                   "colossal beam of molten light, far thicker than the robot is tall, with saw-toothed edges "
                   "and a few bright rings round it, that blows every enemy away at once. Hues: near-black, "
                   "deep maroon and dark navy, and the beam in blazing orange with a pale yellow core.",
        "takes": [
            "the robot stands small at the lower left of the upper part, seen from the side and from below, "
            "leaning back, and the beam climbs from its belly on a steep diagonal to the upper right corner, "
            "widening hugely as it goes, tearing a round hole through a bank of dark cloud",
            "seen head-on: the robot in the middle of the upper half, a black shape with blazing slits and "
            "arms flung wide, and the beam comes straight at the viewer out of its belly as one enormous "
            "jagged disc of light with two rings round it, filling most of the upper half; black shards of "
            "enemies are flung outward round its rim",
            "seen from very far off: a tiny black robot on the tip of a black crag in the middle of the "
            "picture, and the beam, thin at the robot and enormous at the far end, crosses the whole sky "
            "level to the right and cuts a huge pale moon clean in two",
            "seen close from the side: the upper half of the robot, big and black at the left edge, head "
            "thrown back, and the beam leaving its belly to the right fills the picture from edge to edge; "
            "in the light, three small black figures of enemies are lifted off their feet and torn to "
            "ragged shapes",
        ],
    },
    "absolute_domain": {
        "card": "absolute_domain",
        "subject": "The robot's last and greatest defence: it stands at the centre of a colossal dome of "
                   "light built of eight-sided panels with thick straight edges, dome within dome, three or "
                   "four of them one inside another, the outermost as big as a mountain; whatever is hurled at "
                   "it breaks on the outermost. Hues: near-black, deep teal and dark indigo, and the domes in "
                   "blazing amber-gold, palest at the robot.",
        "takes": [
            "seen from far off and low: a tiny black robot on a black hill in the middle of the upper part, "
            "and over it the domes rise one behind another like rising suns, the outermost cut off by the "
            "picture's top and sides; a rain of black spears and boulders breaks on it into square flecks",
            "seen from the ground at the robot's feet, looking up: the robot big and black from below, arms "
            "flung wide, and above it the panels of the domes arch overhead like the vault of a great hall, "
            "ring within ring, blazing, a pale core of light straight above its head",
            "seen from high above: the domes are rings of eight-sided panels one inside another, like the "
            "rings of a target, the robot a small black shape at the centre with a long shadow; from the top "
            "edge a colossal black clawed hand presses down on the outermost ring, and it is the hand that "
            "cracks",
            "seen close from the side: the upper half of the robot, big and black, at the left edge, "
            "standing quite still; a hand's breadth before its horn the wall of panels crosses the picture "
            "from top to bottom, and on its far side a giant black blade strikes it and flies into jagged "
            "pieces",
        ],
    },
}

# The game's pictures the style is taken from: one figure, one hand, one thing, one burst.
STYLE = ["ironclad/shrug_it_off", "defect/bulk_up", "ironclad/inflame", "ironclad/thunderclap"]

# One cell of the sheet has the shape of a card picture: 1000x760.
SIZES = {"gpt": (2048, 1536), "recraft": (1344, 1024)}

SHARED = (
    "The first reference picture shows, on the left, four card illustrations from a card game, and on the "
    "right a rusty iron robot. The second reference picture shows that robot three more times: standing, with "
    "its arms spread and its belly grate open, and its head alone.\n"
    "Draw 4 NEW card illustrations for that same card game, starring this robot, in a grid of 2 columns and 2 "
    "rows that fills the whole picture: four equal landscape rectangles edge to edge, each a finished "
    "illustration with its own full background. No text, no labels, no numbers, no card frames, no borders, "
    "no gaps between them.\n"
    "Draw them EXACTLY the way the four reference illustrations are drawn, as if the same artist made them: "
    "bold flat cartoon shapes with hard edges; every surface in two or three flat tones with sharp angular "
    "shadow shapes and no blending; thick dark outlines, and a thin bright rim line (yellow or orange) round "
    "the main subject; chunky, simplified, angular forms with very little small detail; one big subject cropped "
    "close and set on a strong diagonal, filling the picture; a simple background of flat dark saturated "
    "colour with a slight gradient and a few big soft-edged flat shapes behind the subject, plus a few flat "
    "shards or sparks. No soft airbrush shading, no painterly texture, no 3D rendering, no photo realism, no "
    "glossy highlights, no fine rivets or scratches.\n"
    "The robot must be exactly the robot of the reference pictures:\n"
    + DESIGN
    + "It keeps its colours: dark rust-red iron, grey stone and steel, orange light glowing from inside it. "
    "Where an illustration names its background, use that; otherwise attack pictures have a deep red and "
    "maroon background, skill pictures a dark teal one. Each illustration names where it is seen from: keep "
    "to that viewpoint, they are meant to differ from one another.\n"
    "{mood}"
    "The illustrations, left to right, top to bottom:\n{pictures}"
)

# For the sets that are jokes. The game's own joke cards (a pat on the head, a trip into the water, a pile of
# boots on a blob) are drawn as gravely as its serious ones: the situation is the joke.
DEADPAN = (
    "Each of these is a JOKE: a ridiculous situation. Draw it dead serious, with all the drama, force and "
    "weight of the reference illustrations, as if it were the most heroic moment of the fight. No funny "
    "faces, no sweat drops, no cartoon stars, no speech bubbles: the situation alone is the joke, and it must "
    "read at a glance.\n"
)

# The second robot of the pictures with a companion in them.
BUDDY = "a second robot of exactly the same make, half the size of the first"

KICK = (
    "(attack) two robots seen from far below, the viewer on the ground looking straight up at them: {two}. "
    "They are exact mirror images of each other, one left and one right of the picture's centre line, close "
    "together, dropping down on the viewer in the same kick. Each stretches one cone leg straight down at "
    "the viewer, so that the two feet, the wide round ends of the cones with their rims and three thick grey "
    "claw toes, hugely foreshortened, fill the lower left and the lower right corners of the picture and "
    "run off its edges, while the legs taper up and away to the small ball bodies and anvil heads far up in "
    "the middle of the picture, arms raised straight overhead with the axe and the hammer; jagged streaks of "
    "orange run along the outer side of each leg. Behind them {sky}. In the lower part of the picture, a "
    "little above its bottom edge and right of centre, the white digits 62:00, large, plain and blocky like "
    "a countdown on a screen, with a thin dark outline"
)

# The first try came out as a striped lump over a few thin streaks: the drill has to be told to be a screw,
# and the streaks to be many.
DRILL = (
    "(attack) a colossal drill, hundreds of times bigger than the robot that carries it. It is a real drill "
    "bit, shaped like a giant screw or a spinning top: a cone of grey steel with ONE deep helical groove cut "
    "round and round it in six or seven turns from its wide base to its needle-sharp point, so that the "
    "cone is a stack of sharp-edged spiral ledges, each ledge catching light on its top and dark underneath; "
    "never a smooth striped ball. {view} The robot is small, in the lower middle of the picture, legs braced "
    "wide, one arm thrust straight up, and the drill grows out of that arm: a thin stem that widens "
    "enormously into the drill's base. Behind everything, black space packed from edge to edge with hundreds "
    "of thin straight streaks of {streaks}, all flying outward from one point behind the robot, long, dense "
    "and close together like driving rain, thicker and brighter toward the edges of the picture, so that "
    "little plain black is left"
)

# Overload Injection, seen from under the belly (the composition of a frame the user sent, in words).
INJECT = (
    "(skill) the robot in agony, two big glass syringes stuck into it. SEEN FROM LOW DOWN RIGHT IN FRONT OF "
    "IT, the viewer at the height of its legs looking steeply up along its body: the round ball body, "
    "leaning far back, bulges toward the viewer and fills the lower two thirds of the picture from edge to "
    "edge, its belly grate big in the lower middle, and the body runs off the bottom of the picture (no "
    "legs in view). Far up at the top edge the anvil head is thrown right back, so that only its underside, "
    "its collar and the tip of its horn show, half cut off by the top of the picture. The two syringes are "
    "driven deep into the upper part of the ball, one at the upper left and one at the upper right, slanting "
    "outward and upward like a V, each a fat glass barrel with a steel plunger pushed all the way home, the "
    "last of a glowing orange-yellow fuel draining out of it into the robot; nothing holds them, they are "
    "simply stuck in. From each needle point jagged cracks of orange light spread over the dark iron, and a "
    "few hard jets of steam burst from the arm sockets. Both thin tube arms are bent up and inward toward "
    "the chest, rigid and shaking, the axe at the upper left corner and the stone hammer at the upper right "
    "corner. The whole body arches with the pain; short jagged shudder lines round its outline. Background: "
    "{place}"
)

# How the drill is seen.
OVERHEAD = (
    "It rises from the robot straight up and out of the top of the picture, seen from underneath and close: "
    "its wide base and first two or three spiral ledges loom over the viewer and fill the whole upper half "
    "of the picture from edge to edge, their undersides in flat shadow."
)
SLANTED = (
    "It rises from the robot on a slant and its point reaches the top right corner of the picture; the whole "
    "cone is seen from below, all its spiral ledges in view, filling the upper two thirds of the picture."
)
HEAD_ON = (
    "It is tipped over toward the viewer, so the viewer looks almost straight at its point: the spiral "
    "ledges wind inward like a whirlpool to the sharp point in the upper middle of the picture, and the "
    "drill's round outline fills the upper two thirds of the picture and runs off its top and sides."
)

SETS = {
    # Four of the moves already built, to see whether the style can be hit at all.
    "moves": [
        "(attack) the round grate on the robot's belly thrown wide open and one fat gush of molten metal "
        "pouring out of it across the picture, the robot leaning back with both arms flung wide; seen close, "
        "from the belly up",
        "(attack) the robot's stone-hammer arm fired off like a rocket, flying straight at the viewer's right "
        "with a jet of fire behind it and forks of blue lightning trailing back to the empty shoulder socket",
        "(skill) the robot braced behind a wall of light made of eight-sided rings, one inside the other, all "
        "straight edges and sharp corners, glowing orange, one axe hand held up against it",
        "(attack) a huge spiral drill, bigger than the robot, grown on the end of its arm and driven forward, "
        "the robot small behind it, sparks tearing off the drill's point",
    ],
    # Strike, One-Two, Quick Strike, Spin Strike.
    "attacks1": [
        "(attack) the robot's huge stone hammer swung down from high overhead with world-ending force, the "
        "ground bursting in a ring of cracks and shards, and in the middle of it all, right under the hammer, "
        "the target: one tiny bent nail. Seen low and close, the hammer filling the upper half",
        "(attack) the robot as a boxer, crouched and throwing a left-right: a fat red boxing glove jammed onto "
        "its axe blade and another onto its stone hammer, the axe glove punching straight at the viewer, "
        "huge, the hammer glove cocked back; two curved streaks behind the punch",
        "(attack) the robot sprinting flat out to the right, leaning far forward with its axe held out in "
        "front like a lance, its two cone legs turned into one spinning wheel of six or seven legs under it, "
        "a long trail of dust behind",
        "(attack) the robot spinning like a top on one claw toe, both arms straight out so the axe and the "
        "hammer make one ring of streaks round it, the ball body a striped blur, while the anvil head on top "
        "stays perfectly still and calm; sparks flying off the ring",
    ],
    # Thermal Strike, Co-op Strike, Synchro Kick, Buddy Barrage.
    "attacks2": [
        "(attack) the robot heating its own axe in its own belly: the round belly hatch open, fire inside, "
        "its axe arm bent back and stuck into the fire like iron in a forge, the axe blade coming out glowing "
        "white-yellow hot; seen close, from the belly up",
        f"(attack) the robot charging to the right with its axe raised, and {BUDDY} standing on top of its "
        "anvil head like the top of a totem pole, raising its own little axe in exactly the same pose; both "
        "seen from the side, speed streaks behind",
        f"(attack) a flying kick by two: the robot and {BUDDY}, side by side in mid-air in exactly the same "
        "pose, each with one cone leg stretched straight out at the viewer's right, claw toes first, the other "
        "leg tucked, arms swept back; a burst of flat rays behind them",
        f"(attack) the robot as a baseball pitcher at the end of its throw, hammer arm swung through, and "
        f"flying from it at the viewer the pieces of {BUDDY} taken apart: its small anvil head biggest and "
        "nearest, then a cone leg, an arm with a little axe, the ball body; streaks behind each piece",
    ],
    # Synchro Kick, four takes of one picture: the two seen from far below, mirror images, dropping onto the
    # viewer feet first, with a countdown on the screen.
    "synchro": [
        KICK.format(two="the robot and a second robot exactly like it, the same size",
                    sky="a bright blue sky with a few flat white clouds, turning violet at the bottom"),
        KICK.format(two=f"the robot and {BUDDY}",
                    sky="a bright blue sky with a few flat white clouds, turning violet at the bottom"),
        KICK.format(two="the robot and a second robot exactly like it, the same size",
                    sky="a deep red sky with big flat maroon shapes, turning orange at the bottom"),
        KICK.format(two=f"the robot and {BUDDY}",
                    sky="a dark teal sky with flat rays spreading from the middle"),
    ],
    # Drill Break, four takes of one picture: the drill from underneath, the robot tiny below it.
    "drill": [
        DRILL.format(view=OVERHEAD, streaks="electric blue, cyan and white"),
        DRILL.format(view=SLANTED, streaks="electric blue, cyan and white"),
        DRILL.format(view=HEAD_ON, streaks="electric blue, cyan and white"),
        DRILL.format(view=OVERHEAD, streaks="red, orange and yellow")
        + "; the drill's groove glows orange from inside",
    ],
    # Defend, Reinforced Defend, Ironwall Defend, Cover Defend.
    "defends": [
        "(skill) the robot gone into its shell like a tortoise: its head sunk into its collar so that only the "
        "horn sticks out, arms and legs pulled into their sockets so that only the tip of the axe, the top of "
        "the hammer and the claw toes show: one round iron ball sitting on the ground, and a sword blade "
        "glancing off it with a spark. Seen from the front at ground level, the ball filling the picture. "
        "Background: dark teal",
        "(skill) the robot nailing an extra iron plate onto its own belly with its own hammer: a crooked "
        "square patch plate over the belly grate, big nail heads at three corners, the stone hammer in "
        "mid-swing at the fourth, sparks. Seen very close, the belly filling the picture, the hammer coming "
        "in huge from the upper right. Background: navy blue",
        "(skill) a massive round iron vault door with a big spoked wheel for a handle, shut, filling the "
        "picture from edge to edge. Of the robot hiding behind it only two things show: its long horn "
        "sticking out through a small slot in the door, and its grey claw toes under the door's bottom edge. "
        "Seen exactly head-on, symmetrical. Background, what little shows: dark green",
        f"(skill) the robot hiding behind {BUDDY}: the small one in front, arms spread wide in a heroic "
        "guarding pose, and the big one crouched behind it, far too big to be covered, sticking out on every "
        "side. Seen from the front and a little from below, the small one near the viewer. Background: dark "
        "purple",
    ],
    # Preheat, Wide Eruption, Emergency Vent, Overload Injection.
    "furnace": [
        "(skill) an egg frying on the robot's head. Seen from above and very close: the flat top of the anvil "
        "head glowing orange-hot, filling most of the picture on a diagonal, its horn toward the lower "
        "right, and on it a fried egg, white and yolk, sizzling, with one curl of steam. Background: dark "
        "teal",
        "(skill) seen from directly overhead, a bird's-eye view: the robot small in the very middle, "
        "spinning with its belly hatch open, and the molten metal it pours flung out into one great glowing "
        "spiral that fills the whole picture, like water from a lawn sprinkler. Background: black-brown "
        "scorched ground",
        "(skill) the robot's round belly hatch door, with its vertical slits, blown off its hinges and "
        "flying straight at the viewer, huge in the foreground and tumbling, a jet of steam and fire behind "
        "it; the robot small in the distance behind, its belly a gaping round hole of fire, thrown back on "
        "its heels by the blast. Background: deep maroon",
        "(skill) a gigantic glass syringe full of glowing orange fuel stuck into the robot's round body, "
        "lying on a strong diagonal right across the picture, its plunger driven home by the robot's own "
        "stone hammer; the ball body swollen, jets of steam whistling out of the head's slits and the joint "
        "sockets. Seen close, from the side. Background: dark violet",
    ],
    # Furnace Wall, Superheated Core, Double Eruption, Dual Burst.
    "furnace2": [
        "(power) a wall made of the robot's own molten metal: a tall wave of lava poured from its open belly "
        "has frozen in mid-air into a curling wall of dark crust with glowing orange cracks, arching high "
        "over the robot, which stands small and safe in the hollow under it; three arrows stuck in the "
        "wave's outer side. Seen exactly from the side, the wave filling the picture. Background: dark teal",
        "(power) the robot so hot that it is melting the floor: glowing orange-white from inside, every "
        "slit and socket blazing, standing perfectly still and upright while it sinks up to its knees into "
        "a round pool of molten ground, slow ripples round its legs. Seen from the front, from low down at "
        "the level of the pool. Background: black, turning deep red at the bottom",
        "(power) two eruptions at once. Seen exactly from the side: the robot in the middle with one round "
        "hatch open in its belly and a second round hatch open in its back, a fat gush of molten metal "
        "pouring forward to the right and another backward to the left, mirror images of each other, the "
        "robot between them like the statue of a fountain. Background: dark navy",
        "(attack) seen head-on, from where the blow lands: the robot thrusts both arms straight at the "
        "viewer, so that the axe head on the left and the stone hammer head on the right are gigantic in the "
        "foreground and fill the left and right halves of the picture, each wreathed in a burst of fire, "
        "the two arms running back in steep perspective to the small body and head in the middle between "
        "them. Background: deep red with flat rays",
    ],
    # Reserve Deploy, Rush Order, Frontline Shift, Field Reinforce.
    "stock": [
        "(skill) seen from straight above: an open wooden shipping crate packed with straw, filling the "
        "picture, and lying in it one small robot of the same make as the reference robot, folded up neatly "
        "like a new toy in its box, arms crossed over its belly, with a spare axe head and a few bolts tucked "
        "in beside it. No other robot. Background, at the corners: a dark teal floor",
        "(skill) seen from the ground looking straight up: a wooden crate coming down under a big round "
        "parachute, and out of the crate's broken bottom stick the two cone legs and claw toes of the small "
        "robot packed inside, kicking, large and foreshortened in the middle of the picture. No other robot. "
        "Background: a yellow and orange evening sky",
        f"(skill) a change of shift: in the foreground, near the viewer, {BUDDY} marching off to the right "
        "to the fight, axe raised, resolute; far behind it the big robot off duty, flat on its back on the "
        "ground with both cone legs in the air, an oil can steaming beside it. Seen from low down, the small "
        "one large, the big one small in the distance. Background: dark green",
        f"(skill) {BUDDY} bursting up out of the ground like a mole right at the big robot's feet, axe "
        "first, earth and stones flying. Seen at ground level from very close: the small one large in the "
        "foreground, and behind it only the big robot's two cone legs and claw toes, towering out of the "
        "top of the picture. Background: dark purple",
    ],
    # Shadow Protocol, Scrap Recycle, Assembly Line, Boot Up.
    "buddy": [
        f"(power) two black silhouettes against a huge pale yellow moon: the robot with its axe raised to "
        f"strike, and right behind it {BUDDY}, on tiptoe, in exactly the same pose, like its shadow; nothing "
        "of them is lit but the orange slits, sockets and belly grates and a thin rim line. Seen exactly "
        "from the side. Background: deep indigo night",
        "(skill) seen from INSIDE the robot's belly furnace, looking out through its round hatch: the "
        "opening is a ring of fire that frames the whole picture, flames licking inward from its edge, and "
        "through it a small robot of the same make is being sucked in toward the viewer, feet first, "
        "stretched long, its claw toes huge in the foreground, arms flailing, its axe dug into the ground far "
        "behind and ploughing a furrow. Background beyond the ring: dark teal",
        "(power) a conveyor belt running straight toward the viewer from far away, seen from the front and "
        "low down: on it a row of identical small robots of the same make, the nearest one finished and big "
        "in the foreground, each one behind it less complete, one still without its head, one without arms, "
        "then only a ball, shrinking into the distance; a mechanical claw lowering an anvil head onto the "
        "second. Background: a dark blue factory in flat shapes",
        "(skill) seen from behind and a little below: the robot's round back with a huge wind-up key "
        "sticking out of it, like a clockwork toy's, in the middle of a turn, curved streaks round the key, "
        "puffs of smoke from the sockets, the horn pointing away from the viewer. Background: ochre",
    ],
    # Oil Refill, Arm Overclock, Gear Sync, Limiter Release.
    "tune": [
        "(skill) the robot oiling itself: its anvil head tipped back on its collar like the lid of a pot, "
        "and an oil can with a long spout, hung on its hammer arm, pouring a thick golden stream of oil down "
        "into the open collar, a few drops flying. Seen close and from below, the oil can big at the top of "
        "the picture. Background: dark olive green",
        "(skill) the robot standing still while both its arms whirl in full circles so fast that each is a "
        "disc of streaks at its side, five or six ghost axes round one disc and ghost hammers round the "
        "other, the shoulder sockets white-hot and smoking. Seen exactly from the front. Background: dark "
        "violet",
        "(power) extreme close-up, no body in the picture: the axe head and the stone hammer head knocked "
        "together in the middle like two fists bumping, each on its cone forearm coming in from a lower "
        "corner, and behind the point where they meet a flat yellow burst in the shape of a big cogwheel. "
        "Background: dark teal",
        "(skill) the robot bursting the chains it was bound in: heavy iron chains and a big padlock that "
        "were wound round its ball body snapping apart, broken links and the sprung padlock flying at the "
        "viewer, large in the foreground. Seen from below, the robot's arms flung out, its sockets blazing. "
        "Background: deep red",
    ],
    # Absolute Barrier, Barrier Feedback, Super Alloy, and one more take of the Great Eruption.
    "barrier": [
        "(skill) the robot perfectly at ease inside a dome of light built of eight-sided panels with thick "
        "straight orange edges: it sits on the ground leaning back, cone legs stretched out, while from "
        "every side things smash against the outside of the dome and shatter: arrows, a spear, a boulder, a "
        "fork of lightning. Seen from the front, the robot small in the middle, the dome filling the "
        "picture. Background: dark teal",
        "(power) the shield of light bursting: big eight-sided panes and straight-edged shards of glowing "
        "orange light flying outward in all directions, several straight at the viewer and huge in the "
        "foreground; in the middle, small, the robot standing with its arms thrown out. Seen head-on. "
        "Background: dark navy",
        "(power) the robot plated from horn to toe in polished golden alloy, mirror-bright in hard flat "
        "shapes of light with one four-pointed glint, striking a bodybuilder's pose with both thin tube "
        "arms bent up, axe and hammer raised. Seen from far below, heroic, towering. Background: deep purple "
        "with flat rays",
        "(attack) seen from the ground looking straight up: the robot leaning over the viewer with its "
        "belly hatch wide open, and a fat gush of molten metal pouring straight down at the viewer, widening "
        "as it comes, filling the lower half of the picture; the robot's arms flung wide above. Background: "
        "deep red",
    ],
    # The four arm parts: Spike Arm, Prong Arm, Shield Arm, Speaker Arm.
    "parts": [
        "(attack) the spike arm: the arm ends in a huge rust-red iron spike, a plain cone as long as the "
        "forearm. The robot holds it up proudly, and skewered on it like meat on a kebab are a helmet, a "
        "round shield and a boot. Seen close, the spike on a diagonal right across the picture, the robot's "
        "head and shoulder at the lower left. Background: deep red",
        "(attack) the electrode arm: the arm ends in two brass cones, point to point, with a ball of cyan "
        "lightning between them. The robot has touched it to its own horn: forks of cyan lightning crawl "
        "all over it, and it stands rigid, arms and legs stuck straight out, smoke rising. Seen from the "
        "front. Background: dark navy",
        "(skill) the shield arm: the arm ends in a tall narrow triangle of see-through cyan light with a "
        "small ring near its base. The robot holds it over its head like an umbrella, standing at ease, "
        "while a rain of arrows comes down and bounces off it. Seen from low down in front. Background: "
        "dark teal",
        "(skill) the loudspeaker arm: the arm ends in a big round loudspeaker, grey cone in a green rim. "
        "Pointed at the viewer and huge in the foreground, it blasts thick rings of sound that fill the "
        "picture, and the blast shoves the robot itself backward, small behind the speaker, claw toes "
        "ploughing the ground. Seen head-on. Background: dark purple",
    ],
    # The cards that came after the first round of pictures (2026-12-05), 32 of them in eight sheets. The user
    # asked for varied compositions ("다양한 구도로"), so within a sheet no two pictures are seen from the same
    # place: from straight above, from the ground, in profile, head-on, over the shoulder, from far off.
    # Hammer Uppercut, Megaton Strike, Flail Strike, Barrier Strike.
    "new1": [
        "(attack) an uppercut: the robot's stone hammer has swung up from the ground in a rising arc and "
        "what it hit, a heavy iron safe, is flying straight up, its door burst open. SEEN FROM STRAIGHT "
        "ABOVE, a bird's-eye view looking down: the safe huge and close, rushing up at the viewer, the hammer "
        "under it, and the robot small far below on the cracked ground, its anvil head seen from on top. "
        "Background: deep red ground with a ring of cracks",
        "(attack) the robot falling out of the sky like a meteor, hammer first, wrapped in a cone of "
        "re-entry fire, from so high that the round curve of the world shows. SEEN FROM ABOVE AND BEHIND "
        "IT, over its shoulder, looking down past it along its fall: far below on the ground the target, "
        "one tiny garden snail on a wide empty plain. Background: dark navy sky above, orange fire round "
        "the robot, the plain pale far below",
        "(attack) the robot whirling a chain round over its head, and strung along the chain like beads "
        "not one weight but eight or nine grey double-bladed axe heads. SEEN FROM THE GROUND AT ITS FEET, "
        "looking steeply up: the two cone legs big in the lower corners, the small ball body and head high "
        "in the middle, and the ring of chain and axe heads sweeping round the whole top of the picture. "
        "Background: maroon with flat rays",
        "(attack) the robot using a pane of its shield as a weapon: one big eight-sided panel of glowing "
        "orange light, with thick straight edges, slapped flat forward like a fly swatter. SEEN HEAD-ON "
        "FROM THE TARGET'S PLACE: the pane coming flat at the viewer fills almost the whole picture, and "
        "the robot is seen THROUGH it, tinted orange, arm stretched out behind it. Background: dark teal",
    ],
    # Reserve Punch, Scrap Toss, Chain Assault, Joint Sweep: the companion's attacks.
    "new2": [
        f"(attack) the robot's belly hatch is open and out of it, on a long zigzag scissor-arm of iron "
        f"bars like a boxing glove on a spring, shoots {BUDDY}, stone hammer first. SEEN EXACTLY FROM THE "
        "SIDE, in profile: the big robot standing calmly at the left edge, the scissor-arm running right "
        "across the picture, the small robot at its end at the right edge with a burst of impact shards. "
        "Background: deep red",
        f"(attack) the robot flinging a heap of junk: a bent gear, a kettle, a bicycle wheel, a boot, "
        f"springs and a frying pan, all flying at the viewer, while behind it {BUDDY} holds up the next "
        "piece from a wheelbarrow full of scrap. SEEN HEAD-ON FROM THE TARGET'S PLACE: the junk huge and "
        "foreshortened in the foreground, the kettle nearest, the two robots small behind. Background: "
        "maroon with flat shards",
        f"(attack) {BUDDY} bouncing about like a pinball: one zigzag path of orange streak across the "
        "whole picture with the small robot drawn five times along it, each copy fainter than the last, "
        "the newest one bright, hammer swinging, a burst of shards at every corner of the zigzag; in the "
        "lower left corner the big robot points its axe forward like a general. SEEN FROM HIGH UP AT A "
        "SLANT, a three-quarter view from above, the ground a flat tilted plane. Background: dark purple",
        f"(attack) the big robot spinning on the spot with {BUDDY} riding the end of its outstretched "
        "hammer arm, the small one's little axe held out, so that together they cut one huge flat arc. "
        "SEEN FROM GROUND LEVEL, the viewer lying in the grass: a row of grass blades in the foreground "
        "sliced off clean and flying, the bright arc sweeping across the whole width of the picture just "
        "above them, the two robots beyond, seen from below against the sky. Background: orange dusk sky",
    ],
    # Thermal Spray, Overheat Burst, Final Output, Defense Convert.
    "new3": [
        "(attack) the robot's belly hatch open and fire spraying out of it in a wide flat fan, like water "
        "from a garden hose with a thumb over the end, sweeping from side to side. SEEN FROM BEHIND THE "
        "ROBOT, over its shoulder: the back of its anvil head and one shoulder big and dark in the lower "
        "left foreground, the fan of flame spreading away from it to fill the rest of the picture. "
        "Background: dark navy night, the flame lighting it",
        "(attack) the robot boiling over like a kettle: its whole body glowing orange to yellow-white from "
        "inside, a hard jet of white steam shrieking out of the horn of its anvil head, and the anvil head "
        "itself hopping up off its collar on a column of steam, like a rattling lid. EXTREME CLOSE-UP of "
        "the head and the top of the ball body only, three-quarter view, tilted. Background: deep red",
        "(attack) every opening of the robot firing at once: thick straight beams of orange-white fire out "
        "of the belly hatch, both arm sockets, both leg sockets and the neck collar, in six directions like "
        "a star, its arms, legs and head blown off and flying along the beams. SEEN FROM VERY FAR AWAY, a "
        "wide view: the robot a tiny dark shape in the exact middle, the six beams reaching all the way to "
        "the edges of the picture. Background: black with a faint maroon glow",
        "(attack) the robot has turned its defence into a weapon: wound up like a discus thrower, it flings "
        "a stream of round wooden shields with iron bosses, six or seven of them spinning in a line. SEEN "
        "FROM THE FRONT AND A LITTLE BELOW: the first shield spinning straight at the viewer, huge and "
        "foreshortened, filling the right half, the others smaller behind it back to the robot at the left, "
        "twisted at the end of its throw. Background: dark teal turning red toward the shields",
    ],
    # Grand Eruption!, Truck Rush, Buddy Detonate, Full Deployment.
    "new4": [
        "(attack) a colossal beam of molten light pouring out of the robot's open belly hatch, as thick as "
        "the robot is tall, pale yellow in the middle and orange at its saw-toothed edges, with bright "
        "rings running along it; the robot leans into it, braced, its claw toes ploughing two furrows "
        "backward. SEEN FROM THE SIDE AND FAR OFF, a wide landscape: the robot small at the left, the beam "
        "crossing the whole picture to a mountain range on the right, through which it has punched one "
        "perfectly round hole. Background: dark navy sky, maroon mountains",
        "(attack) the robot rebuilt as a truck out of its own parts, clumsily: the ball body is the cab, "
        "the anvil head sits on the front as the bonnet with its horn pointing forward, the two cone legs "
        "and two cone forearms lie on their sides as four wheels, the axe is the bumper, the belly grate "
        "the radiator grille, the two arm sockets blaze as headlights. SEEN HEAD-ON FROM THE ROAD, very "
        "low, the truck charging straight at the viewer and filling the picture, tilted, dust and stones "
        "thrown up at both sides. Background: deep red with speed streaks",
        f"(skill) {BUDDY} stands alone out in the open, perfectly calm, axe raised in salute, with a "
        "burning fuse sticking up out of the top of its head, sparks at its tip, the fuse almost burnt "
        "down. SEEN FROM BEHIND THE BIG ROBOT'S SHELTER: in the near foreground, big and dark, a boulder "
        "with the big robot crouched behind it, ducking, its hammer held over its own head, and beyond the "
        "boulder, small in the distance, the little robot and its fuse. Background: dark teal with a hard "
        "orange glow round the small robot",
        f"(skill) an army: hundreds of identical small robots, each {BUDDY}, marching out in perfect "
        "ranks, all with their little axes raised at the same angle, the big robot at their head. SEEN FROM "
        "HIGH ABOVE AT A SLANT, looking down the ranks as they stretch away in straight diagonal rows to "
        "the horizon, the nearest few robots large at the bottom edge, the farthest mere dots. Background: "
        "dark teal ground, orange light on every head",
    ],
    # Reserve Defend, Emergency Cool, Force Reboot, Emergency Evade.
    "new5": [
        "(skill) the robot standing guard with a round wooden shield hung on its hammer arm, arrows "
        "sticking in the shield, and strapped on its back a second, identical shield still wrapped in brown "
        "paper and tied with string, kept for tomorrow. SEEN FROM BEHIND, a three-quarter back view: the "
        "wrapped shield on its back big and plain in the middle of the picture, the shield in use beyond "
        "it. Background: dark teal",
        "(skill) the robot, red hot, has dropped itself into a big wooden barrel of water like a smith "
        "quenching iron: a great burst of white steam, water slopping over the rim, and only the anvil head "
        "and the tips of the axe and the hammer sticking up out of the barrel. SEEN FROM STEEPLY ABOVE, "
        "looking down into the round mouth of the barrel. Background: dark navy stone floor",
        "(skill) the robot fixing itself the old way: its own stone hammer arm has just whacked its own "
        "anvil head hard from the side, the head knocked crooked and half off its collar, the glowing eye "
        "slits on the head flickering half dark, a burst of sparks and a few loose bolts flying. EXTREME "
        "CLOSE-UP on the head and the hammer, seen from the front, the head filling the picture. "
        "Background: dark purple",
        "(skill) the robot dodging by coming apart: its head has hopped up, its ball body has dropped low, "
        "its arms and legs have jumped aside, each piece hanging in the air a little apart from the others "
        "with short forks of blue lightning between them, and a long spear flies clean through the gap "
        "where its middle was. SEEN EXACTLY FROM THE SIDE, in profile: the spear crossing the whole "
        "picture level from left to right through the hole in the robot. Background: dark teal",
    ],
    # Furnace Forge, Field Repair, Guts Circuit, Steel Bond.
    "new6": [
        "(skill) the robot as its own smithy: bent far forward, it has laid a white-hot glowing horseshoe "
        "on the flat top of its own anvil head and brings its own stone hammer down on it, sparks flying, "
        "its open belly hatch full of forge fire behind. SEEN FROM JUST ABOVE THE HEAD, looking along the "
        "flat top of the anvil: the anvil top and the glowing horseshoe big across the bottom of the "
        "picture, the hammer coming down at the viewer from the top. Background: deep red fire glow",
        f"(skill) a roadside repair: {BUDDY} is propped up on a car jack with one of its cone legs taken "
        "off and lying beside it next to an oil can and a scatter of bolts, and from underneath it stick "
        "out the two big cone legs of the big robot, which is lying on its back under it at work. SEEN "
        "FROM THE GROUND, exactly from the side, at the level of the jack. Background: dark teal",
        "(power) the robot beaten half to scrap: dented, an arrow stuck in its ball body, one arm hanging "
        "by a wire, two strips of sticking plaster crossed on its head; and yet it rises from one knee, "
        "its eye slits and sockets blazing, a huge flat flame of fighting spirit roaring up behind it. "
        "SEEN FROM LOW DOWN IN FRONT, a three-quarter view, heroic, the flame filling the top of the "
        "picture. Background: dark purple, the flame orange and yellow",
        f"(power) the big robot and {BUDDY} standing side by side on the edge of a cliff before an "
        "enormous setting sun, their two axes raised and crossed above them. SEEN FROM BEHIND AND FAR "
        "BACK: the two are flat black shapes with thin orange rim lines against the huge yellow-orange "
        "disc of the sun, which fills most of the picture; a few flat clouds cross it. Background: the sun, "
        "maroon sky at the edges",
    ],
    # Iron Fortress, Overdrive Engine, and two of the second batch of arms: the gripper, the lantern.
    "new7": [
        "(power) the robot wearing a small stone castle: a round tower with battlements built close round "
        "it like a barrel, only its anvil head showing over the top with a little flag on the horn, its two "
        "arms sticking out of two arrow slits, a tiny drawbridge let down from where its belly hatch is, "
        "and a round moat about its feet. SEEN FROM A HIGH THREE-QUARTER ANGLE, like a model on a table, "
        "the whole tower and moat in view. Background: dark teal",
        "(power) a monstrous engine block bolted on the robot's back, far too big for it, six exhaust "
        "pipes roaring flat tongues of fire; the robot is running flat out, its own back alight, taking no "
        "notice. SEEN FROM RIGHT BEHIND IT, chasing it: the exhaust pipes and their flames huge in the "
        "foreground, blasting at the viewer, the robot beyond them running away into the picture. "
        "Background: deep red with speed streaks",
        "(skill) the gripper arm, playing the arcade claw machine: the claw comes straight down from the "
        "top of the picture and, with great delicacy, lifts one small round shield out of a heap of "
        "helmets, boots and shields. SEEN FROM INSIDE THE HEAP, looking straight up: the open claw huge "
        "overhead, the robot's ball body and head small above it, bent over and peering down. Background: "
        "dark purple",
        "(skill) the lantern arm: the robot creeps through pitch darkness holding the lantern up before "
        "it; the lantern lights a small round pool of yellow-green light with the robot in it, and all "
        "round, in the black, dozens of pairs of round eyes look on. SEEN FROM THE FRONT AT EYE LEVEL AND "
        "FAR OFF: the robot small in the middle, most of the picture flat black with eyes. Background: "
        "black",
    ],
    # The rest of the second batch of arms: Blade Arm, Flail Arm, Gun Arm, Fist Arm.
    "parts2": [
        "(attack) the sword arm: a fencer's full lunge, in perfect form, back leg straight, the sword out "
        "level at full stretch, and on its very point one red apple, neatly split, the two halves just "
        "coming apart. SEEN EXACTLY FROM THE SIDE, in profile: the blade level across the picture, the "
        "robot at the left, the apple at the right edge. Background: deep red",
        "(attack) the flail arm, gone wrong: the two chains have wound themselves round and round the "
        "robot's own head and body, and the two iron balls have come to rest with a clonk on its own anvil "
        "head; it stands stock still, wrapped up, arms pinned. SEEN FROM THE FRONT, CLOSE, at eye level, "
        "the robot from the belly up filling the picture. Background: maroon",
        "(attack) the gun arm, firing without pause: the six barrels a spinning blur with a long flat "
        "tongue of fire, and the spent brass shell cases have piled up in a heap that buries the robot to "
        "its neck. SEEN FROM LOW IN FRONT AND TO ONE SIDE: the heap of brass cases big in the foreground, "
        "more cases raining down, the barrels pointing out over the viewer's head toward the upper right "
        "corner. Background: dark navy lit orange by the fire",
        "(skill) the fist arm: the robot offers the viewer a fist bump, with enormous gravity. SEEN "
        "HEAD-ON: the big cream-yellow fist thrust straight at the viewer, hugely foreshortened, filling "
        "the lower right half of the picture, the arm tapering back to the robot, small and solemn, at "
        "the upper left. Background: dark teal with flat rays",
    ],
    # The third batch of arms: Crossbow Arm, Lance Arm, Stinger Arm, Bomb Arm.
    "parts3": [
        "(attack) the crossbow arm: the robot sights along the crossbow with enormous care at an archery "
        "target only a few steps away; the target already bristles with a dozen bolts, every one of them "
        "in the outermost ring, in the wooden stand or in the ground beside it, none near the middle. SEEN "
        "FROM JUST BEHIND THE ROBOT'S SHOULDER, along the crossbow: the wooden stock and bow big in the "
        "foreground, the target small beyond it. Background: dark green",
        "(attack) the lance arm, at the joust: the robot gallops along the tilting fence on a small wooden "
        "rocking horse, the long yellow-green lance levelled, a little pennant on it, in deadly earnest. "
        "SEEN FROM HIGH ABOVE AND TO ONE SIDE: the long fence running corner to corner across the picture, "
        "the robot and its rocking horse small on it, the lance reaching far ahead of them, a long dust "
        "trail behind. Background: flat ochre sand",
        "(attack) the stinger arm, with a mind of its own: the long red barbed tail has curled round "
        "behind the robot's back and its point hovers a finger's width from the robot's own backside; the "
        "robot looks straight ahead and has noticed nothing. SEEN FROM BEHIND AND LOW: the tail's curl "
        "and its point big in the foreground, the robot's back and legs beyond. Background: deep red",
        "(skill) the bomb arm: the robot holds the round yellow-green bomb out before it as its shield, "
        "the fuse lit and already burnt down nearly to the bomb, spitting sparks, and leans its whole body "
        "as far away from its own arm as it can, head turned away. SEEN CLOSE, FROM THE BOMB'S SIDE: the "
        "bomb and its sparking fuse huge at the right of the picture, the arm stretched out long, the "
        "robot small at the far left, leaning away. Background: dark navy lit yellow-green by the sparks",
    ],
    # The rest of the third batch: Globe Arm and Clam Arm, two takes of each to choose from.
    "parts4": [
        "(skill) the globe arm, read like a fortune teller's crystal ball: the robot sits at a small round "
        "table with a fringed shawl over its anvil head, the glowing blue globe resting on the table "
        "between it and the viewer, thin lightning inside it, and bends over it gravely. SEEN FROM ACROSS "
        "THE TABLE, at the globe's height: the globe big and bright in the middle, lighting the robot "
        "blue from below. Background: dark violet with a few flat stars",
        "(skill) the clam arm, opened like a ring box: the robot is down on one knee and holds the big "
        "frilled clam shell up, open, and in it lies one small pearl. SEEN FROM THE FRONT AND CLOSE: the "
        "open shell and its pearl filling the lower half of the picture, the kneeling robot behind it, "
        "solemn. Background: deep sea blue with a few flat bubbles",
        "(skill) the globe arm as a night light: the robot lies flat on its back asleep, the globe "
        "glowing blue beside its head, three moths circling the globe. SEEN STRAIGHT DOWN FROM ABOVE: the "
        "robot lying across the picture, the round pool of blue light round the globe, everything else "
        "dark. Background: black-blue",
        "(skill) the clam arm, snapped shut on the robot's own other arm: the robot hauls to get free, "
        "one foot braced against the shell, leaning right back. SEEN EXACTLY FROM THE SIDE, the whole "
        "robot in view, the shell low at the right. Background: teal",
    ],
    # The fourth batch of arms (docs/arms_batch4.md): Tusk Arm, Ghost Blade Arm, Axe Arm, Living Shield Arm.
    "parts5": [
        "(attack) the tusk arm, with a mind of its own: the black boar's head on the end of the arm has "
        "smelled something in the forest floor and roots for it, snout down in the earth, tusk ploughing a "
        "furrow, hauling the robot along behind it by its own arm; the robot leans back with both heels "
        "dug in, to no effect. SEEN FROM LOW IN FRONT: the snout, the tusk and the flying clods of earth "
        "big in the foreground, the robot small behind, dragged. Background: dark forest green",
        "(attack) the ghost blade arm: a tall wooden tower shield stands planted in the ground, and the "
        "pale see-through sword has gone clean through it without leaving a mark, as if the shield were "
        "not there; its point comes out of the back and rests on the nose of an empty helmet that had "
        "been hiding behind the shield. SEEN EXACTLY FROM THE SIDE, in profile: the robot at the left at "
        "full lunge, the shield upright in the middle, the helmet at the right. Background: deep red",
        "(attack) the axe arm, an axe in place of its axe: the robot holds its new axe up beside its own "
        "old axe head, which it has taken off and stood on a workbench, and looks from one to the other "
        "with enormous seriousness; the two axes are all but the same. SEEN FROM THE FRONT AND CLOSE: the "
        "two axe heads side by side filling the lower half of the picture, the robot's anvil head above "
        "and behind them, bent over them. Background: maroon",
        "(skill) the living shield arm: the robot has hidden behind the tall wooden shield, all of it, "
        "but for its feet under the shield's lower edge and the long horn of its anvil head sticking out "
        "to one side; a dozen arrows stand in the shield, and one arrow stands in the horn. SEEN FROM THE "
        "FRONT, at eye level: the shield upright and filling the middle of the picture, more arrows "
        "flying in from the viewer's side. Background: dark teal",
    ],
    # The rest of the fourth batch: Cube Arm and Crusher Arm, two takes of each to choose from.
    "parts6": [
        "(skill) the cube arm, held up as an umbrella: rain comes down in sheets, the robot stands in it "
        "with the tall narrow stone block held straight up over its head, far too narrow to keep "
        "anything dry, the water running off the block onto its anvil head, a puddle round its feet; the "
        "block's one round eye looks up at the rain. SEEN FROM THE FRONT, the whole robot in view, a "
        "little from below. Background: dark slate blue with flat slanting rain",
        "(skill) the crusher arm at a fine dinner: the robot sits at a small table with a white cloth, a "
        "napkin tied round its neck, and with the enormous lumpy crab claw cracks one small walnut, bits "
        "of shell flying; a bowl of walnuts waits beside it. SEEN CLOSE, FROM THE CLAW'S SIDE: the big "
        "dark blue claw and the tiny walnut in it huge at the right of the picture, the robot behind it "
        "at the left, solemn. Background: dark teal",
        "(skill) the cube arm in a staring contest: the robot has brought the stone block up before its "
        "own face and stares into the block's one round orange eye, which stares back; neither moves. "
        "SEEN EXACTLY FROM THE SIDE, in profile, close: the robot's anvil head at the left, the block "
        "with its eye at the right, almost touching, the small teal ball hanging between the two stone "
        "blocks. Background: dark violet",
        "(skill) the crusher arm, proud of its work: the robot holds up, pinched in the tip of the "
        "enormous crab claw, one small tin can crushed flat, like a trophy; behind it rises a neat heap "
        "of scrap metal, every piece of it crushed flat the same way. SEEN FROM LOW IN FRONT: the claw and "
        "the flat can big at the top of the picture against the sky, the heap and the robot below. "
        "Background: dark navy lit orange from below",
    ],
    # Overload Injection again, four takes of one picture. The user sent a frame of an animation for the
    # composition ("구도를 이거로": a body seen from below its belly, leaning back, two things driven into its
    # chest) and asked for two syringes stuck in a suffering Axebot. The frame itself is not sent to the
    # model: INJECT says in words where everything is.
    "inject": [
        INJECT.format(place="a bright blue sky with a few flat white clouds, a blue-grey rock cliff down the "
                            "left edge, green treetops low at the right edge"),
        INJECT.format(place="dark violet with big flat maroon shapes"),
        INJECT.format(place="a deep red sky with flat maroon clouds, a dark rock cliff down the left edge"),
        INJECT.format(place="a bright blue sky with a few flat white clouds, a blue-grey rock cliff down the "
                            "left edge") + ". In this one the syringes are even bigger, each as long as the "
                                           "ball body is wide",
    ],
    # The black hole form's four cards: Black Hole Form, Black Hole Strike, Gamma-Ray Eruption, Supernova
    # Defend. The robot in them is the transformed one (NOTES and the third reference say what that is).
    "cosmos": [
        "(power) the moment of the change: the robot's anvil head has come off its collar and is being drawn, "
        "pulled out long and thin like toffee, into the black hole that now floats in its place; its axe head "
        "and its stone hammer head, torn loose, ride round the hole in the ring of fire like two small moons; "
        "the two great arms of night sky have just unfurled and are flung wide. SEEN FROM FAR BELOW IN FRONT, "
        "heroic, towering: the black hole and its ring high in the middle, the two arms filling the top "
        "corners and both sides of the picture. Background: black space and deep violet, a few flat stars",
        "(attack) one of the great arms of night sky brought down like a falling sky on three small horned "
        "imps, its four claws spread wide; the imps are pulled up off the ground toward it, drawn out long and "
        "thin like noodles. SEEN FROM THE GROUND BESIDE THE IMPS, looking up: the clawed hand huge overhead, "
        "filling the upper half of the picture and running off its top, the stars inside it plain to see; "
        "the robot small beyond, at the lower left, leaning into the blow. Background: deep red and maroon",
        "(attack) the two great clawed hands cupped one above and one below the open belly hatch, and from "
        "between them a colossal beam, thicker than the robot is tall, that widens as it goes: the beam is "
        "BLACK, a river of night sky, with stars drawn out into long streaks, a small spiral galaxy and a "
        "ringed planet swept along inside it like leaves in a flood, its edges smooth and rolling like a jet "
        "of water (never saw-toothed), lined with violet and a thin rim of orange fire. SEEN FROM THE SIDE, "
        "CLOSE: the robot at the left edge, thrown back by the recoil, its claw toes ploughing furrows, the "
        "beam filling the right two thirds of the picture from top to bottom. Background: dark maroon, the "
        "ground and the air round the beam pushed away in flat curved bands",
        "(skill) the robot crouched low with its two great arms of night sky wrapped round itself like a "
        "closed shell, and the shell bursting with light like a star blowing up: a blazing ball of "
        "white-yellow with long flat pointed rays; three arrows and a spear that were flying at it have "
        "turned right round in the air, each leaving a hairpin-shaped streak, and fly back the way they "
        "came. SEEN FROM HIGH ABOVE AT A SLANT: the burst in the middle, the rays reaching the edges, the "
        "arrows turning back in the foreground. Background: dark teal, lit pale gold round the burst",
    ],
    # Armored Charge, Combine Protocol, Sacrifice Cannon, Infinite Factory.
    "new8": [
        f"(attack) {BUDDY} charging flat out with a bank vault door strapped to its front: a great round "
        "slab of grey steel with a spoked wheel handle in its middle, twice the little robot's height, so "
        "that only its two cone legs running underneath and the tip of its horn over the top show. SEEN "
        "HEAD-ON FROM LOW DOWN: the vault door coming straight at the viewer and filling most of the "
        "picture, tilted, dust and stones thrown up at both sides; far behind, small, the big robot "
        "pointing the way with its axe. Background: deep red with speed streaks",
        f"(power) the great combination: {BUDDY} stands on top of the big robot's anvil head, and both hold "
        "exactly the same pose, legs apart, axe raised straight up, hammer held out level, as if the two "
        "were one tall robot; nothing joins them, the little one is simply standing up there, balancing. "
        "SEEN FROM FAR BELOW IN FRONT, heroic, towering, the pair rising the whole height of the picture. "
        "Background: deep purple with flat rays bursting from behind them",
        f"(attack) a big circus cannon on two wheels, and loaded into its muzzle {BUDDY}: only its anvil "
        "head sticks out of the barrel, looking straight ahead, perfectly calm. At the breech the big robot "
        "bends to the fuse, which is lit and sparking. SEEN FROM IN FRONT OF THE MUZZLE AND A LITTLE TO ONE "
        "SIDE: the round mouth of the cannon huge in the foreground with the little head in it, the barrel "
        "running back, foreshortened, to the big robot, small, behind. Background: maroon",
        f"(power) one small robot of the same make lies in the foreground in pieces, its anvil head rolled "
        "aside, a wisp of smoke; and behind it the big robot's round belly hatch stands open and out of it, "
        f"one after another down a little ladder, climbs an endless file of fresh ones, each {BUDDY}, eight "
        "of them in view and the next already looking out of the hatch. SEEN AT GROUND LEVEL FROM BESIDE THE "
        "WRECK: the broken head big in the near foreground, the file of new ones marching toward the viewer, "
        "the big robot's belly and hatch filling the top of the picture. Background: dark blue",
    ],
    # Chain Ignition, Meltdown, Emergency Output, Emergency Recall.
    "new9": [
        "(skill) the robot lighting its own fuse: a long fuse runs in loops across the ground and up into "
        "its own open belly hatch, and the robot, bent down, touches the far end of it with a burning "
        "playing card (plain, no marks on it) spiked on the point of its axe; the spark is already racing "
        "along the fuse. SEEN AT GROUND LEVEL ALONG THE FUSE: the spitting spark big in the foreground, the "
        "fuse running away in loops to the robot, smaller, beyond. Background: dark teal lit orange by the "
        "spark",
        "(skill) the robot melting like a candle: its belly glows white-hot, its ball body sags, its cone "
        "legs have run down into a spreading pool of glowing molten iron in which it stands knee-deep, "
        "thick drops falling from its horn and its axe; and still it thrusts its hammer straight forward at "
        "the enemy, unshaken. SEEN FROM LOW IN FRONT, a three-quarter view, the glowing pool spreading "
        "toward the viewer across the bottom of the picture. Background: black and deep red",
        "(skill) in case of emergency, break glass: on the robot's own belly, in place of its grate, sits a "
        "red box with a glass front, and the robot has just smashed the glass with its own stone hammer; "
        "shards fly, and behind the broken glass a big red lever glows. EXTREME CLOSE-UP on the belly, "
        "seen from the front and a little below: the red box and the hammer head filling the picture, the "
        "horn of the head just in view at the top. Background: dark navy with a red warning glow",
        "(skill) the robot getting something back out of its own furnace: its belly hatch stands open, "
        "full of fire, and it has bent itself double and reached its own axe arm deep inside; it is just "
        "drawing out, spiked on the point of the axe, one scorched playing card (plain, no marks on it), "
        "its edges still burning, a curl of smoke. SEEN EXACTLY FROM THE SIDE, CLOSE: the open hatch and "
        "the fire in the middle of the picture, the arm bent round into it, the smoking card coming out "
        "toward the viewer's side. Background: dark teal",
    ],
    # Dual Resonance, Golden Hammer Strike, Field Converter, Phase Leap.
    "new10": [
        "(power) the robot's two arms run a three-legged race: the axe forearm and the hammer forearm are "
        "lashed together side by side with rope, and it brings both down in one blow, axe and hammer "
        "shoulder to shoulder, with a double flash, half orange and half blue. SEEN FROM THE FRONT AND "
        "BELOW: the two tools tied side by side coming down at the viewer, big in the middle of the picture, "
        "the robot's head and body above and behind them. Background: dark violet",
        "(attack) whack-a-mole: the robot's stone hammer has become a huge hammer of shining gold, in hard "
        "flat shapes of light with one four-pointed glint, and it brings it down on a row of three round "
        "holes in the ground, out of which three small horned imps have popped their heads; the first is "
        "already flat under the gold, the other two see it coming. SEEN FROM STEEPLY ABOVE, over the "
        "robot's shoulder: the golden hammer head big in the middle, the three holes below it. Background: "
        "deep red ground",
        "(power) the robot standing proudly behind a round shield made like a stained-glass window: the "
        "eight-sided panes and broken shards of its shattered dome of orange light, pieced together with "
        "thick dark lead lines and strapped on its hammer arm; behind it the jagged stump of the broken "
        "dome still stands, a few last panes falling from it. SEEN FROM THE FRONT, CLOSE, a little below: "
        "the patchwork shield big and glowing in the lower right of the picture. Background: dark teal",
        "(skill) the robot leaping through a hole in the air: at the left hangs an upright ring of "
        "blue-white light, and the robot's back half, cone legs kicking, is just vanishing into it; at the "
        "right hangs a second ring, and out of it the robot's front half is already coming, horn first, "
        "axe raised; between the two rings there is nothing but empty air. SEEN FROM THE SIDE, the two "
        "rings turned a little toward the viewer so that they show as tall ovals. Background: dark indigo",
    ],
    # Arm Check, EMP Jam, Heavy Armor, Barrier Shatter.
    "new11": [
        "(skill) kit inspection: the robot has taken its own two arms off and laid them out on a white "
        "cloth in perfect order, the axe arm and the hammer arm side by side, exactly parallel, with a row "
        "of bolts, an oil can and a folded rag squared up beside them; the armless robot, only two empty "
        "glowing sockets at its sides, bends over them and inspects. SEEN STRAIGHT DOWN FROM ABOVE: the "
        "cloth and the neatly laid parts filling the picture, the robot's round body and horn coming in "
        "from the top edge. Background: dark teal floor",
        "(skill) a huge red horseshoe magnet with grey tips, fixed on the robot's hammer arm in place of "
        "the hammer and held out level; across the picture a small knight has just lost everything of iron "
        "he had: his sword, his shield, his helmet and his breastplate fly through the air toward the "
        "magnet, two of them already stuck on it, and he stands empty-handed in his long striped "
        "underwear, still in his fighting stance. SEEN EXACTLY FROM THE SIDE, in profile: the robot and "
        "the magnet at the left, the armour in flight across the middle, the knight at the right. "
        "Background: dark teal, thin blue arcs of lightning round the magnet",
        "(power) the robot in far too much armour: plate upon plate of thick grey steel bolted on all "
        "round it, a stove door, a manhole cover and a ship's anchor among them, so heavy that it has sunk "
        "to the tops of its cone legs into the stone floor, which has cracked in a star all round it; only "
        "the horn of its head and the tips of the axe and the hammer stick out; a sword that has just "
        "struck it has snapped in two. SEEN FROM LOW IN FRONT, a three-quarter view, the cracks running "
        "toward the viewer. Background: dark navy",
        "(attack) the robot has lifted its own dome of light clean off the ground, whole, like a great "
        "glass bowl turned upside down, balanced on its axe and its hammer above its head, and brings it "
        "down on three small horned imps; the dome, built of eight-sided panels with thick straight orange "
        "edges, is just breaking on them into big panes and straight-edged shards. SEEN FROM THE GROUND "
        "AMONG THE IMPS, looking up: the rim of the dome coming down over the viewer, the robot above and "
        "behind it. Background: dark navy",
    ],
    # Buddy Fetch, Hot Swap, Mass Deploy, Scrap Shards.
    "new12": [
        f"(attack) a giant's leg: an enormous armoured leg and iron boot, only from the knee down in the "
        f"picture, like a tower; and at its heel {BUDDY}, which has run up and drives the point of its horn "
        "into the giant's ankle, tiny and furious, a small sharp flash at the spot. No other robot. SEEN AT "
        "GROUND LEVEL FROM THE SIDE: the boot filling the right half of the picture from top to bottom, the "
        "little robot small at its heel, a trail of dust behind it. Background: deep red",
        "(skill) changing the guard like changing a light bulb: the big robot stands with its two arms "
        "spread like a pair of scales. On the flat of its axe, on one side, it lifts away a small robot of "
        "the same make that is dented, blackened and smoking, an arrow stuck in it; on its hammer, on the "
        "other side, waits a second small robot to be set down in its place, spotless and shining, still "
        "tied round with a red ribbon and a bow. SEEN FROM THE FRONT at eye level, the big robot in the "
        "middle, a small one at each side of the picture. Background: dark teal",
        f"(skill) a parachute drop: the air is full of small robots, each {BUDDY}, coming down under round "
        "parachutes, dozens of them, near and far, every little axe raised at the same angle. No big robot. "
        "SEEN FROM UP AMONG THEM, looking down: the nearest canopy big in the foreground with its robot "
        "hanging under it, the rest below it smaller and smaller, down to dots, and on the ground far "
        "beneath three small horned imps looking up. Background: a yellow and orange evening sky, dark "
        "ground",
        "(attack) a small robot of the same make going off like a firework: it has burst into a ring of "
        "flying parts, cogwheels, bolts, springs, its two little cone legs, its axe head, all shooting "
        "outward in straight lines from the place where it stood, where only its small anvil head still "
        "hangs in the air, spinning; three horned imps round about are struck by the parts. SEEN FROM "
        "STRAIGHT ABOVE: the burst a star of streaks filling the picture, the little head at its centre; "
        "in one corner the big robot crouches behind its own raised hammer. Background: maroon ground",
    ],
    # Incinerate, Purge Defend, Scrap Cleanse, Scrap Dredge.
    "new13": [
        "(skill) the robot as a pedal bin: it stands on one leg and with the claw toes of the other treads "
        "on a small pedal on the ground, at which its round belly hatch has swung up open like a lid, fire "
        "inside; and off the point of its axe it drops one crumpled ball of paper in. SEEN FROM THE FRONT, "
        "CLOSE, at the height of the belly: the open hatch and the paper falling into the fire in the "
        "middle of the picture, the pedal and the foot at the bottom. Background: dark teal",
        "(skill) the robot stopping arrows with its furnace: it faces them squarely with its belly hatch "
        "wide open, and the arrows that fly at it go straight into the fire and burn up: one is already a "
        "puff of ash in the mouth, one is alight half-way in, one is just arriving. SEEN FROM BEHIND THE "
        "ARROWS AND A LITTLE TO ONE SIDE: the arrows large in the foreground, flying away from the viewer "
        "into the glowing round mouth, the robot standing firm, arms spread. Background: dark teal",
        "(skill) washing day: the robot bent over a wooden washtub full of soapsuds, rubbing a rusty "
        "cogwheel up and down a ribbed washboard with its hammer arm, soap bubbles drifting up; behind it "
        "a washing line, and pegged on it, clean and shining, a row of cogwheels, a spring, a small axe "
        "head and one small cone leg, dripping. SEEN FROM THE FRONT AND A LITTLE ABOVE, a three-quarter "
        "view, the tub big in the foreground. Background: dark teal",
        "(skill) fishing for scrap: the robot sits on the end of a wooden jetty, cone legs dangling, a "
        "fishing rod fixed on its axe arm; on the end of the line is a red horseshoe magnet, just coming "
        "up out of the dark water with its catch stuck all over it: an old boot with a buckle, a cogwheel, "
        "a bent sword and one small anvil head, water streaming off. SEEN FROM LOW OVER THE WATER, from "
        "the side: the magnet and its dripping catch big in the foreground at the right, the robot and the "
        "jetty smaller at the upper left. Background: night-blue water and sky, a pale moon",
    ],
    # Scrap (고철), the token: four takes of one plain picture, one to be put in by hand with "place".
    "scrap": [
        "(skill) a small heap of scrap that was a robot of this make: one cone leg lying on its side with "
        "its three claw toes, a dented anvil head, a cogwheel, a coiled spring and a bent axe head, piled "
        "together. SEEN CLOSE FROM THE FRONT, a little above, the heap filling the picture. Background: "
        "dark teal",
        "(skill) one cone forearm of the robot, torn off, standing upright on its wide end like a traffic "
        "cone, its thin tube arm sticking up out of the top, bent, a last orange spark at its broken end; "
        "one cogwheel and one bolt lying beside it. SEEN CLOSE FROM THE SIDE, at the height of the ground. "
        "Background: dark teal",
        "(skill) a dented anvil head of the robot lying upside down on the ground, its glowing slits gone "
        "dark, with a cogwheel leaning on it and a spring poking out from under it. SEEN FROM THE FRONT "
        "AND A LITTLE ABOVE, a three-quarter view, big in the picture. Background: dark teal",
        "(skill) three pieces of scrap tumbling through the air: a cogwheel, a coiled spring and a "
        "three-toed cone foot, turning as they fly, short flat streaks behind them. SEEN FROM BELOW, the "
        "pieces big and overlapping across the picture's diagonal. Background: dark teal",
    ],
    # 고철 주머니 (Scrap Pocket; was 부품 인양, the fishing picture of new13): four takes of one picture, one to
    # be put in by hand with "place <take.png> scrap_dredge". The user, 2026-12-08: the furnace as a
    # bottomless pocket, the robot in a panic pulling scrap out of it and throwing it, arms flailing. The
    # first sheet (red, the whole robot, calm) was not it: "파란 배경에 클로즈업 느낌으로 땀을 뻘뻘흘리며 진짜
    # 마구 꺼내는 느낌". So: blue, close, sweating, and not drawn deadpan (see NOTES; not one of JOKES).
    "pouch": [
        "(attack) CLOSE-UP, seen from the front: the robot's round belly hatch has swung wide open and the "
        "glowing furnace mouth fills the lower middle of the picture; both tool arms are plunged into it "
        "and whirling, each drawn four times over along curved streaks, and junk is spraying out of the "
        "mouth to every edge of the picture: a cogwheel, a coiled spring, a wrench, a dented kettle, an old "
        "boot, bolts, a tin can. Above, cut off by the top edge, the anvil head bent down over the belly, "
        "big drops of sweat flying off it. Background: deep blue",
        "(attack) CLOSE-UP, seen from the side and a little in front: the robot hunched right over its own "
        "wide-open belly, its anvil head bent down to peer into the glowing mouth, sweat pouring off the "
        "head in big drops; the axe arm is elbow-deep in the belly, hooking out a cogwheel, while the "
        "hammer arm flings a kettle back over its shoulder without looking; behind it the air is thick "
        "with junk already thrown: springs, wrenches, a boot, a pipe elbow, bolts. The robot's upper half "
        "fills the picture, cut off at the legs. Background: deep blue",
        "(attack) EXTREME CLOSE-UP of the digging, like a dog digging a hole: only the wide-open glowing "
        "belly mouth, the round hatch door hanging open beside it, and the axe and the hammer scooping in "
        "it one after the other so fast that each is a fan of four or five overlapping shapes; junk shoots "
        "out between them straight at the viewer and off to both sides: a big cogwheel, a spring, a "
        "wrench, a tin can, a boot, nuts and bolts; fat drops of sweat rain down from above the picture's "
        "top edge. Background: deep blue",
        "(attack) CLOSE-UP, seen from low in front: the robot's head and upper body lean over the viewer, "
        "the anvil head shaking, sweat flying off it in an arc of big drops, a jet of steam whistling out "
        "of its slits; its two tool arms are a blur of curved streaks, and out of the wide-open glowing "
        "belly at the bottom edge a fountain of junk goes up over its head in all directions: cogwheels, "
        "a kettle, a boot, a spring, a wrench, a small anvil, bolts. Background: deep blue",
    ],
    # 바겐 세일 (Bargain Sale): multiplayer-only Skill (all players Stock 12, Exhaust). Four takes of one picture,
    # best one placed with "place <take.png> bargain_sale".
    "bargain": [
        "(skill) seen from above and close on a strong diagonal: one open wooden shipping crate packed with "
        "yellow straw, crammed overflowing with four identical small robots of the same make wedged side by "
        "side like bargain-bin surplus, their anvil horns, glowing belly grates, axes and stone hammers poking "
        "over the wooden rim; a big jagged blank red-and-yellow starburst sale tag hangs from the crate's "
        "front corner on a string, NO text or numbers on the tag. Background: dark teal",
        f"(skill) seen from low down looking up: the big robot standing heroically in the lower left, leaning "
        f"back with both arms flung wide, showering three or four {BUDDY} outward across the sky toward the "
        "viewer like a clearance giveaway; the nearest small robot is huge in the upper right foreground with "
        "a blank red paper price tag tied by a string to its anvil horn, NO text on the tag. Background: dark "
        "navy-teal with bold flat yellow-orange rays bursting behind the robot",
        f"(skill) seen from the front and low down on a strong diagonal: a heavy industrial iron trolley cart "
        f"on thick wheels overflowing with four identical {BUDDY} piled high like clearance stock, rolling fast "
        "toward the lower right with flat speed streaks; behind the cart the big robot leans forward heroically, "
        "axe and stone hammer raised high; a big jagged blank red starburst tag hangs off the front of the cart, "
        "NO text on the tag. Background: dark teal",
        f"(skill) seen from low down looking up on a steep diagonal: two stacked wooden shipping crates bursting "
        f"open as four identical {BUDDY} tumble straight out toward the viewer amidst flat angular wood splinters, "
        "each small robot rigid like factory-fresh surplus stock with a small blank red paper price tag tied to "
        "its collar on a string, NO text on the tags. Background: deep dark teal with flat factory silhouettes",
    ],
}

# The sets drawn as jokes.
JOKES = {"attacks1", "attacks2", "synchro", "defends", "furnace", "furnace2", "stock", "buddy", "tune", "barrier", "parts",
         "new1", "new2", "new3", "new4", "new5", "new6", "new7", "parts2", "parts3", "parts4", "parts5", "parts6",
         "new8", "new9", "new10", "new11", "new12", "new13", "bargain"}
# "inject" is not one of them: its picture is pain, drawn straight. Nor is "cosmos": the form is no joke.

# Which card each picture of a set is for (the card's id without the mod's prefix, in small letters; None for
# a spare take), for the install command.
CARDS = {
    "defends": ["defend_axebot", "reinforced_defend", "ironwall_defend", "cover_defend"],
    "furnace": ["preheat_defend", "wide_eruption", "emergency_vent", "overload_injection"],
    "furnace2": ["furnace_wall", "superheated_core", "double_eruption", "dual_burst"],
    "stock": ["reserve_deploy", "rush_order", "frontline_shift", "field_reinforce"],
    "buddy": ["shadow_protocol", "scrap_recycle", "assembly_line", "boot_up"],
    "tune": ["oil_refill", "arm_overclock", "gear_sync", "limiter_release"],
    "barrier": ["absolute_barrier", "barrier_feedback", "super_alloy", None],
    "parts": ["spike_arm_part_card", "prong_arm_part_card", "shield_arm_part_card", "speaker_arm_part_card"],
    "new1": ["hammer_uppercut", "megaton_strike", "flail_strike", "barrier_strike"],
    "new2": ["reserve_punch", "scrap_toss", "chain_assault", "joint_sweep"],
    "new3": ["thermal_spray", "overheat_burst", "final_output", "defense_convert"],
    "new4": ["grand_eruption_card", "truck_rush_card", "buddy_detonate", "full_deployment"],
    "new5": ["reserve_defend", "emergency_cool", "force_reboot", "emergency_evade"],
    "new6": ["furnace_forge", "field_repair", "guts_circuit", "steel_bond"],
    "new7": ["iron_fortress", "overdrive_engine", "gripper_arm_part_card", "lantern_arm_part_card"],
    "parts2": ["sword_arm_part_card", "flail_arm_part_card", "gun_arm_part_card", "fist_arm_part_card"],
    "parts3": ["crossbow_arm_part_card", "lance_arm_part_card", "stinger_arm_part_card", "bomb_arm_part_card"],
    # Two takes of each: the better one is put in by hand with "place".
    "parts4": [None, None, None, None],
    "parts5": ["tusk_arm_part_card", "ghost_blade_arm_part_card", "axe_arm_part_card", "living_shield_arm_part_card"],
    # Two takes of each (cube_arm_part_card, crusher_arm_part_card): the better one is put in by hand with "place".
    "parts6": [None, None, None, None],
    "cosmos": ["black_hole_form", "black_hole_strike", "gamma_ray_eruption", "supernova_defend"],
    "new8": ["armored_charge", "combine_protocol", "sacrifice_cannon", "infinite_factory"],
    "new9": ["chain_ignition", "meltdown", "emergency_output", "emergency_recall"],
    "new10": ["dual_resonance", "golden_hammer_strike", "field_converter", "phase_leap"],
    "new11": ["arm_check", "emp_jam", "heavy_armor", "barrier_shatter"],
    "new12": ["buddy_fetch", "hot_swap", "mass_deploy", "scrap_shards"],
    "new13": ["incinerate", "purge_defend", "scrap_cleanse", "scrap_dredge"],
    # Four takes of the one token: the one chosen is put in by hand, "place <take.png> scrap".
    "scrap": [None, None, None, None],
    "pouch": [None, None, None, None],
    "bargain": [None, None, None, None],
}

# A picture more for a set that needs one: the arm parts its pictures show, as the workshop preview draws
# them (art/render/arms/<name>.png), side by side.
EXTRA = {"parts": OUT / "arm_parts.png", "parts2": OUT / "arm_parts2.png", "new7": OUT / "arm_parts3.png",
         "parts3": OUT / "arm_parts4.png", "parts4": OUT / "arm_parts5.png", "parts5": OUT / "arm_parts6.png",
         "parts6": OUT / "arm_parts7.png", "cosmos": FORM}
ARMS = {"parts": ("spike", "prong", "shield", "speaker"), "parts2": ("sword", "flail", "gun", "fist"),
        "new7": ("gripper", "lantern"), "parts3": ("crossbow", "lance", "stinger", "bomb"), "parts4": ("globe", "clam"),
        "parts5": ("tusk", "ghostblade", "raideraxe", "livingshield"), "parts6": ("cube", "crusher")}

# What a set needs said on top of the rest.
NOTES = {
    "pouch": "These four are takes of ONE joke, and it is drawn as PANIC, not calm: the robot is rummaging in "
             "its own belly as in a bottomless pocket, desperately, pulling out everything but the thing it "
             "wants and throwing it all away. It has no face, so the panic shows in big pale-blue drops of "
             "sweat flying off its head and body, in the head bent to look into the belly, in the arms drawn "
             "many times over, and in the sheer amount of junk in the air: the picture must be crowded with "
             "it. The background of all four is BLUE (deep blue to night blue, a few big flat lighter-blue "
             "shapes), not red and not teal, so that the orange glow of the belly and the hot junk stand out "
             "against it. Each is a close-up: the robot is cut off by the picture's edges.\n",
    "synchro": "EXCEPTION to the rule against text: each of these four illustrations carries the countdown "
               "62:00 as described, spelled exactly so, and no other text.\n",
    "parts": "The third reference picture shows four arm parts, left to right: the spike, the electrode, the "
             "shield of light, the loudspeaker, each on the robot's cone forearm. In each of these four "
             "illustrations ONE of the robot's arms carries the part named in place of its axe or its "
             "hammer; draw the part as the third reference shows it.\n",
    "parts2": "The third reference picture shows four arm parts, left to right: the sword (a long straight "
              "steel blade with a small crossguard), the flail (a short wooden staff with two grey iron balls "
              "on chains), the gun (a bundle of six grey barrels with tan bands and a round amber glass ball "
              "at its base), the fist (one big clenched fist of pale cream-yellow stone), each on the "
              "robot's cone forearm. In each of these four illustrations ONE of the robot's arms carries the "
              "part named in place of its axe or its hammer; draw the part as the third reference shows "
              "it.\n",
    "parts3": "The third reference picture shows four arm parts, left to right: the crossbow (a brown wooden "
              "crossbow lying along the forearm, loaded with one black bolt), the lance (a very long thin "
              "yellow-green jousting lance with a flared guard near its butt), the stinger (a long red "
              "segmented tail tapering to a point, a row of small yellow thorns along its top), the bomb (a "
              "round yellow-green bomb with two riveted bands and a short fuse on top), each on the robot's "
              "cone forearm. In each of these four illustrations ONE of the robot's arms carries the part "
              "named in place of its axe or its hammer; draw the part as the third reference shows it.\n",
    "parts4": "The third reference picture shows two arm parts, left to right: the globe (a glass ball of "
              "dark blue with a few thin white-blue lightning threads running from a small core inside it, "
              "joined to the forearm by a short ribbed grey hose) and the clam (a big clam shell, white and "
              "ribbed outside with small spikes, with wavy purple lips, a little open, dark inside), each on "
              "the robot's cone forearm. Illustrations 1 and 3 show the globe arm, 2 and 4 the clam arm: ONE "
              "of the robot's arms carries the part named in place of its hammer; draw the part as the third "
              "reference shows it.\n",
    "parts5": "The third reference picture shows four arm parts, left to right: the tusk (the whole head of "
              "a black boar, shaggy, with one pale curved tusk, a yellow eye and pointed ears, its neck on the "
              "forearm and its snout pointing away from it), the ghost blade (a short broad sword of pale "
              "see-through blue-green glass, drawn in bright cyan lines, notched along its edges), the axe (a "
              "round double-bladed axe head of pale grey-green steel with a riveted band and a short spear "
              "point, on a long thin dark teal handle), the living shield (a tall narrow curved shield of "
              "golden-brown wood, with two arrows standing in it), each on the robot's cone forearm. In each "
              "of these four illustrations ONE of the robot's arms carries the part named in place of its axe "
              "or its hammer; draw the part as the third reference shows it.\n",
    "parts6": "The third reference picture shows two arm parts, left to right: the cube (two blocks of pale "
              "sand-yellow stone with patches of green moss, a tall narrow one standing over a short one, a "
              "small teal glass ball hanging between them, and one round orange eye on the tall block) and "
              "the crusher (one enormous crab claw, dark blue-grey, lumpy, its two jaws lined with jagged "
              "teeth, on a short jointed stalk), each on the robot's cone forearm. Illustrations 1 and 3 show "
              "the cube arm, 2 and 4 the crusher arm: ONE of the robot's arms carries the part named in "
              "place of its hammer; draw the part as the third reference shows it.\n",
    "scrap": "EXCEPTION: these four illustrations show NO whole robot. Each shows only loose, broken parts "
             "of a robot of this make, in its colours (dark rust-red iron, grey stone and steel), drawn the "
             "same way. They are four takes of one plain little picture for a small, cheap card: few things, "
             "big and simple, read at a glance.\n",
    "cosmos": "The third reference picture shows the robot CHANGED into its black hole form, twice: as the "
              "game draws it, and as a painted concept. IN ALL FOUR of these illustrations the robot is in "
              "that form, and this overrules what is said above about its head and its arms:\n"
              + FORM_DESIGN
              + "(Only in illustration 1 are the anvil head, the axe and the hammer still to be seen, as they "
              "leave it.) Draw the night sky inside the arms the way everything else is drawn: flat violet "
              "and indigo shapes with hard edges and a few four-pointed stars, no soft glow, no photo of "
              "space.\n",
    "new7": "The third reference picture shows two arm parts, left to right: the gripper (a grey steel ball "
            "joint with two big curved claw jaws) and the lantern (a ball of yellow-green striped light held "
            "in a cage of curved grey claws), each on the robot's cone forearm. In illustrations 3 and 4 ONE "
            "of the robot's arms carries the part named in place of its axe or its hammer; draw the part as "
            "the third reference shows it. Illustrations 1 and 2 show the robot with its own axe and "
            "hammer.\n",
}


def build_reference(game: Path) -> Path:
    """Four of the game's card pictures on the left, the Axebot on the right, on plain grey."""
    folder = game / "images" / "packed" / "card_portraits"
    sheet = Image.new("RGBA", (1536, 800), (96, 92, 90, 255))
    for i, name in enumerate(STYLE):
        picture = Image.open(folder / f"{name}.png").convert("RGBA").resize((500, 380), Image.LANCZOS)
        sheet.alpha_composite(picture, (20 + (i % 2) * 505, 18 + (i // 2) * 385))
    body = Image.open(RENDER / "body.png").convert("RGBA")
    body = body.crop(body.getbbox())
    body.thumbnail((470, 760), Image.LANCZOS)
    sheet.alpha_composite(body, (1045 + (470 - body.width) // 2, (800 - body.height) // 2))
    OUT.mkdir(parents=True, exist_ok=True)
    sheet.convert("RGB").save(REFERENCE)
    build_ancient_reference(folder, body)
    return REFERENCE


def build_ancient_reference(folder: Path, body: Image.Image) -> Path:
    """Four of the game's Ancient card pictures in a row on the left, the Axebot on the right, on plain grey."""
    sheet = Image.new("RGBA", (1536, 580), (96, 92, 90, 255))
    for i, name in enumerate(ANCIENT_STYLE):
        picture = Image.open(folder / f"{name}.png").convert("RGBA").resize((270, 380), Image.LANCZOS)
        sheet.alpha_composite(picture, (16 + i * 280, 100))
    body = body.copy()
    body.thumbnail((380, 540), Image.LANCZOS)
    sheet.alpha_composite(body, (1140 + (380 - body.width) // 2, (580 - body.height) // 2))
    sheet.convert("RGB").save(ANCIENT_REFERENCE)
    return ANCIENT_REFERENCE


def build_parts(which: str = "parts") -> Path:
    """A set's arm parts side by side on plain grey, in the order its note names them."""
    arms = REPO / "art" / "render" / "arms"
    pictures = [Image.open(arms / f"{name}.png").convert("RGBA") for name in ARMS[which]]
    pictures = [picture.crop(picture.getbbox()) for picture in pictures]
    cell = 1536 // len(pictures)
    sheet = Image.new("RGBA", (1536, 480), (96, 92, 90, 255))
    for i, picture in enumerate(pictures):
        picture.thumbnail((min(cell - 34, 520), 420), Image.LANCZOS)
        sheet.alpha_composite(picture, (i * cell + (cell - picture.width) // 2, (480 - picture.height) // 2))
    OUT.mkdir(parents=True, exist_ok=True)
    sheet.convert("RGB").save(EXTRA[which])
    return EXTRA[which]


def build_robot() -> Path:
    """The real robot three times, on plain grey: standing, arms spread (a frame of a move's film), its head."""
    import io
    import subprocess

    frame = subprocess.run(
        ["ffmpeg", "-v", "error", "-ss", "1.75", "-i", str(FILM), "-frames:v", "1", "-f", "image2pipe", "-vcodec", "png", "-"],
        capture_output=True, check=True).stdout
    spread = Image.open(io.BytesIO(frame)).convert("RGBA").crop((0, 90, 580, 680))
    body = Image.open(RENDER / "body.png").convert("RGBA")
    body = body.crop(body.getbbox())
    head = Image.open(RENDER / "head.png").convert("RGBA")
    head = head.crop(head.getbbox())
    sheet = Image.new("RGBA", (1536, 1152), (96, 92, 90, 255))
    body.thumbnail((700, 1050), Image.LANCZOS)
    spread.thumbnail((760, 620), Image.LANCZOS)
    head.thumbnail((640, 420), Image.LANCZOS)
    sheet.alpha_composite(body, (30 + (700 - body.width) // 2, (1152 - body.height) // 2))
    sheet.alpha_composite(spread, (750, 30))
    sheet.alpha_composite(head, (750 + (760 - head.width) // 2, 690 + (420 - head.height) // 2))
    OUT.mkdir(parents=True, exist_ok=True)
    sheet.convert("RGB").save(ROBOT)
    return ROBOT


def build_form() -> Path:
    """The black hole form twice, on plain grey: a frame of its own film, and the concept it was built from."""
    import io
    import subprocess

    film = REPO / "art" / "render" / "moves" / "black_hole.mp4"
    frame = subprocess.run(
        ["ffmpeg", "-v", "error", "-ss", "6.75", "-i", str(film), "-frames:v", "1", "-f", "image2pipe", "-vcodec", "png", "-"],
        capture_output=True, check=True).stdout
    shown = Image.open(io.BytesIO(frame)).convert("RGBA").crop((0, 20, 1060, 720))
    sheet = Image.new("RGBA", (1536, 620), (96, 92, 90, 255))
    shown.thumbnail((740, 580), Image.LANCZOS)
    sheet.alpha_composite(shown, (20 + (740 - shown.width) // 2, (620 - shown.height) // 2))
    concepts = sorted((REPO / "art" / "gen" / "blackhole").glob("blackhole_head_gpt_*.png"))
    if concepts:
        # The lower right of that sheet is the one the form was built from.
        concept = Image.open(concepts[-1]).convert("RGBA")
        concept = concept.crop((concept.width // 2, concept.height // 2, concept.width, concept.height))
        concept.thumbnail((740, 580), Image.LANCZOS)
        sheet.alpha_composite(concept, (776 + (740 - concept.width) // 2, (620 - concept.height) // 2))
    OUT.mkdir(parents=True, exist_ok=True)
    sheet.convert("RGB").save(FORM)
    return FORM


def place(picture: Path, card: str) -> None:
    """A cut picture into the mod, at the game's two sizes. An upright one is an Ancient card's."""
    image = Image.open(picture).convert("RGB")
    if abs(image.width / image.height - ANCIENT_SIZE[0] / ANCIENT_SIZE[1]) < 0.01:
        image.resize(ANCIENT_SIZE, Image.LANCZOS).save(PORTRAITS / "big" / f"{card}.png")
        image.resize(ANCIENT_SMALL, Image.LANCZOS).save(PORTRAITS / f"{card}.png")
        print("placed", card, "(Ancient: the whole card)")
        return
    if abs(image.width / image.height - 1000 / 760) > 0.01:
        sys.exit(f"{picture} is {image.width}x{image.height}: not the shape of a card picture. Cut it first.")
    image.resize((1000, 760), Image.LANCZOS).save(PORTRAITS / "big" / f"{card}.png")
    image.resize((250, 190), Image.LANCZOS).save(PORTRAITS / f"{card}.png")
    print("placed", card)


def cut(sheet: Path, side: int = 2, ancient: bool = False) -> None:
    """The pictures of a sheet (side x side of them; 1 for a single picture), each at the game's two sizes."""
    picture = Image.open(sheet).convert("RGB")
    width, height = picture.width // side, picture.height // side
    big, small = (ANCIENT_SIZE, ANCIENT_SMALL) if ancient else ((1000, 760), (250, 190))
    for i in range(side * side):
        cell = picture.crop(((i % side) * width, (i // side) * height, (i % side + 1) * width, (i // side + 1) * height))
        # A cell is very nearly the right shape; what is over is trimmed evenly from the long side.
        want = big[0] / big[1]
        if cell.width / cell.height > want:
            trim = (cell.width - round(cell.height * want)) // 2
            cell = cell.crop((trim, 0, cell.width - trim, cell.height))
        else:
            trim = (cell.height - round(cell.width / want)) // 2
            cell = cell.crop((0, trim, cell.width, cell.height - trim))
        stem = sheet.with_name(f"{sheet.stem}_{i + 1}" if side > 1 else f"{sheet.stem}_card")
        cell.resize(big, Image.LANCZOS).save(stem.with_suffix(".png"))
        cell.resize(small, Image.LANCZOS).save(stem.with_name(stem.name + "_small.png"))
        print("cut", stem.with_suffix(".png"))


def main() -> None:
    parser = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    commands = parser.add_subparsers(dest="command", required=True)
    reference = commands.add_parser("reference")
    reference.add_argument("--game", type=Path, required=True, help="the unpacked game folder (holds images/packed)")
    sheet = commands.add_parser("sheet")
    sheet.add_argument("set", choices=sorted(SETS))
    sheet.add_argument("--model", choices=sorted(SIZES), default="gpt")
    sheet.add_argument("--dry-run", action="store_true", help="print the request and its cost, send nothing")
    cutter = commands.add_parser("cut")
    cutter.add_argument("sheet", type=Path)
    cutter.add_argument("--single", action="store_true", help="the picture is one illustration, not a sheet of four")
    cutter.add_argument("--ancient", action="store_true", help="the pictures are upright ones for an Ancient card")
    commands.add_parser("robot")
    ancient = commands.add_parser("ancient")
    ancient.add_argument("card", choices=sorted(ANCIENTS))
    ancient.add_argument("--dry-run", action="store_true", help="print the request and its cost, send nothing")
    installer = commands.add_parser("install")
    installer.add_argument("sheet", type=Path)
    installer.add_argument("set", choices=sorted(CARDS))
    placer = commands.add_parser("place")
    placer.add_argument("picture", type=Path)
    placer.add_argument("card", help="the card's id without the mod's prefix, in small letters: strike_axebot")
    fixer = commands.add_parser("fix")
    fixer.add_argument("sheet", type=Path)
    fixer.add_argument("--model", choices=["nanobanana", "gpt", "seedream", "qwen"], default="nanobanana")
    fixer.add_argument("--what", choices=["robot", "head", "change"], default="robot",
                       help="robot: the whole design (hands, arms, legs, head); head: only which way the anvil head "
                            "points; change: only what --note says")
    fixer.add_argument("--single", action="store_true", help="the picture is one illustration, not a sheet of four")
    fixer.add_argument("--note", default="", help="one more thing to put right, in words")
    fixer.add_argument("--form", action="store_true",
                       help="the robot of this sheet is the black hole form: put it right against that")
    fixer.add_argument("--dry-run", action="store_true", help="print the request and its cost, send nothing")
    arguments = parser.parse_args()

    if arguments.command == "reference":
        print("reference:", build_reference(arguments.game))
        return
    if arguments.command == "cut":
        cut(arguments.sheet, 1 if arguments.single else 2, arguments.ancient)
        return
    if arguments.command == "install":
        cut(arguments.sheet)
        for i, card in enumerate(CARDS[arguments.set]):
            if card:
                place(arguments.sheet.with_name(f"{arguments.sheet.stem}_{i + 1}.png"), card)
        return
    if arguments.command == "place":
        place(arguments.picture, arguments.card)
        return
    if arguments.command == "robot":
        print("robot:", build_robot())
        for which in ARMS:
            print("parts:", build_parts(which))
        print("form:", build_form())
        return

    drawing_ancient = arguments.command == "ancient"
    if drawing_ancient:
        arguments.model = "gpt"
    settings = MODELS[arguments.model]
    fixing = arguments.command == "fix"
    task = {
        "taskType": "imageInference",
        "taskUUID": str(uuid.uuid4()),
        "model": settings["air"],
        "outputFormat": "PNG",
        "outputType": "URL",
        "includeCost": True,
        "deliveryMethod": "async",
    }
    if fixing:
        if arguments.form:
            task["positivePrompt"] = FORM_FIX.format(
                note=f" ALSO: {arguments.note}" if arguments.note else "", **(ONE if arguments.single else SHEET))
        elif arguments.what == "change":
            if not arguments.note:
                sys.exit("fix --what change needs --note: the change, in words.")
            task["positivePrompt"] = CHANGE.format(note=" " + arguments.note, **(ONE if arguments.single else SHEET))
        else:
            task["positivePrompt"] = (HEAD if arguments.what == "head" else FIX).format(
                note=f" ALSO: {arguments.note}" if arguments.note else "", **(ONE if arguments.single else SHEET))
        # The same shape as the sheet it redraws.
        if "resolution" in settings:
            task["resolution"] = settings["resolution"]
        else:
            task["width"], task["height"] = SIZES.get(arguments.model, (2048, 1536))
        width, height = task.get("width", 0), task.get("height", 0)
        references = [arguments.sheet, FORM if arguments.form else ROBOT]
        stem = arguments.sheet.with_name(
            f"{arguments.sheet.stem}_{ {'head': 'head', 'change': 'change'}.get(arguments.what, 'fix')}_{arguments.model}_{time.strftime('%H%M%S')}")
    elif drawing_ancient:
        width, height = ANCIENT_SHEET
        what = ANCIENTS[arguments.card]
        takes = "\n".join(f"{i + 1}. {text}" for i, text in enumerate(what["takes"]))
        task["positivePrompt"] = ANCIENT.format(subject=what["subject"], takes=takes)
        task["width"], task["height"] = width, height
        references = [ANCIENT_REFERENCE, ROBOT]
        stem = OUT / f"ancient_{arguments.card}_{time.strftime('%Y%m%d_%H%M%S')}"
    else:
        width, height = SIZES[arguments.model]
        pictures = "\n".join(f"{i + 1}. {text}" for i, text in enumerate(SETS[arguments.set]))
        task["positivePrompt"] = SHARED.format(pictures=pictures, mood=(DEADPAN if arguments.set in JOKES else "") + NOTES.get(arguments.set, ""))
        task["width"], task["height"] = width, height
        references = [REFERENCE, ROBOT] + ([EXTRA[arguments.set]] if arguments.set in EXTRA else [])
        stem = OUT / f"{arguments.set}_{arguments.model}_{time.strftime('%Y%m%d_%H%M%S')}"
    # No see-through or flat-colour background here: a card picture is full from edge to edge.
    extra = {name: value for name, value in settings["settings"].items() if name not in ("background", "backgroundColor")}
    if extra:
        task["settings"] = extra
    print(f"[{arguments.model}] {settings['air']}, {width}x{height}, 4 pictures, about ${settings['estimate'] * 1.4:.2f}", flush=True)
    if arguments.dry_run:
        print(task["positivePrompt"])
        print("(dry run: nothing sent)")
        return
    for reference in references:
        if not reference.exists():
            sys.exit(f"{reference} is not there yet: build it first (the reference or robot command).")

    record = dict(task)
    key = api_key()
    task["inputs"] = {"referenceImages": [
        "data:image/png;base64," + base64.b64encode(reference.read_bytes()).decode("ascii") for reference in references]}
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
    import urllib.request

    with urllib.request.urlopen(row["imageURL"], timeout=300) as response:
        stem.with_suffix(".png").write_bytes(response.read())
    print(f"[{arguments.model}] saved {stem.with_suffix('.png')} cost ${row.get('cost')}", flush=True)


if __name__ == "__main__":
    main()
