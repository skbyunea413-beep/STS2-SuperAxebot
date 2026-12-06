"""Makes the sound of the character-select screen's show out of two recordings.

    python art/tools/make_select_sounds.py            # writes SuperAxebot/audio/select/pick.wav and prints its level
    python art/tools/make_select_sounds.py --look      # also draws its spectrum to art/render/select/ (needs ffmpeg)

    pick    what is mixed into the game's own Axebot sound when the character is picked: a heavy impact, then
            machinery working through the impact's tail and locking shut.

The recordings, both Creative Commons 0 and both kept as their preview files under art/src/:

    impact      "Sound Design Elements Impact SFX PS 046" by AudioPapkin
                https://freesound.org/people/AudioPapkin/sounds/812712/
    machinery   "Transformer 12.wav" by JarredGibb
                https://freesound.org/people/JarredGibb/sounds/218270/

The impact is used nearly as it is, its long rumble cut short; the machinery is slowed, and so lowered,
weighted and roughened; the lock at the end is the impact again, sped up and cut to a knock. Needs ffmpeg to
read them.

The show that plays it is SuperAxebotCode/Select/View/SelectShow.cs: BlastAt there is LEAD here, and LockAt is
the "locks at" this prints. The robots knocking each other to pieces afterwards make no sound at all.
"""

import argparse
import subprocess
import wave
from pathlib import Path

import numpy as np

REPO = Path(__file__).resolve().parents[2]
OUT = REPO / "SuperAxebot" / "audio" / "select"
LOOK = REPO / "art" / "render" / "select"
IMPACT = REPO / "art" / "src" / "freesound_812712" / "impact_ps046_hq.mp3"
MACHINE = REPO / "art" / "src" / "freesound_218270" / "transformer12_hq.mp3"
RATE = 44100
# How far into pick.wav the impact lands.
LEAD = 0.1
# How long after the impact the machinery starts.
AFTER = 0.12
# The machinery is played this much slower than it was recorded, which also lowers it (about three semitones).
SLOW = 0.84

random = np.random.default_rng(20261204)


def seconds(count: int) -> np.ndarray:
    return np.arange(count) / RATE


def recording(path: Path) -> np.ndarray:
    """A sound file as two channels of numbers, its loudest moment at 1."""
    raw = subprocess.run(["ffmpeg", "-loglevel", "error", "-i", str(path), "-f", "f32le", "-ac", "2", "-ar", str(RATE), "-"],
                         check=True, capture_output=True).stdout
    sides = np.frombuffer(raw, "<f4").reshape(-1, 2).astype(float)
    return sides / np.abs(sides).max()


def loud_span(sides: np.ndarray, share: float) -> tuple[int, int]:
    """The first and last moments at which it is at least this share of its loudest."""
    loud = np.nonzero(np.abs(sides).max(axis=1) > share)[0]
    return int(loud[0]), int(loud[-1])


def slowed(sides: np.ndarray, speed: float) -> np.ndarray:
    """Played slower (or, above 1, faster), and so lower (or higher), like a tape."""
    at = np.arange(int(len(sides) / speed)) * speed
    return np.stack([np.interp(at, np.arange(len(sides)), sides[:, side]) for side in (0, 1)], axis=1)


def band(sound: np.ndarray, low: float, high: float) -> np.ndarray:
    """Only what lies between two pitches, with soft edges."""
    spectrum = np.fft.rfft(sound)
    pitch = np.fft.rfftfreq(len(sound), 1 / RATE)
    keep = np.clip((pitch - low * 0.8) / (low * 0.2 + 1e-9), 0, 1) * np.clip((high * 1.25 - pitch) / (high * 0.25), 0, 1)
    return np.fft.irfft(spectrum * keep, len(sound))


def driven(sound: np.ndarray, push: float) -> np.ndarray:
    """Pushed into itself: louder, rounder, dirtier."""
    return np.tanh(sound * push) / np.tanh(push)


def room(sound: np.ndarray, length: float, low: float, high: float) -> np.ndarray:
    """What a big iron hall gives back."""
    count = int(length * RATE)
    echo = band(random.standard_normal(count), low, high) * np.exp(-seconds(count) / (length / 4))
    echo[: int(0.012 * RATE)] = 0
    size = len(sound) + len(echo)
    back = np.fft.irfft(np.fft.rfft(sound, size) * np.fft.rfft(echo, size), size)[: len(sound)]
    return back / (np.abs(back).max() + 1e-9) * np.abs(sound).max()


