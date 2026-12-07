"""Cuts the heads out of generated sheets: the backdrop made see-through with no green left on the rim, and
every head laid on a same-sized card with the middle of its collar's underside at the same spot, its collar
the same width, so the game can seat any of them with one set of numbers.

    python art/tools/cut_heads.py <sheet.png> name,name,...  [<sheet.png> name,name,...]
    python art/tools/cut_heads.py --stand <sheet.png> name,name,...

Names go left to right, top to bottom; the grid is read from the file name (_3x2p1_), else 4 across, 3 down.
A name of "-" skips that head. --stand is for heads drawn on a thin stub instead of a collar (plain things
worn as they are: a pot, a cone): the stub is cut off and the thing is stood on the collar ring kept in
art/tools/head_collar.png (the bucket head's), at the bucket's size.
Cards land in art/gen/heads/cut/<name>.png with cut.json beside them.
"""

import json
import re
import sys
from pathlib import Path

import numpy as np
from PIL import Image, ImageFilter

OUT = Path(__file__).resolve().parents[1] / "gen" / "heads" / "cut"
# The card, the spot the collar's underside sits on, and how wide every collar is made.
CARD = (960, 800)
SEAT = (480, 770)
COLLAR = 260
# Heads drawn on a thin neck come out much bigger than the rest once every collar is the same width. These are
# made this much smaller about the seat, so that all heads are about one size on the body (their collars end
# up a little narrower than the others').
SMALLER = {"duck": 0.87, "hero": 0.86, "tv": 0.84, "toaster": 0.80, "kettle": 0.93, "shark": 0.93}
# The other way for heads stood on the borrowed collar (--stand) whose handles or flange made them come out
# small.
SMALLER |= {"pot": 1.22, "funnel": 1.12, "cone": 0.94}


def keyed(picture: Image.Image) -> np.ndarray:
    """The sheet as RGBA numbers with its backdrop see-through. A green backdrop is taken out softly: the
    rim keeps how much it covered, and the green that leaked into it is taken back out of its colour."""
    data = np.asarray(picture.convert("RGBA")).astype(np.float32)
    if (data[..., 3] < 250).mean() > 0.2:
        return data
    corners = np.concatenate([data[:16, :16, :3].reshape(-1, 3), data[:16, -16:, :3].reshape(-1, 3),
                              data[-16:, :16, :3].reshape(-1, 3), data[-16:, -16:, :3].reshape(-1, 3)])
    backdrop = np.median(corners, axis=0)
    colour = data[..., :3]
    greenness = colour[..., 1] - np.maximum(colour[..., 0], colour[..., 2])
    full = backdrop[1] - max(backdrop[0], backdrop[2])
    if full > 20:
        cover = np.clip((0.8 * full - greenness) / (0.6 * full), 0.0, 1.0)
    else:
        cover = (np.abs(colour - backdrop).sum(axis=2) > 90).astype(np.float32)
    # What the rim's own colour was before the backdrop mixed in.
    mixed = cover[..., None]
    own = np.where(mixed > 0.05, (colour - (1.0 - mixed) * backdrop) / np.maximum(mixed, 0.05), colour)
    own = np.clip(own, 0, 255)
    lit = np.zeros(cover.shape, dtype=bool)
    if full > 20:
        # Nothing on these robots is greener than it is red: any green still showing is backdrop.
        own[..., 1] = np.minimum(own[..., 1], np.maximum(own[..., 0], own[..., 2]))
        # Light from a glowing eye that fell on the backdrop: the backdrop's own green and blue with red added.
        # It is kept as light, a faint orange haze, instead of a patch of lit-up backdrop.
        added = colour[..., 0] - backdrop[0]
        lit = ((np.abs(colour[..., 1] - backdrop[1]) < 12) & (np.abs(colour[..., 2] - backdrop[2]) < 12)
               & (added > 6) & (added < 70))
        own[lit] = (255.0, 140.0, 40.0)
        cover = np.where(lit, np.minimum(cover, added / (255.0 - backdrop[0])), cover)
    own = mend_rim(own, cover, keep=lit)
    return np.dstack([own, cover * 255.0])


def shifted(picture: np.ndarray, dy: int, dx: int) -> np.ndarray:
    """The picture moved by whole pixels, its edge repeated (not wrapped round)."""
    height, width = picture.shape[:2]
    ys = np.clip(np.arange(height) - dy, 0, height - 1)
    xs = np.clip(np.arange(width) - dx, 0, width - 1)
    return picture[ys][:, xs]


