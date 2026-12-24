#!/usr/bin/env python3
"""Compares the extracted prologue map with the original game, running in Mesen.

Usage: compare_map_with_game.py [Japanese ROM]

Starts a new game without a window, takes the camera over the whole map and
compares every picture, pixel by pixel, with the same part of the map put
together from extracted/maps/prologue. Each part is seen with every frame of
the animation. It takes a minute or two. The banners of the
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
    stops = {}
    pictures = [line.split() for line in (folder / "pictures.txt").read_text().splitlines()]
    for name, stop, left, top, time in pictures:
        stops.setdefault(int(stop), []).append((name, int(left), int(top), int(time)))
    for stop in stops.values():
        name, left, top, _ = stop[0]
        x, y = left + VIEW[0], top + VIEW[1]
        box = (x, y, x + VIEW[2] - VIEW[0], y + VIEW[3] - VIEW[1])
        place = f"From pixel {x}, {y}"
        times = [time for *_, time in stop]
        if len(stop) != len(maps) + 1 or any(shot[1:3] != (left, top) for shot in stop):
            failures += 1
            print(f"{place}: the pictures do not follow a whole cycle of the animation from the same place.")
            continue
        seen.paste(255, box)
        expected = [picture.crop(box) for picture in maps]
        actual = [Image.open(folder / shot[0]).convert("RGB").crop(VIEW) for shot in stop]
        # Taken once for each change of the animation, so whatever the first one shows, the rest go in order.
        counts = min(
            ([different_pixels(expected[(first + i) % len(maps)], picture) for i, picture in enumerate(actual)] for first in range(len(maps))),
            key=sum,
        )
        wrong = [(shot[0], different) for shot, different in zip(stop, counts) if different]
        if wrong:
            failures += 1
            print(f"{place}: {len(wrong)} of {len(stop)} pictures differ, {wrong[0][0]} in {wrong[0][1]} pixels")
        if any(after - before != ticks for before, after in zip(times, times[1:])):
            failures += 1
            print(f"{place}: each frame of the animation lasts {(times[-1] - times[0]) / len(maps):g} ticks in the game, not {ticks}.")

    inside = seen.crop((BORDER, 0, width - BORDER, height - BORDER))
    unseen = inside.histogram()[0]
    if unseen:
        failures += 1
        print(f"{unseen} pixels of the map were not seen.")
    print(f"{len(pictures)} pictures compared, from {len(stops)} places and with {len(maps)} animation frames, {failures} failures.")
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
