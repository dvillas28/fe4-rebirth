#!/usr/bin/env python3
"""Compares the extracted prologue map with the original game, running in Mesen.

Usage: compare_map_with_game.py [Japanese ROM]

Starts a new game without a window, takes the camera over the whole map and
compares every picture, pixel by pixel, with the same part of the map put
together from extracted/maps/prologue. It takes half a minute. The banners of the
castles are the only change to the extracted map: the game puts those of each
owner. Exits with 1 if anything differs, or if part of the map was not seen.

Needs Mesen 2.1.1, Pillow and the extracted data. See README.md.
"""

import json
import struct
import sys
import tempfile
from pathlib import Path

try:
    from PIL import Image
except ImportError:
    sys.exit("Pillow is missing. Install it, for example with 'apt install python3-pil'.")

from check_map_view import ROOT, different_pixels, draw_map
from mesen import emulator

# The game darkens a border of the screen, which leaves this part with the map.
VIEW = (8, 0, 248, 216)
# So it never shows the outermost pixels of the map.
BORDER = 8
# Where the banner is, in tiles from the castle's own place.
BANNER = (1, 2)
# The game's table: for each look of a castle, the tiles of the banners of these sides.
BANNER_TABLE = 0x07F00F
BANNER_LOOKS = 3
SIDES = ("own", "enemy", "allied", "neutral")
# Only the map, without the units, the cursor and the windows.
MAP_ONLY = ("--snes.hideSprites=true", "--snes.hideBgLayer2=true", "--snes.hideBgLayer3=true")


def owners_banners(rom, tiles):
    """The tile that each castle must have for its first owner. The extracted map has the player's everywhere."""
    size = len(SIDES)
    table = struct.unpack_from(f"<{BANNER_LOOKS * size}H", rom, BANNER_TABLE)
    looks = {table[start]: table[start : start + size] for start in range(0, len(table), size)}
    chapter = json.loads((ROOT / "extracted/chapters/prologue.json").read_text(encoding="utf-8"))
    sides = {army["homeCastle"]: side for army, side in zip(chapter["armies"], chapter["armies"][0]["relations"]) if "homeCastle" in army}
    banners = {}
    for place in chapter["locations"]:
        if place["kind"] != "castle":
            continue
        x, y = place["x"] + BANNER[0], place["y"] + BANNER[1]
        if tiles[y][x] not in looks:
            sys.exit(f"The castle at {place['x']}, {place['y']} has tile {tiles[y][x]} at {x}, {y}, which is not a banner of the player.")
        banners[x, y] = looks[tiles[y][x]][SIDES.index(sides[place["id"]])]
    return banners


def compare(folder, maps, ticks):
    """Prints what differs, and returns how many failures there are."""
    width, height = maps[0].size
    seen = Image.new("L", (width, height))
    failures = 0
    cycle = []
    times = []
    pictures = [line.split() for line in (folder / "pictures.txt").read_text().splitlines()]
    for name, left, top, time, kind in pictures:
        actual = Image.open(folder / name).convert("RGB").crop(VIEW)
        x, y = int(left) + VIEW[0], int(top) + VIEW[1]
        box = (x, y, x + actual.width, y + actual.height)
        seen.paste(255, box)
        # Any frame of the animation will do, but all the tiles must show the same one.
        counts = [different_pixels(picture.crop(box), actual) for picture in maps]
        if min(counts):
            failures += 1
            print(f"{name}, from pixel {x}, {y}: {min(counts)} pixels differ")
        if kind == "cycle":
            cycle.append([frame for frame, different in enumerate(counts) if different == 0])
            times.append(int(time))

    # Taken once for each change, so each picture must show the frame after the last one's.
    steps = len(maps) + 1
    if len(cycle) != steps or any(len(frames) != 1 for frames in cycle):
        failures += 1
        print("The last stop does not show one frame of the animation in each picture.")
    elif any(after != [(before[0] + 1) % len(maps)] for before, after in zip(cycle, cycle[1:])):
        failures += 1
        print(f"The animation goes in another order: {[frame for frames in cycle for frame in frames]}")
    elif any(after - before != ticks for before, after in zip(times, times[1:])):
        failures += 1
        print(f"Each frame of the animation lasts {(times[-1] - times[0]) / len(maps):g} ticks in the game, not {ticks}.")

    inside = seen.crop((BORDER, 0, width - BORDER, height - BORDER))
    unseen = inside.histogram()[0]
    if unseen:
        failures += 1
        print(f"{unseen} pixels of the map were not seen.")
    print(f"{len(pictures)} pictures compared, {len(maps)} animation frames, {failures} failures.")
    return failures


def main():
    if len(sys.argv) > 2 or sys.argv[1:] in (["-h"], ["--help"]):
        sys.exit(__doc__)
    data = ROOT / "extracted/maps/prologue"
    if not (data / "map.json").exists() or not (ROOT / "extracted/chapters/prologue.json").exists():
        sys.exit("There is no extracted data. Run the extractor, as README.md says.")
    emulator.find_mesen()
    rom = emulator.find_japanese_rom(Path(sys.argv[1]) if len(sys.argv) == 2 else None)
    extracted = json.loads((data / "map.json").read_text(encoding="utf-8"))
    maps = draw_map(data, owners_banners(rom, extracted["tiles"]))
    with tempfile.TemporaryDirectory(prefix="fe4-map-") as folder:
        emulator.run("capture_map.lua", Path(folder), rom, MAP_ONLY)
        sys.exit(1 if compare(Path(folder), maps, extracted["animation"]["ticksPerFrame"]) else 0)


if __name__ == "__main__":
    main()