NEAR = [(dy, dx) for dy in (-1, 0, 1) for dx in (-1, 0, 1) if (dy, dx) != (0, 0)]


def mend_rim(own: np.ndarray, cover: np.ndarray, keep: np.ndarray | None, depth: int = 3) -> np.ndarray:
    """Repaints the outermost few pixels of every shape with the colour just inside them. Enlarging a sheet
    leaves a thin pale line along every edge, and the soft rim outside it is a guess at best; on a dark
    stage both show as a whitish outline. The shape itself is not changed, only the rim's colour.

    Thin things (whiskers, an aerial) have no inside to borrow from and keep their own colour."""
    inside = cover > 0.6
    for _ in range(depth):
        shrunk = inside.copy()
        for dy, dx in NEAR:
            shrunk &= shifted(inside, dy, dx)
        inside = shrunk
    known = inside.copy()
    colour = own.copy()
    # Far enough to pass the pale line and the soft rim beyond it.
    for _ in range(depth + 16):
        total = np.zeros_like(colour)
        count = np.zeros(known.shape, dtype=np.float32)
        for dy, dx in NEAR:
            near = shifted(known, dy, dx)
            total += shifted(colour, dy, dx) * near[..., None]
            count += near
        fresh = ~known & (count > 0)
        colour[fresh] = total[fresh] / count[fresh][:, None]
        known |= fresh
    mended = known & ~inside & (cover > 0)
    if keep is not None:
        mended &= ~keep
    return np.where(mended[..., None], colour, own)


