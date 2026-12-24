#!/usr/bin/env python3
"""Compares the extracted prologue map with the original game, running in Mesen.

Usage: compare_map_with_game.py [Japanese ROM]

Starts a new game without a window, takes the camera over the whole map and
compares every picture, pixel by pixel, with the same part of the map put
together from extracted/maps/prologue. It takes about a minute. The only
difference allowed is the banner of a castle, which the game changes for each
owner. Exits with 1 if anything else differs, or if part of the map was not seen.

Needs Mesen 2.1.1, Pillow and the extracted data. See README.md.
"""

import json
import sys
import tempfile
from pathlib import Path

try:
    from PIL import Image, ImageChops
except ImportError:
    sys.exit("Pillow is missing. Install it, for example with 'apt install python3-pil'.")

from check_map_view import ROOT, TILE, draw_map
from mesen import emulator

# The game darkens a border of the screen, which leaves this part with the map.
VIEW = (8, 0, 248, 216)
# So it never shows the outermost pixels of the map.
BORDER = 8
# Where the banner is, in tiles from the castle's own place.
BANNER = (1, 2)
# Only the map, without the units, the cursor and the windows.
MAP_ONLY = ("--snes.hideSprites=true", "--snes.hideBgLayer2=true", "--snes.hideBgLayer3=true")


def read_banners():
    """The tiles with the banner of a castle."""
    chapter = json.loads((ROOT / "extracted/chapters/prologue.json").read_text(encoding="utf-8"))
    return {(place["x"] + BANNER[0], place["y"] + BANNER[1]) for place in chapter["locations"] if place["kind"] == "castle"}


def differences(one, other):
    """A picture that is white where the two differ."""
    red, green, blue = ImageChops.difference(one, other).split()
    return ImageChops.lighter(ImageChops.lighter(red, green), blue).point(lambda value: 255 if value else 0)


def count(mask):
    return mask.histogram()[255]


def compare(folder, maps, banners):
    """Prints what differs, and returns how many failures there are."""
    width, height = maps[0].size
    seen = Image.new("L", (width, height))
    allowed = Image.new("L", (width, height), 255)
    for x, y in banners:
        allowed.paste(0, (x * TILE, y * TILE, (x + 1) * TILE, (y + 1) * TILE))

    failures = with_banner = 0
    cycle = []
    pictures = [line.split() for line in (folder / "pictures.txt").read_text().splitlines()]
    for name, left, top, kind in pictures:
        actual = Image.open(folder / name).convert("RGB").crop(VIEW)
        x, y = int(left) + VIEW[0], int(top) + VIEW[1]
        box = (x, y, x + actual.width, y + actual.height)
        seen.paste(255, box)
        # Any frame of the animation will do, but all the tiles must show the same one.
        masks = [differences(picture.crop(box), actual) for picture in maps]
        others = [count(ImageChops.multiply(mask, allowed.crop(box))) for mask in masks]
        best = min(range(len(maps)), key=lambda frame: (others[frame], count(masks[frame])))
        if others[best]:
            failures += 1
            print(f"{name}, from pixel {x}, {y}: {others[best]} pixels differ")
        elif count(masks[best]):
            with_banner += 1
        if kind == "cycle":
            cycle.append([frame for frame, different in enumerate(others) if different == 0])

    # Eight ticks apart, so each picture must show the frame after the last one's.
    steps = len(maps) + 1
    if len(cycle) != steps or any(len(frames) != 1 for frames in cycle):
        failures += 1
        print("The last stop does not show one frame of the animation in each picture.")
    elif any(after != [(before[0] + 1) % len(maps)] for before, after in zip(cycle, cycle[1:])):
        failures += 1
        print(f"The animation goes in another order: {[frame for frames in cycle for frame in frames]}")

    inside = seen.crop((BORDER, 0, width - BORDER, height - BORDER))
    unseen = inside.width * inside.height - count(inside)
    if unseen:
        failures += 1
        print(f"{unseen} pixels of the map were not seen.")
    print(
        f"{len(pictures)} pictures compared, {len(maps)} animation frames, "
        f"{with_banner} pictures with another banner on a castle, {failures} failures."
    )
    return failures


def main():
    if len(sys.argv) > 2 or sys.argv[1:] in (["-h"], ["--help"]):
        sys.exit(__doc__)
    data = ROOT / "extracted/maps/prologue"
    if not (data / "map.json").exists() or not (ROOT / "extracted/chapters/prologue.json").exists():
        sys.exit("There is no extracted data. Run the extractor, as README.md says.")
    emulator.find_mesen()
    rom = emulator.find_japanese_rom(Path(sys.argv[1]) if len(sys.argv) == 2 else None)
    with tempfile.TemporaryDirectory(prefix="fe4-map-") as folder:
        emulator.run("capture_map.lua", Path(folder), rom, MAP_ONLY)
        sys.exit(1 if compare(Path(folder), draw_map(data), read_banners()) else 0)


if __name__ == "__main__":
    main()
