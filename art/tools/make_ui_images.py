"""Builds the character UI images and the placeholder card art from a render of the vanilla Axebot rig.

Usage: python art/tools/make_ui_images.py   (run from the repo root; needs art/render/idle.png, made with
       spine-agent: render axe_bot.skel --anim idle_loop --time 0.5 --size 1200 --bg transparent)
"""
from PIL import Image, ImageDraw, ImageFilter, ImageOps

SRC = "art/render/idle.png"
UI = "SuperAxebot/images/charui/"
CARDS = "SuperAxebot/images/card_portraits/"


def load_bot():
    im = Image.open(SRC).convert("RGBA")
    im = im.crop((0, 0, im.width, im.height - 40))      # the renderer's caption sits in the bottom-left corner
    im = im.crop(im.getbbox())
    return ImageOps.mirror(im)                           # the player faces right


def backdrop(size, top=(246, 170, 60), bottom=(120, 48, 20)):
    w, h = size
    bg = Image.new("RGBA", size)
    px = bg.load()
    for y in range(h):
        t = y / max(1, h - 1)
        c = tuple(int(top[i] + (bottom[i] - top[i]) * t) for i in range(3)) + (255,)
        for x in range(w):
            px[x, y] = c
    # speed lines from the centre, the cheapest super-robot backdrop there is
    d = ImageDraw.Draw(bg, "RGBA")
    cx, cy = w / 2, h * 0.45
    import math
    for i in range(36):
        a = i * math.tau / 36
        r = max(w, h) * 1.2
        d.polygon([(cx, cy), (cx + math.cos(a) * r, cy + math.sin(a) * r),
                   (cx + math.cos(a + 0.05) * r, cy + math.sin(a + 0.05) * r)], fill=(255, 235, 170, 60))
    return bg


def place(bot, size, box, bg=None):
    """Paste the part of the bot given by box (fractions of the bot: x0, y0, x1, y1) scaled to cover size."""
    w, h = size
    x0, y0, x1, y1 = box
    part = bot.crop((int(x0 * bot.width), int(y0 * bot.height), int(x1 * bot.width), int(y1 * bot.height)))
    scale = max(w / part.width, h / part.height)
    part = part.resize((max(1, round(part.width * scale)), max(1, round(part.height * scale))), Image.LANCZOS)
    out = bg if bg is not None else Image.new("RGBA", size, (0, 0, 0, 0))
    out.alpha_composite(part, ((w - part.width) // 2, (h - part.height) // 2))
    return out


def fit(bot, size, bg, margin=0.06):
    """Whole bot, fitted inside size with a margin."""
    w, h = size
    scale = min(w * (1 - 2 * margin) / bot.width, h * (1 - 2 * margin) / bot.height)
    part = bot.resize((round(bot.width * scale), round(bot.height * scale)), Image.LANCZOS)
    bg.alpha_composite(part, ((w - part.width) // 2, (h - part.height) // 2))
    return bg


def main():
    bot = load_bot()
    head_box = (0.22, 0.0, 0.92, 0.50)          # anvil head and shoulders

    select = place(bot, (132, 195), (0.18, 0.0, 0.88, 0.80), backdrop((132, 195)))
    select.convert("RGB").save(UI + "char_select_axebot.png")
    locked = ImageOps.grayscale(select.convert("RGB")).point(lambda v: int(v * 0.45))
    locked.convert("RGB").save(UI + "char_select_axebot_locked.png")

    place(bot, (128, 128), head_box).save(UI + "character_icon_axebot.png")
    place(bot, (128, 128), head_box).save(UI + "map_marker_axebot.png")

    fit(bot, (1000, 760), backdrop((1000, 760))).convert("RGB").save(CARDS + "big/card.png")
    fit(bot, (250, 190), backdrop((250, 190))).convert("RGB").save(CARDS + "card.png")
    fit(bot, (420, 420), backdrop((420, 420))).convert("RGB").save("SuperAxebot/mod_image.png")


if __name__ == "__main__":
    main()
