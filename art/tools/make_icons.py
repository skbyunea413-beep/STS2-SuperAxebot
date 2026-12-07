"""Makes the mod's small pictures: one icon per arm and the rest site "Modify" option (and, only when asked
with "toolbox", the old shape-drawn Toolbox relic: the relics' pictures now come from runware_relics.py).

Usage: python art/tools/make_icons.py          (run from the repo root; makes all of them again)
       python art/tools/make_icons.py toolbox  the old shape-drawn Toolbox, over the generated one
       python art/tools/make_icons.py arms2    only the second batch of arms: their icons and stand-in cards
       python art/tools/make_icons.py arms3    only the third batch of arms: their icons and stand-in cards
       python art/tools/make_icons.py arms4    only the fourth batch of arms: their icons and stand-in cards

The arm icons and the Modify picture are cut from pictures of the real Spine arms. Those come from the
workshop preview, so run it first whenever an arm changes:
    <godot> --path tools/workshop_preview -- --arms      (writes art/render/arms/*.png)
That Toolbox is drawn from shapes at 4x size and scaled down.
"""
import math
import os
import random
import sys
from PIL import Image, ImageDraw, ImageFilter

SS = 4  # supersampling


def gear(d, cx, cy, r_out, r_in, teeth, fill, hole=None):
    pts = []
    for i in range(teeth * 4):
        a = i * math.tau / (teeth * 4)
        r = r_out if i % 4 in (0, 1) else r_in
        pts.append((cx + math.cos(a) * r, cy + math.sin(a) * r))
    d.polygon(pts, fill=fill)
    if hole:
        hr = r_in * 0.42
        d.ellipse((cx - hr, cy - hr, cx + hr, cy + hr), fill=hole)


def wrench(d, x0, y0, x1, y1, width, fill):
    """A wrench from (x0, y0) (the jaw end) to (x1, y1)."""
    d.line((x0, y0, x1, y1), fill=fill, width=int(width))
    r = width * 1.25
    d.ellipse((x0 - r, y0 - r, x0 + r, y0 + r), fill=fill)
    d.ellipse((x1 - width * 0.7, y1 - width * 0.7, x1 + width * 0.7, y1 + width * 0.7), fill=fill)
    # the jaw's notch
    ang = math.atan2(y0 - y1, x0 - x1)
    nx, ny = x0 + math.cos(ang) * r * 0.75, y0 + math.sin(ang) * r * 0.75
    n = width * 0.55
    d.ellipse((nx - n, ny - n, nx + n, ny + n), fill=(0, 0, 0, 0))


def canvas(w, h):
    return Image.new("RGBA", (w * SS, h * SS), (0, 0, 0, 0))


def finish(im, w, h, path, outline=None):
    im = im.resize((w, h), Image.LANCZOS)
    if outline:
        a = im.getchannel("A").filter(ImageFilter.MaxFilter(5))
        edge = Image.new("RGBA", im.size, outline)
        edge.putalpha(a)
        edge.alpha_composite(im)
        im = edge
    os.makedirs(os.path.dirname(path), exist_ok=True)
    im.save(path)
    return im


def toolbox(size):
    im = canvas(size, size)
    d = ImageDraw.Draw(im)
    u = size * SS / 100
    body, dark, metal = (226, 120, 40, 255), (92, 44, 16, 255), (200, 204, 210, 255)
    d.rounded_rectangle((38 * u, 22 * u, 62 * u, 42 * u), radius=5 * u, outline=dark, width=int(5 * u))  # handle
    wrench(d, 78 * u, 20 * u, 56 * u, 46 * u, 6 * u, metal)
    d.rounded_rectangle((12 * u, 38 * u, 88 * u, 84 * u), radius=7 * u, fill=body)
    d.rectangle((12 * u, 52 * u, 88 * u, 58 * u), fill=dark)
    d.rounded_rectangle((43 * u, 48 * u, 57 * u, 64 * u), radius=3 * u, fill=metal)
    return im



ARMS = "art/render/arms/"
INK = (38, 22, 16, 255)


def outlined(im, ink, grow):
    """The picture with a dark rim around it, the way the game's own icons are drawn."""
    rim = im.getchannel("A").filter(ImageFilter.MaxFilter(grow * 2 + 1))
    out = Image.new("RGBA", im.size, ink)
    out.putalpha(rim)
    out.alpha_composite(im)
    return out


