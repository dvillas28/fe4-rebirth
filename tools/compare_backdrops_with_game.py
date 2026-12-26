#!/usr/bin/env python3
"""Compares the pictures behind conversations with the original game in Mesen.

The first conversation of the prologue is shown in front of each one. Every
pixel that the two faces and the windows leave free has to match, in 30 frames in a
row, and those of the hallway have to show all its torches, each for as long as
extracted. The water of the fountain moves in the original and not here, so its
pixels are only counted.

Needs Pillow and Mesen. See README.md.
"""

import json
import sys
import tempfile
from itertools import accumulate, groupby
from pathlib import Path

from PIL import Image

from mesen import emulator

WIDTH, HEIGHT, TOP = 256, 88, 72
# The two faces, and the corners of the windows that point to them.
COVERED = [(32, 24, 80, 88), (160, 24, 208, 88), (80, 0, 96, 8), (144, 80, 160, 88)]
FOUNTAIN = 0
FOLDER = emulator.ROOT / "extracted/backdrops"


def free_pixels(picture, start):
    pixels = picture.convert("RGB").crop((0, start, WIDTH, start + HEIGHT)).load()
    return [
        tuple(channel >> 3 for channel in pixels[x, y])
        for y in range(HEIGHT) for x in range(WIDTH)
        if not any(left <= x < right and top <= y < bottom for left, top, right, bottom in COVERED)
    ]


def main():
    rom = emulator.find_japanese_rom()
    pictures = json.loads((FOLDER / "backdrops.json").read_text(encoding="utf-8"))["pictures"]
    compared = 0
    for number, picture in enumerate(pictures):
        sheet = Image.open(FOLDER / f"{number}.png")
        frames = [free_pixels(sheet, frame * HEIGHT) for frame in range(picture["frames"])]
        with tempfile.TemporaryDirectory() as folder:
            folder = Path(folder)
            (folder / "backdrop").write_text(str(number))
            emulator.run("capture_backdrops.lua", folder, rom)
            shown, water = [], set()
            for path in sorted(folder.glob("*.png")):
                screen = free_pixels(Image.open(path), TOP)
                if number == FOUNTAIN:
                    water |= {place for place, (one, other) in enumerate(zip(screen, frames[0])) if one != other}
                    continue
                if screen not in frames:
                    least = min(sum(a != b for a, b in zip(screen, frame)) for frame in frames)
                    sys.exit(f"{path.name}: no frame of backdrop {number} matches. The nearest differs in {least} pixels.")
                shown.append(frames.index(screen))
                compared += len(screen)
        if number == FOUNTAIN:
            print(f"Backdrop {number}: {len(water)} of {len(frames[0])} pixels are water that moves, which is not extracted.")
            continue
        runs = [(frame, len(list(run))) for frame, run in groupby(shown)]
        if picture["frames"] > 1:
            # When the original is busy, a change reaches the screen one tick late, and the next one is on time again.
            changes = list(accumulate(length for _, length in runs))[:-1]
            late = [change - turn * picture["ticksPerFrame"] for turn, change in enumerate(changes)]
            if {frame for frame, _ in runs} != set(range(picture["frames"])) or max(late) - min(late) > 1 or any(
                    later != (earlier + 1) % picture["frames"] for (earlier, _), (later, _) in zip(runs, runs[1:])):
                sys.exit(f"Backdrop {number} moves in another way: {runs}.")
        print(f"Backdrop {number}: {len(shown)} screens match.")
    print(f"{len(pictures) - 1} backdrops, {compared} pixels. No differences.")


if __name__ == "__main__":
    main()