def cells(picture: Image.Image, columns: int, rows: int = 3) -> list[list[Image.Image]]:
    """Every head on the sheet, as rows of see-through cut-outs. A head belongs to the cell its middle is in,
    so one that pokes over the line into its neighbour's cell still comes out whole."""
    data = keyed(picture)
    mask = data[..., 3] > 128
    height, width = mask.shape
    # Looked at in coarse blocks, which also joins steam and whiskers to their head.
    block = max(4, width // 160)
    coarse = np.zeros((height // block + 1, width // block + 1), dtype=bool)
    ys, xs = np.where(mask)
    coarse[ys // block, xs // block] = True
    islands = np.zeros(coarse.shape, dtype=np.int32)
    spans = []
    for start in zip(*np.where(coarse)):
        if islands[start]:
            continue
        number = len(spans) + 1
        islands[start] = number
        todo, seen = [start], [start]
        while todo:
            y, x = todo.pop()
            for near in ((y + 1, x), (y - 1, x), (y, x + 1), (y, x - 1),
                         (y + 1, x + 1), (y - 1, x - 1), (y + 1, x - 1), (y - 1, x + 1)):
                if (0 <= near[0] < coarse.shape[0] and 0 <= near[1] < coarse.shape[1]
                        and coarse[near] and not islands[near]):
                    islands[near] = number
                    todo.append(near)
                    seen.append(near)
        spans.append(np.array(seen))
    # Two heads, one above the other, that touch (a tall head's top under its neighbour's foot) came out as
    # one island: it is parted along its thinnest row of blocks near the line between the two cells.
    for number in range(1, len(spans) + 1):
        seen = spans[number - 1]
        top, bottom = seen[:, 0].min(), seen[:, 0].max()
        if (bottom - top + 1) * block < 1.15 * height / rows:
            continue
        line = round((top + bottom + 1) / 2 * block * rows / height) * height / rows / block
        near = [y for y in range(top + 1, bottom) if abs(y - line) < 0.15 * height / rows / block]
        if not near:
            continue
        cut = min(near, key=lambda y: (int((seen[:, 0] == y).sum()), abs(y - line)))
        lower = seen[seen[:, 0] >= cut]
        spans[number - 1] = seen[seen[:, 0] < cut]
        spans.append(lower)
        islands[lower[:, 0], lower[:, 1]] = len(spans)
    owner: dict[tuple[int, int], list[int]] = {}
    for number, seen in enumerate(spans, start=1):
        if len(seen) * block * block < width * height * 0.001:
            continue
        middle_y = (seen[:, 0].min() + seen[:, 0].max() + 1) / 2 * block
        middle_x = (seen[:, 1].min() + seen[:, 1].max() + 1) / 2 * block
        at = (min(rows - 1, int(middle_y * rows / height)), min(columns - 1, int(middle_x * columns / width)))
        owner.setdefault(at, []).append(number)
    # One block wider all round, so the soft rim just outside the solid part comes along.
    wide = np.zeros_like(islands)
    for dy in (-1, 0, 1):
        for dx in (-1, 0, 1):
            moved = np.roll(np.roll(islands, dy, axis=0), dx, axis=1)
            wide = np.where(wide == 0, moved, wide)
    labels = np.repeat(np.repeat(wide, block, axis=0), block, axis=1)[:height, :width]

    grid = []
    for r in range(rows):
        row = []
        for c in range(columns):
            mine = np.isin(labels, owner.get((r, c), []))
            solid = mine & mask
            if not solid.any():
                row.append(Image.new("RGBA", (8, 8)))
                continue
            ys, xs = np.where(mine & (data[..., 3] > 8))
            piece = data[ys.min():ys.max() + 1, xs.min():xs.max() + 1].copy()
            piece[..., 3] *= mine[ys.min():ys.max() + 1, xs.min():xs.max() + 1]
            row.append(Image.fromarray(piece.round().astype(np.uint8)))
        grid.append(row)
    return grid


def grid_of(path: Path) -> tuple[int, int]:
    size = re.search(r"_(\d)x(\d)p\d_", path.name)
    return (int(size[1]), int(size[2])) if size else (4, 3)


def collar(piece: Image.Image) -> tuple[float, float, float] | None:
    """Middle, underside and width of the collar a head stands on, in the cut-out's own pixels; None when the
    head has nothing wide at its foot to stand on."""
    solid = np.asarray(piece)[..., 3] > 128
    ys = np.where(solid.any(axis=1))[0]
    top, bottom = ys[0], ys[-1]
    tall = bottom - top + 1
    widths, middles = [], []
    for y in range(int(bottom - 0.12 * tall), int(bottom - 0.03 * tall)):
        xs = np.where(solid[y])[0]
        widths.append(xs[-1] - xs[0] + 1)
        middles.append((xs[0] + xs[-1]) / 2)
    width = float(np.median(widths))
    across = np.where(solid.any(axis=0))[0]
    if width < 0.3 * (across[-1] - across[0] + 1):
        return None
    return float(np.median(middles)), float(bottom + 1), width


def card(piece: Image.Image, name: str = "") -> tuple[Image.Image, bool]:
    found = collar(piece)
    if found is None:
        # No collar: sat by the middle of its underside, at a size that suits the others.
        box = piece.getbbox()
        found = ((box[0] + box[2]) / 2, float(box[3]), (box[2] - box[0]) * 0.55)
    middle, underside, width = found
    scale = COLLAR / width * SMALLER.get(name, 1.0)
    small = piece.resize((max(1, round(piece.width * scale)), max(1, round(piece.height * scale))), Image.LANCZOS)
    sheet = Image.new("RGBA", CARD)
    sheet.alpha_composite(small, (round(SEAT[0] - middle * scale), round(SEAT[1] - underside * scale)))
    return sheet, collar(piece) is not None


def stood(piece: Image.Image, name: str = "") -> Image.Image:
    """A thing drawn on a thin stub, with the stub cut off, stood on the borrowed collar ring."""
    solid = np.asarray(piece)[..., 3] > 128
    spans = [np.where(row)[0] for row in solid]
    widths = np.array([span[-1] - span[0] + 1 if len(span) else 0 for span in spans])
    # How wide the thing itself is: thin things on it (a sprout, a flag) do not count.
    body = float(np.percentile(widths[widths > 0], 85))
    # The stub: the run of narrow rows at the foot.
    foot = len(widths)
    while foot > 0 and widths[foot - 1] < 0.45 * body:
        foot -= 1
    piece = piece.crop((0, 0, piece.width, foot))
    span = spans[foot - 1]
    scale = STAND_WIDE / body * SMALLER.get(name, 1.0)
    small = piece.resize((max(1, round(piece.width * scale)), max(1, round(piece.height * scale))), Image.LANCZOS)
    sheet = Image.open(COLLAR_PICTURE).convert("RGBA")
    middle = (span[0] + span[-1]) / 2
    sheet.alpha_composite(small, (round(STAND_AT[0] - middle * scale), round(STAND_AT[1] - foot * scale)))
    return sheet


def lit_screen(card_picture: Image.Image) -> Image.Image:
    """The TV's grey screen made to glow in the furnace's orange (the colour the other heads' grates have, so
    the game's paint takes it for glow and turns it with the furnace), with its eyes and mouth white, and the
    screen's light spilt softly onto the casing round it."""
    data = np.asarray(card_picture).astype(np.float32)
    colour, cover = data[..., :3], data[..., 3]
    high, low = colour.max(axis=2), colour.min(axis=2)
    grey = 1.0 - np.clip(((high - low) / np.maximum(high, 1.0) - 0.2) / 0.18, 0.0, 1.0)
    grey = grey * grey * (3.0 - 2.0 * grey) * (cover > 0)
    ys, xs = np.where(grey > 0.5)
    if not len(ys):
        return card_picture
    # How far out from the middle of the screen, 0 to 1: brightest in the middle, as a tube is.
    y, x = np.mgrid[:data.shape[0], :data.shape[1]]
    out = np.hypot((x - (xs.min() + xs.max()) / 2) / ((xs.max() - xs.min()) / 2),
                   (y - (ys.min() + ys.max()) / 2) / ((ys.max() - ys.min()) / 2))
    out = np.clip(out / 1.3, 0.0, 1.0)[..., None]
    light = colour @ np.array([0.299, 0.587, 0.114], dtype=np.float32)
    plain = float(np.median(light[grey > 0.5]))
    glass = (np.array([255.0, 150.0, 70.0]) * (1.0 - out) + np.array([232.0, 96.0, 46.0]) * out)
    glass = glass * np.clip(light / plain, 0.95, 1.03)[..., None]
    face = FACE * np.clip((light - (plain + 10.0)) / 22.0, 0.0, 1.0)[..., None]
    lit = glass * (1.0 - face) + np.array([255.0, 250.0, 238.0]) * face
    data[..., :3] = np.clip(colour * (1.0 - grey[..., None]) + lit * grey[..., None], 0, 255)

    # The spill: the screen's shape blurred, tight and strong plus wide and faint, laid as light (never
    # darker) on what is round the screen. The screen itself is left as painted.
    shape = Image.fromarray((grey * 255.0).round().astype(np.uint8))
    spill = sum(share * np.asarray(shape.filter(ImageFilter.GaussianBlur(radius)), dtype=np.float32) / 255.0
                for radius, share in SPILL)
    spill = (np.clip(spill, 0.0, 1.0) * (1.0 - grey))[..., None] * (np.array([255.0, 118.0, 48.0]) / 255.0)
    data[..., :3] = 255.0 - (255.0 - data[..., :3]) * (1.0 - spill)
    return Image.fromarray(data.round().astype(np.uint8))


# For --stand: the collar ring on a card, the spot on it where the middle of a thing's foot goes, and how
# wide the thing is made (the bucket is about this wide).
COLLAR_PICTURE = Path(__file__).with_name("head_collar.png")
STAND_AT = (478, 716)
STAND_WIDE = 300

# The screen's spill: (how far it is blurred in card pixels, how strong).
SPILL = ((7, 0.55), (24, 0.5))
# How solid the white of the eyes and mouth is over the screen's orange: at 1 they outshine the screen.
FACE = 0.68

# What is done to one head's card after it is cut.
TOUCH = {"tv": lit_screen}


def main() -> None:
    arguments = sys.argv[1:]
    stand = "--stand" in arguments
    arguments = [argument for argument in arguments if argument != "--stand"]
    if not arguments or len(arguments) % 2:
        sys.exit(__doc__)
    OUT.mkdir(parents=True, exist_ok=True)
    notes = {}
    for path, names in zip(arguments[::2], arguments[1::2]):
        path = Path(path)
        columns, rows = grid_of(path)
        pieces = [piece for row in cells(Image.open(path), columns, rows) for piece in row]
        for name, piece in zip(names.split(","), pieces):
            if name == "-":
                continue
            picture, seated = (stood(piece, name), True) if stand else card(piece, name)
            if name in TOUCH:
                picture = TOUCH[name](picture)
            picture.save(OUT / f"{name}.png")
            notes[name] = {"from": path.name, "collar": "borrowed" if stand else seated}
            print(name, "ok" if seated else "NO COLLAR: placed by guess")
    listing = OUT / "cut.json"
    known = json.loads(listing.read_text(encoding="utf-8")) if listing.exists() else {}
    known.setdefault("card", {"size": CARD, "seat": SEAT, "collar": COLLAR})
    known.setdefault("heads", {}).update(notes)
    listing.write_text(json.dumps(known, ensure_ascii=False, indent=2), encoding="utf-8")


if __name__ == "__main__":
    main()
