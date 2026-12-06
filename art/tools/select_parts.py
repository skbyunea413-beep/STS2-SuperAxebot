"""Cuts the front-on painting of the Axebot (runware_select.py front) into the pieces the select screen moves
on bones, and writes down where each piece hangs.

    python art/tools/select_parts.py                 # cuts art/gen/select/front_*.png (the newest)
    python art/tools/select_parts.py <front.png>

Into the mod:   SuperAxebot/images/select/axebot/<piece>.png
Into the code:  SuperAxebotCode/Select/View/SelectRigParts.cs   (generated: piece, parent, joint, place)
To look at:     art/render/select/parts_check.png  (the pieces pulled apart, joints marked)

The painting was asked for with nothing overlapping, so a piece is simply what lies inside an outline drawn
round it here, by eye, on the painting's own pixels (1536 x 1536). Only where a limb's tube runs into its
socket does it lie over the body; there the body is mended by copying the far side of the socket's ring
across its middle. Under the head's bottom edge the collar is carried up a little, so that a nodding head
uncovers no hole.

All numbers below are pixels of the painting. If the painting is made again, they have to be measured again.
"""

import sys
from pathlib import Path

import numpy as np
from PIL import Image, ImageDraw, ImageFilter

REPO = Path(__file__).resolve().parents[2]
GEN = REPO / "art" / "gen" / "select"
MOD = REPO / "SuperAxebot" / "images" / "select" / "axebot"
CODE = REPO / "SuperAxebotCode" / "Select" / "View" / "SelectRigParts.cs"
CHECK = REPO / "art" / "render" / "select" / "parts_check.png"

# Outlines, each closing on itself. Where an outline follows the body's edge it was read off the painting.
ARM_L = [(0, 0), (470, 0), (470, 440), (520, 500), (490, 540), (535, 542), (552, 560), (552, 592), (535, 608),
         (468, 604), (463, 640), (463, 700), (0, 700)]
ARM_R = [(1536, 0), (1066, 0), (1066, 440), (1024, 487), (1038, 540), (1000, 540), (982, 556), (978, 576),
         (984, 596), (1004, 610), (1048, 606), (1053, 640), (1055, 700), (1536, 700)]
LEG_L = [(0, 720), (455, 720), (470, 780), (498, 832), (515, 815), (550, 812), (578, 835), (586, 868), (574, 895),
         (600, 912), (673, 940), (757, 955), (757, 1536), (0, 1536)]
LEG_R = [(1536, 720), (1059, 720), (1044, 780), (1016, 832), (999, 815), (964, 812), (936, 835), (928, 868),
         (940, 895), (914, 912), (841, 940), (757, 955), (757, 1536), (1536, 1536)]
HEAD = [(480, 60), (900, 60), (900, 330), (860, 340), (800, 362), (770, 385), (736, 390), (678, 386), (617, 374),
        (575, 366), (540, 352), (480, 340)]

# The part of each limb's outline that lies over the body, and the middle of the socket ring it runs into.
STUBS = [
    ([(490, 540), (535, 542), (552, 560), (552, 592), (535, 608), (468, 604)], (524, 572)),
    ([(1038, 540), (1000, 540), (982, 556), (978, 576), (984, 596), (1004, 610), (1048, 606)], (997, 570)),
    ([(498, 832), (515, 815), (550, 812), (578, 835), (586, 868), (574, 895)], (553, 850)),
    ([(1016, 832), (999, 815), (964, 812), (936, 835), (928, 868), (940, 895)], (961, 850)),
]
# What shows down a socket with nothing in it.
HOLE = (46, 18, 12)

# Knee balls: middle and radius.
KNEE_L, KNEE_R, KNEE = (470, 1005), (1045, 1005), 68
# Where each arm's tube runs into its cone.
ELBOW_L, ELBOW_R = (356, 556), (1140, 560)
# Half a tube's thickness, with room to spare.
TUBE = 40
# The ring of a socket: its dark hole reaches this far from its middle; the glow beyond is this colour.
HOLE_REACH = 22
RING = (250, 158, 62)
# The collar's top face, hidden behind the head: an arc from its left end to its right, this high in the middle.
COLLAR = {"left": 596, "right": 925, "ends": 384, "rise": 40}


def outline(size: tuple[int, int], points: list[tuple[int, int]]) -> np.ndarray:
    mask = Image.new("L", size, 0)
    ImageDraw.Draw(mask).polygon(points, fill=255)
    return np.array(mask) > 0


def disc(size: tuple[int, int], middle: tuple[int, int], radius: float) -> np.ndarray:
    y, x = np.mgrid[: size[1], : size[0]]
    return (x - middle[0]) ** 2 + (y - middle[1]) ** 2 <= radius ** 2