def arm_icon(arm, name, head):
    """A 64x64 icon of the arm's weapon end. head = how much of the arm's length, from the tip, to show."""
    im = Image.open(ARMS + arm + ".png").convert("RGBA")
    left, top, right, bottom = im.getbbox()
    left = right - int((right - left) * head)
    top, bottom = im.crop((left, top, right, bottom)).getbbox()[1] + top, bottom
    piece = im.crop((left, top, right, bottom))
    top, bottom = piece.getbbox()[1], piece.getbbox()[3]
    piece = piece.crop((0, top, piece.width, bottom))
    side = max(piece.size)
    square = Image.new("RGBA", (side, side), (0, 0, 0, 0))
    square.alpha_composite(piece, ((side - piece.width) // 2, (side - piece.height) // 2))
    small = square.resize((54, 54), Image.LANCZOS)
    icon = Image.new("RGBA", (64, 64), (0, 0, 0, 0))
    icon.alpha_composite(small, (5, 5))
    icon = outlined(icon, INK, 2)
    os.makedirs("SuperAxebot/images/enchantments", exist_ok=True)
    icon.save(f"SuperAxebot/images/enchantments/{name}.png")


def arm_card(arm, name):
    """A stand-in card picture for an arm that has no painted one yet: the real arm, big, rimmed in the
    amber of the painted cards, on their red. 1000x760 and 250x190."""
    w, h = 1000, 760
    card = Image.new("RGBA", (w, h), (96, 18, 20, 255))
    d = ImageDraw.Draw(card)
    # Two flat sweeps of lighter and darker red, as the painted cards have behind the arm.
    d.polygon([(0, 0), (430, 0), (250, 150), (0, 300)], fill=(128, 26, 26, 255))
    d.polygon([(w, h), (w, 330), (760, 520), (470, h)], fill=(70, 12, 18, 255))
    d.polygon([(w, 0), (w, 170), (820, 60), (700, 0)], fill=(118, 22, 24, 255))
    rng = random.Random(name)
    for _ in range(7):  # a few sparks
        x, y, s = rng.uniform(80, w - 80), rng.uniform(60, h - 60), rng.uniform(14, 30)
        d.polygon([(x, y), (x + s * 1.8, y - s * 0.7), (x + s * 0.9, y + s * 0.6)], fill=(232, 130, 30, 255))

    im = Image.open(ARMS + arm + ".png").convert("RGBA")
    piece = im.crop(im.getbbox())
    scale = min(w * 0.86 / piece.width, h * 0.84 / piece.height)
    piece = piece.resize((int(piece.width * scale), int(piece.height * scale)), Image.LANCZOS)
    layer = Image.new("RGBA", (w, h), (0, 0, 0, 0))
    layer.alpha_composite(piece, ((w - piece.width) // 2, (h - piece.height) // 2))
    layer = outlined(layer, INK, 5)
    layer = outlined(layer, (240, 176, 60, 255), 5)
    card.alpha_composite(layer)
    card = card.convert("RGB")
    os.makedirs("SuperAxebot/images/card_portraits/big", exist_ok=True)
    card.save(f"SuperAxebot/images/card_portraits/big/{name}.png")
    card.resize((250, 190), Image.LANCZOS).save(f"SuperAxebot/images/card_portraits/{name}.png")


def second_batch():
    """The plainer arms that came after the first four. Their cards are stand-ins (arm_card) until painted."""
    for arm, head in [("sword", 0.62), ("flail", 0.5), ("gun", 0.62), ("fist", 0.45), ("gripper", 0.5), ("lantern", 0.45)]:
        arm_icon(arm, arm + "armpart", head)
        arm_card(arm, arm + "_arm_part_card")


def third_batch():
    """The arms of the third batch. Their cards are stand-ins (arm_card) until painted."""
    for arm, head in [("crossbow", 0.72), ("lance", 0.8), ("stinger", 0.62), ("bomb", 0.5), ("globe", 0.55), ("clam", 0.5)]:
        arm_icon(arm, arm + "armpart", head)
        arm_card(arm, arm + "_arm_part_card")


def fourth_batch():
    """The arms of the fourth batch (docs/arms_batch4.md): their icons and stand-in cards. Not part of a plain
    run. The cards are painted since 2026-12-07 (runware_cards.py, sets parts5 and parts6): running this
    again writes the stand-ins over the paintings, which then have to be put back with "install"/"place"."""
    for arm, icon, card, head in [("tusk", "tusk", "tusk", 0.62), ("ghostblade", "ghostblade", "ghost_blade", 0.72),
                                  ("raideraxe", "axe", "axe", 0.6), ("livingshield", "livingshield", "living_shield", 0.55),
                                  ("cube", "cube", "cube", 0.5), ("crusher", "crusher", "crusher", 0.6)]:
        arm_icon(arm, icon + "armpart", head)
        arm_card(arm, card + "_arm_part_card")


def bolt_points(x0, y0, x1, y1, rng):
    """A jagged path from one point to another."""
    steps = 6
    px, py = y0 - y1, x1 - x0
    length = math.hypot(px, py) or 1
    points = []
    for i in range(steps + 1):
        t = i / steps
        wobble = 0 if i in (0, steps) else rng.uniform(-1, 1) * length * 0.16
        points.append((x0 + (x1 - x0) * t + px / length * wobble, y0 + (y1 - y0) * t + py / length * wobble))
    return points


def modify_option():
    """Rest site option, 256x169 like the game's own: an arm pulled off its shoulder, lightning between."""
    w, h = 256, 169
    s = SS
    rng = random.Random(7)
    im = canvas(w, h)
    d = ImageDraw.Draw(im)

    # A ragged-edged panel with a burst behind the arm.
    edge = []
    for i in range(72):
        t = i / 72
        if t < 0.25:
            x, y = 8 + (w - 16) * (t / 0.25), 8
        elif t < 0.5:
            x, y = w - 8, 8 + (h - 16) * ((t - 0.25) / 0.25)
        elif t < 0.75:
            x, y = w - 8 - (w - 16) * ((t - 0.5) / 0.25), h - 8
        else:
            x, y = 8, h - 8 - (h - 16) * ((t - 0.75) / 0.25)
        edge.append(((x + rng.uniform(-2.5, 2.5)) * s, (y + rng.uniform(-2.5, 2.5)) * s))
    d.polygon(edge, fill=(196, 104, 38, 255))
    inner = [(w * s / 2 + (x - w * s / 2) * 0.93, h * s / 2 + (y - h * s / 2) * 0.9) for x, y in edge]
    d.polygon(inner, fill=(232, 150, 52, 255))
    cx, cy = 92 * s, 96 * s
    for i in range(14):
        a0 = i * math.tau / 14 + 0.1
        a1 = a0 + math.tau / 28 * rng.uniform(0.5, 1.0)
        r = 400 * s
        d.polygon([(cx, cy), (cx + math.cos(a0) * r, cy + math.sin(a0) * r), (cx + math.cos(a1) * r, cy + math.sin(a1) * r)],
                  fill=(246, 190, 84, 255))
    mask = Image.new("L", im.size, 0)
    ImageDraw.Draw(mask).polygon(inner, fill=255)
    panel = Image.new("RGBA", im.size, (0, 0, 0, 0))
    ImageDraw.Draw(panel).polygon(edge, fill=(196, 104, 38, 255))
    panel.paste(im, (0, 0), mask)
    im = panel
    d = ImageDraw.Draw(im)

    # The shoulder it came off.
    d.ellipse((cx - 44 * s, cy - 44 * s, cx + 44 * s, cy + 44 * s), fill=INK)
    d.ellipse((cx - 36 * s, cy - 36 * s, cx + 36 * s, cy + 36 * s), fill=(124, 58, 36, 255))
    d.ellipse((cx - 22 * s, cy - 22 * s, cx + 22 * s, cy + 22 * s), fill=(70, 60, 62, 255))
    d.ellipse((cx - 14 * s, cy - 14 * s, cx + 14 * s, cy + 14 * s), fill=(150, 220, 255, 255))

    # The arm, pulled away to the right.
    arm = Image.open(ARMS + "axe.png").convert("RGBA")
    arm = arm.crop(arm.getbbox())
    scale = 118 * s / arm.width
    arm = arm.resize((int(arm.width * scale), int(arm.height * scale)), Image.LANCZOS)
    arm = outlined(arm, INK, 3 * s)
    ax, ay = 124 * s, 40 * s
    im.alpha_composite(arm, (ax, ay))
    d = ImageDraw.Draw(im)

    # Lightning from the shoulder to the arm's plug end (its top-left corner).
    plug = (ax + 8 * s, ay + 10 * s)
    paths = [bolt_points(cx + rng.uniform(-8, 8) * s, cy + rng.uniform(-8, 8) * s, *plug, rng) for _ in range(2)]
    for width, colour in ((10 * s, INK), (6 * s, (120, 210, 255, 255)), (2 * s, (255, 255, 255, 255))):
        for path in paths:
            d.line(path, fill=colour, width=width, joint="curve")

    im = im.resize((w, h), Image.LANCZOS)
    os.makedirs("SuperAxebot/images/ui", exist_ok=True)
    im.save("SuperAxebot/images/ui/option_modify.png")


def main():
    if sys.argv[1:] == ["arms2"]:
        second_batch()
        return
    if sys.argv[1:] == ["arms3"]:
        third_batch()
        return
    if sys.argv[1:] == ["arms4"]:
        fourth_batch()
        return
    if sys.argv[1:] == ["toolbox"]:
        rel = "SuperAxebot/images/relics/"
        dark = (60, 28, 10, 255)
        finish(toolbox(94), 94, 94, rel + "toolbox.png", outline=dark)
        finish(toolbox(256), 256, 256, rel + "big/toolbox.png", outline=dark)
        small = toolbox(94).resize((94, 94), Image.LANCZOS)
        a = small.getchannel("A").filter(ImageFilter.MaxFilter(7))
        white = Image.new("RGBA", small.size, (255, 255, 255, 255))
        white.putalpha(a)
        white.save(rel + "toolbox_outline.png")
        return

    second_batch()
    third_batch()
    arm_icon("spike", "spikearmpart", 0.5)
    arm_icon("prong", "prongarmpart", 0.5)
    arm_icon("shield", "shieldarmpart", 0.5)
    arm_icon("speaker", "speakerarmpart", 0.55)
    modify_option()


if __name__ == "__main__":
    main()
