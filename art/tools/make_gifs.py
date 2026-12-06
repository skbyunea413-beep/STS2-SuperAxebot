"""Cuts the films of art/render/steam/raw (and a few others) into short loops for the mod's Steam Workshop
page: for each entry of CLIPS one GIF (640 wide, 25 a second) and the same stretch as an MP4 (full size, for
a trailer), in art/render/steam/. Needs ffmpeg.

    pwsh tools/workshop_preview/run.ps1 move golden_hammer_strike -Backdrop forge   # the films, one by one
    python art/tools/make_gifs.py                  # every clip
    python art/tools/make_gifs.py golden_hammer    # one of them
    python art/tools/make_gifs.py sheet golden_hammer_strike 0 8   # a sheet of stills of a raw film, to find
                                                                   # where a clip starts and ends (from, seconds)
"""

import subprocess
import sys
from pathlib import Path

REPO = Path(__file__).resolve().parents[2]
RAW = REPO / "art" / "render" / "steam" / "raw"
OUT = REPO / "art" / "render" / "steam"

# name: (film, from, seconds, frames a second in the GIF[, the part of the picture to keep, as ffmpeg's crop
# takes it: wide:tall:left:top]). Films are in art/render/steam/raw unless a path from the repository is
# given. Long clips get fewer frames a second, to keep the GIF to a few megabytes.
CLIPS: dict[str, tuple] = {
    # The workshop screen (run.ps1's scripted visit, filmed): arms taken off and put on, then heads and paint.
    "arm_swap": ("workshop", 2.7, 7.8, 20, "815:590:0:100"),  # the Axebot and what its arms are; not the list
    "head_and_paint": ("workshop", 17.3, 9.2, 20),
    "golden_hammer": ("golden_hammer_strike", 1.05, 3.5, 25),
    "megaton": ("megaton_strike", 1.1, 2.3, 25),
    "drill": ("drill_break", 1.1, 3.8, 25),
    "truck_rush": ("truck_rush", 1.1, 3.5, 25),
    "sacrifice_cannon": ("sacrifice_cannon", 5.2, 2.9, 25),
    "rocket_punch": ("rocket_punch", 9.1, 2.7, 25),  # the repainted take: the paint shop shows
    "weapon_get": ("art/render/weapon_get/WaterfallGiant.mp4", 1.2, 8.8, 20),
    "new_arm": ("art/render/part_draw/rare.mp4", 0.5, 8.7, 20),
    "super_gems": ("alloy_awakening", 0.9, 3.6, 25),
    "black_hole_form": ("black_hole", 0.85, 5.6, 20),
    "beam": ("grand_eruption", 0.9, 2.9, 25),
    "laser": ("gamma_ray", 2.5, 3.6, 25),
    "black_hole_strike": ("black_hole_strike", 8.1, 2.8, 25),
    "buddy_recycle": ("buddy_gulp", 1.05, 3.3, 25),  # 부품 재활용: the companion sucked into the furnace
    "buddy_dismantle": ("buddy_barrage", 1.05, 2.95, 25),  # 동료 분해: the companion taken apart and thrown
    "synchro_finish": ("synchro_finish", 1.0, 6.85, 20),  # 싱크로 킥's finishing blow, with its close-ups
}


def source(film: str) -> Path:
    return REPO / film if "/" in film else RAW / f"{film}.mp4"


def run(*arguments: str) -> None:
    subprocess.run(["ffmpeg", "-y", "-v", "error", *arguments], check=True)


def cut(name: str) -> None:
    film, start, seconds, rate, *part = CLIPS[name]
    crop = f"crop={part[0]}," if part else ""
    OUT.mkdir(parents=True, exist_ok=True)
    clip = OUT / f"{name}.mp4"
    run("-ss", f"{start}", "-t", f"{seconds}", "-i", str(source(film)), "-an", *(["-vf", crop.rstrip(",")] if crop else []),
        "-c:v", "libx264", "-pix_fmt", "yuv420p", "-crf", "17", str(clip))
    gif = OUT / f"{name}.gif"
    # One palette for the whole clip, picked from what moves; an even dither, so that flat paint stays flat.
    look = f"fps={rate},scale=640:-1:flags=lanczos,split[a][b];[a]palettegen=max_colors=200:stats_mode=diff[p];[b][p]paletteuse=dither=bayer:bayer_scale=4:diff_mode=rectangle"
    run("-i", str(clip), "-filter_complex", look, str(gif))
    print(f"{name}: {seconds:.1f}s  gif {gif.stat().st_size / 1e6:.1f} MB  mp4 {clip.stat().st_size / 1e6:.1f} MB")


def sheet(film: str, start: float, seconds: float) -> None:
    """Twenty stills of a stretch of a film, each with its time, in one picture."""
    target = OUT / "sheets" / f"{Path(film).stem}_{start:g}.png"
    target.parent.mkdir(parents=True, exist_ok=True)
    step = seconds / 20
    run("-ss", f"{start}", "-t", f"{seconds}", "-i", str(source(film)), "-vf", f"fps=1/{step},scale=480:-1,tile=5x4", "-frames:v", "1", str(target))
    # Each still's time is written on it (ffmpeg's own text filter does not run on this machine).
    from PIL import Image, ImageDraw

    picture = Image.open(target).convert("RGB")
    draw = ImageDraw.Draw(picture)
    wide, tall = picture.width // 5, picture.height // 4
    for i in range(20):
        at = (i % 5 * wide + 6, i // 5 * tall + 4)
        draw.rectangle((at[0] - 4, at[1] - 2, at[0] + 58, at[1] + 16), fill=(0, 0, 0))
        draw.text(at, f"{start + (i + 0.5) * step:.2f}", fill=(255, 255, 255))
    picture.save(target)
    print(target)


def main() -> None:
    if len(sys.argv) > 1 and sys.argv[1] == "sheet":
        sheet(sys.argv[2], float(sys.argv[3]), float(sys.argv[4]))
        return

    for name in sys.argv[1:] or CLIPS:
        cut(name)


if __name__ == "__main__":
    main()