def capsule(size: tuple[int, int], start: tuple[int, int], end: tuple[int, int], radius: float) -> np.ndarray:
    """Everything within a distance of the straight line between two points: a tube."""
    y, x = np.mgrid[: size[1], : size[0]]
    along = np.array(end, dtype=float) - start
    share = np.clip(((x - start[0]) * along[0] + (y - start[1]) * along[1]) / (along ** 2).sum(), 0, 1)
    return (x - start[0] - share * along[0]) ** 2 + (y - start[1] - share * along[1]) ** 2 <= radius ** 2


def main() -> None:
    source = Path(sys.argv[1]) if len(sys.argv) > 1 else sorted(GEN.glob("front_*.png"))[-1]
    painting = Image.open(source).convert("RGBA")
    size = painting.size
    pixels = np.array(painting)
    y, x = np.mgrid[: size[1], : size[0]]

    arm_l, arm_r = outline(size, ARM_L), outline(size, ARM_R)
    leg_l, leg_r = outline(size, LEG_L), outline(size, LEG_R)
    head = outline(size, HEAD)
    knee_l, knee_r = disc(size, KNEE_L, KNEE), disc(size, KNEE_R, KNEE)

    # The four tubes, each from its socket to the joint at its far end. A tube runs a little way in under the
    # cone or the ball it carries, which is drawn over it.
    tube_arm_l = capsule(size, STUBS[0][1], ELBOW_L, TUBE)
    tube_arm_r = capsule(size, STUBS[1][1], ELBOW_R, TUBE)
    tube_leg_l = capsule(size, STUBS[2][1], KNEE_L, TUBE)
    tube_leg_r = capsule(size, STUBS[3][1], KNEE_R, TUBE)
    masks = {
        "arm_l_upper": arm_l & tube_arm_l & (x >= ELBOW_L[0] - 10),
        "arm_l_lower": arm_l & (x <= 440) & ~(tube_arm_l & (x >= ELBOW_L[0] + 2)),
        "arm_r_upper": arm_r & tube_arm_r & (x <= ELBOW_R[0] + 10),
        "arm_r_lower": arm_r & (x >= 1100) & ~(tube_arm_r & (x <= ELBOW_R[0] - 2)),
        "leg_l_upper": leg_l & tube_leg_l & ~disc(size, KNEE_L, KNEE - 10),
        "leg_l_lower": leg_l & (x <= 600) & (y >= KNEE_L[1] - KNEE - 6) & ~(tube_leg_l & ~knee_l),
        "leg_r_upper": leg_r & tube_leg_r & ~disc(size, KNEE_R, KNEE - 10),
        "leg_r_lower": leg_r & (x >= 915) & (y >= KNEE_R[1] - KNEE - 6) & ~(tube_leg_r & ~knee_r),
        "head": head,
    }

    # The body: what is left, mended where something lay over it.
    body = pixels.copy()
    taken = arm_l | arm_r | leg_l | leg_r | head
    body[taken, 3] = 0
    for points, middle in STUBS:
        stub = outline(size, points)
        ys, xs = np.nonzero(stub)
        across_x, across_y = 2 * middle[0] - xs, 2 * middle[1] - ys
        far = ~stub[across_y, across_x] & ~taken[across_y, across_x]
        body[ys[far], xs[far]] = pixels[across_y[far], across_x[far]]
        body[ys[~far], xs[~far]] = RING + (255,)
        down = (xs - middle[0]) ** 2 + (ys - middle[1]) ** 2 <= HOLE_REACH ** 2
        body[ys[down], xs[down]] = HOLE + (255,)
        # Soften the mend.
        patch = Image.fromarray(body).filter(ImageFilter.GaussianBlur(2.5))
        soft = np.array(Image.fromarray((stub * 255).astype(np.uint8)).filter(ImageFilter.GaussianBlur(2))) / 255
        body[stub] = np.array(patch)[stub]
        body[..., 3] = np.maximum(body[..., 3], (soft * 255 * stub).astype(np.uint8))
    # The collar's top, which the head hid: its paint carried straight up from the head's bottom edge to an arc.
    span = (COLLAR["right"] - COLLAR["left"]) / 2
    for column in range(COLLAR["left"], COLLAR["right"]):
        rows = np.nonzero(head[:, column] & (pixels[:, column, 3] > 200))[0]
        if len(rows) == 0 or pixels[rows.max() + 1, column, 3] < 200:
            continue
        cut = rows.max()
        off = (column - COLLAR["left"] - span) / span
        top = int(COLLAR["ends"] - COLLAR["rise"] * np.sqrt(max(1 - off * off, 0)))
        if top <= cut:
            body[top: cut + 1, column] = pixels[cut + 1: cut + 4, column].mean(axis=0).astype(np.uint8)
    masks["body"] = body[..., 3] > 0

    MOD.mkdir(parents=True, exist_ok=True)
    for stale in MOD.glob("*.png"):
        stale.unlink()
    places = {}
    for name, mask in masks.items():
        layer = body.copy() if name == "body" else pixels.copy()
        if name != "body":
            # A soft edge where the outline cuts through paint.
            soft = np.array(Image.fromarray((mask * 255).astype(np.uint8)).filter(ImageFilter.GaussianBlur(1.2))) / 255
            layer[..., 3] = (layer[..., 3] * np.clip(soft * 2 - 0.5, 0, 1) * mask).astype(np.uint8)
        piece = Image.fromarray(layer)
        box = piece.getchannel("A").point(lambda value: 255 if value > 4 else 0).getbbox()
        box = (max(box[0] - 2, 0), max(box[1] - 2, 0), min(box[2] + 2, size[0]), min(box[3] + 2, size[1]))
        piece.crop(box).save(MOD / f"{name}.png")
        places[name] = box
        print(f"{name:12} {box[2] - box[0]:4} x {box[3] - box[1]:4} at {box[0]}, {box[1]}")

    # Piece, the piece it hangs from, the joint it turns about, and how far back it is drawn (0 first).
    rig = [
        ("body", "", (757, 690), 2),
        ("leg_l_upper", "body", STUBS[2][1], 3),
        ("leg_l_lower", "leg_l_upper", KNEE_L, 4),
        ("leg_r_upper", "body", STUBS[3][1], 3),
        ("leg_r_lower", "leg_r_upper", KNEE_R, 4),
        ("arm_l_upper", "body", STUBS[0][1], 5),
        ("arm_l_lower", "arm_l_upper", ELBOW_L, 6),
        ("arm_r_upper", "body", STUBS[1][1], 5),
        ("arm_r_lower", "arm_r_upper", ELBOW_R, 6),
        ("head", "body", (735, 388), 7),
    ]
    lines = [
        "// Generated by art/tools/select_parts.py from " + source.name + ". Do not edit: run the tool again.",
        "using Godot;",
        "",
        "namespace SuperAxebot.SuperAxebotCode.Select.View;",
        "",
        "/// <summary>One piece of the select screen's Axebot: where its picture lies in the painting, the piece it",
        "/// hangs from, the joint it turns about (in the painting's pixels) and its place in the drawing order.</summary>",
        "public readonly record struct SelectRigPart(string Name, string Parent, Vector2 Corner, Vector2 Size, Vector2 Joint, int Order);",
        "",
        "public static class SelectRigParts",
        "{",
        f"    public static readonly Vector2 Painting = new({size[0]}f, {size[1]}f);",
        "",
        "    public static readonly SelectRigPart[] All =",
        "    [",
    ]
    for name, parent, joint, order in rig:
        box = places[name]
        lines.append(f'        new("{name}", "{parent}", new Vector2({box[0]}f, {box[1]}f), new Vector2({box[2] - box[0]}f, {box[3] - box[1]}f), '
                     f"new Vector2({joint[0]}f, {joint[1]}f), {order}),")
    lines += ["    ];", "}", ""]
    CODE.parent.mkdir(parents=True, exist_ok=True)
    CODE.write_text("\n".join(lines), encoding="utf-8")
    print("wrote", CODE)

    # To look at: the pieces pulled apart from the body's middle, joints marked.
    spread = 1.35
    sheet = Image.new("RGBA", (int(size[0] * spread) + 200, int(size[1] * spread) + 200), (40, 70, 110, 255))
    marks = ImageDraw.Draw(sheet)
    for name, parent, joint, order in sorted(rig, key=lambda part: part[3]):
        box = places[name]
        piece = Image.open(MOD / f"{name}.png")
        shift = (0, 0) if name == "body" else (int((joint[0] - 757) * (spread - 1)), int((joint[1] - 690) * (spread - 1)))
        if "lower" in name:
            shift = (int(shift[0] * 1.5), int(shift[1] * 1.5))
        at = (box[0] + shift[0] + 280, box[1] + shift[1] + 260)
        sheet.alpha_composite(piece, at)
        dot = (joint[0] + shift[0] + 280, joint[1] + shift[1] + 260)
        marks.ellipse([dot[0] - 7, dot[1] - 7, dot[0] + 7, dot[1] + 7], fill=(0, 255, 255, 255), outline=(0, 0, 0, 255))
    CHECK.parent.mkdir(parents=True, exist_ok=True)
    sheet.convert("RGB").resize((sheet.width // 2, sheet.height // 2), Image.LANCZOS).save(CHECK)
    print("wrote", CHECK)


if __name__ == "__main__":
    main()
