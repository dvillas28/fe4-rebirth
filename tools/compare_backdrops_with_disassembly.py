#!/usr/bin/env python3
"""Compares the pictures behind conversations with the FE4 disassembly.

Usage: compare_backdrops_with_disassembly.py <disassembly folder>

Compares the pixels with the disassembly's own pictures. Those pictures do not
have three things, which are counted apart and compare_backdrops_with_game.py
compares: the torches of the hallway, the leaves in front of the alley, which
are those of the gate in other colors, and the black behind the fountain and the alley.
The water of the fountain takes its colors from the disassembly's own list. Exits with 1 if anything else differs.

Needs Pillow.
"""

import re
import sys
from pathlib import Path

from PIL import Image

ROOT = Path(__file__).resolve().parents[1]
SIZE = (256, 88)
PICTURES = [
    ("Fountain", "Fountain"), ("Gate", "Gate"), ("Alley", "Gate"), ("Throne", "Throne"), ("Hallway", "Hallway"),
    ("Cloister", "Cloister"),
]
HALLWAY, ALLEY, FOUNTAIN = 4, 2, 0
FLAMES = range(0x43, 0x47)
WATER_COLORS = 3
TOP = 72
# The colors that the disassembly gives to what has none.
EMPTY = {(7, 6, 4), (9, 8, 8)}


def shades(picture):
    """The colors as the console has them, because each program widens them to 8 bits in its own way."""
    return [tuple(channel >> 3 for channel in pixel) for pixel in picture.convert("RGB").getdata()]


def flame_colors(folder):
    text = (folder / "data/palettes/BackgroundPalettes.asm").read_text(encoding="utf-8").split("aDialogueBackgroundHallwayPalette")[1]
    colors = [tuple(map(int, color)) for color in re.findall(r"bgr555\(\s*(\d+),\s*(\d+),\s*(\d+)\)", text)]
    return {colors[number] for number in FLAMES}


def water_colors(folder):
    """The colors in the order in which the water takes them. In each frame it starts from the next one."""
    text = (folder / "data/palettes/BGPalettes8C.asm").read_text(encoding="utf-8").split("aFountainBackgroundPaletteAnim")[1]
    colors = re.findall(r"bgr555\(\s*(\d+),\s*(\d+),\s*(\d+)\)", text)[:32]
    return [tuple(map(int, color)) for color in colors]


def main():
    if len(sys.argv) != 2:
        sys.exit(__doc__)
    folder = Path(sys.argv[1])
    flames, water = flame_colors(folder), water_colors(folder)
    compared = different = apart = moved = 0
    for number, (name, front) in enumerate(PICTURES):
        expected = Image.open(folder / f"gfx/scenes/dialogue/{name}.png").convert("RGBA")
        leaves = Image.open(folder / f"gfx/scenes/dialogue/{front}Foreground.png").convert("RGBA")
        leaves = leaves.crop((0, TOP, SIZE[0], TOP + SIZE[1]))
        expected.alpha_composite(leaves)
        in_front = [alpha > 0 for alpha in leaves.getchannel("A").getdata()]
        actual = Image.open(ROOT / f"extracted/backdrops/{number}.png")
        if expected.size != SIZE or actual.width != SIZE[0] or actual.height % SIZE[1]:
            sys.exit(f"{name}: the picture has another size.")
        if number == FOUNTAIN and actual.height != WATER_COLORS * SIZE[1]:
            sys.exit(f"{name}: the water should have {WATER_COLORS} frames.")
        for top in range(0, actual.height, SIZE[1]):
            turn = top // SIZE[1]
            now = {water[i]: water[i + turn] for i in range(WATER_COLORS)} if number == FOUNTAIN else {}
            frame = actual.crop((0, top, SIZE[0], top + SIZE[1]))
            if frame.convert("RGBA").getextrema()[3] != (255, 255):
                sys.exit(f"{name}: some pixels have no color.")
            for one, other, is_leaf in zip(shades(frame), shades(expected), in_front):
                compared += 1
                moved += other in now
                other = now.get(other, other)
                if one != other:
                    if (number == HALLWAY and other in flames) or (number == ALLEY and (is_leaf or one == (0, 0, 0) and other in EMPTY)) or (
                            number == FOUNTAIN and one == (0, 0, 0) and other in EMPTY):
                        apart += 1
                    else:
                        different += 1
    print(f"{len(PICTURES)} pictures, {compared} pixels, {different} differences, "
          f"{moved} pixels of water, and {apart} pixels that the disassembly does not have.")
    sys.exit(1 if different else 0)


if __name__ == "__main__":
    main()