def lay(mix: np.ndarray, sides: np.ndarray, at: float, level: float) -> None:
    start = int(at * RATE)
    sides = sides[: len(mix) - start]
    mix[start: start + len(sides)] += sides * level


def impact() -> tuple[np.ndarray, float]:
    """The impact, its rumble cut short so the machinery is heard; and how far into it the blow is."""
    sides = recording(IMPACT)
    blow, _ = loud_span(sides, 0.1)
    since = np.maximum(seconds(len(sides)) - blow / RATE - 0.45, 0)
    sides = sides * np.exp(-since / 0.55)[:, None]
    return sides[: blow + int(2.6 * RATE)], blow / RATE


def machinery() -> np.ndarray:
    """The machinery made heavy."""
    sides = recording(MACHINE)
    # It stops dead a little before the file ends: keep it up to there.
    _, last = loud_span(sides, 0.1)
    sides = slowed(sides[: last + int(0.02 * RATE)], SLOW)
    sides[-int(0.012 * RATE):] *= np.linspace(1, 0, int(0.012 * RATE))[:, None]
    for side in (0, 1):
        one = sides[:, side]
        # More weight below, then pushed into itself.
        one = band(one, 38, 16000) + 0.5 * band(one, 38, 260)
        sides[:, side] = driven(one / np.abs(one).max(), 2.2)
    return sides


def latch() -> np.ndarray:
    """The lock going home: the impact again, small and quick."""
    sides = recording(IMPACT)
    blow, _ = loud_span(sides, 0.1)
    sides = slowed(sides[blow - int(0.012 * RATE): blow + int(0.9 * RATE)], 1.7)
    sides = sides * np.exp(-seconds(len(sides)) / 0.1)[:, None]
    sides[: int(0.004 * RATE)] *= np.linspace(0, 1, int(0.004 * RATE))[:, None]
    for side in (0, 1):
        sides[:, side] = band(sides[:, side], 70, 16000)
    return sides / np.abs(sides).max()


def pick() -> tuple[np.ndarray, float]:
    hit, blow = impact()
    works = machinery()
    starts = LEAD + AFTER
    locks = starts + len(works) / RATE
    mix = np.zeros((int((locks + 1.4) * RATE), 2))

    # What runs after the impact: held down under it, coming up as it clears; then the lock.
    run = np.zeros_like(mix)
    under = 0.25 + 0.75 * np.clip(seconds(len(works)) / 0.35, 0, 1) ** 1.5
    lay(run, works * under[:, None], starts, 0.42)
    lay(run, latch(), locks, 0.7)
    # The hall it happens in: each side hears its own. (The impact brings its own.)
    for side in (0, 1):
        run[:, side] += 0.22 * room(run[:, side], 1.4, 150, 4200)

    lay(mix, hit, LEAD - blow, 1.0)
    mix += run
    mix = driven(mix / np.abs(mix).max(), 1.5)
    count = int(0.35 * RATE)
    mix[-count:] *= np.linspace(1, 0, count)[:, None]
    mix[: int(0.002 * RATE)] *= np.linspace(0, 1, int(0.002 * RATE))[:, None]
    return mix / np.abs(mix).max() * 0.94, locks


def main() -> None:
    parser = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    parser.add_argument("--look", action="store_true", help="also draw the sound's spectrum (needs ffmpeg)")
    arguments = parser.parse_args()
    OUT.mkdir(parents=True, exist_ok=True)
    sound, locks = pick()
    with wave.open(str(OUT / "pick.wav"), "wb") as file:
        file.setnchannels(2)
        file.setsampwidth(2)
        file.setframerate(RATE)
        file.writeframes((np.clip(sound, -1, 1) * 32767).astype("<i2").tobytes())
    loud = 20 * np.log10(np.sqrt((sound ** 2).mean()) + 1e-9)
    peak = 20 * np.log10(np.abs(sound).max())
    print(f"pick    {len(sound) / RATE:.2f} s   peak {peak:6.1f} dB   overall {loud:6.1f} dB   "
          f"loudest at {np.abs(sound).max(axis=1).argmax() / RATE:.3f} s   locks at {locks:.3f} s")
    if arguments.look:
        LOOK.mkdir(parents=True, exist_ok=True)
        subprocess.run(["ffmpeg", "-y", "-loglevel", "error", "-i", str(OUT / "pick.wav"), "-lavfi",
                        "showspectrumpic=s=900x360:legend=1:fscale=log:drange=70", str(LOOK / "sound_pick.png")], check=True)


if __name__ == "__main__":
    main()
