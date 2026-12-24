#!/usr/bin/env python3
"""Compares the extracted prologue map with the FE4 disassembly.

Usage: compare_maps_with_disassembly.py <disassembly folder> [extracted folder]
       compare_maps_with_disassembly.py --render <picture> [extracted folder]

The first form compares every position of the map, the terrain of every tile and
every pixel of its tiles, in every frame. It builds them from the disassembly's own files, not from the
ROM, and shares nothing with the extractor on purpose. Exits with 1 if anything
differs. The second one draws the whole map from the extracted files.

Needs Pillow.
"""

import csv
import json
import re
import struct
import sys
from pathlib import Path

try:
    from PIL import Image
except ImportError:
    sys.exit("Pillow is missing. Install it, for example with 'apt install python3-pil'.")

TILE = 16
PER_ROW = 32
FRAMES = 32
TRANSPARENT = (0, 0, 0, 0)


def piece_sheet(path):
    """The 8x8 pieces of a picture that has 16 to a row, as lists of color numbers."""
    sheet = Image.open(path)
    assert sheet.mode == "P" and sheet.width == 128, f"{path} is not a sheet of pieces"
    return [
        list(sheet.crop((x, y, x + 8, y + 8)).getdata())
        for y in range(0, sheet.height, 8)
        for x in range(0, sheet.width, 8)
    ]


def read_palettes(path, label):
    text = path.read_text(encoding="utf-8").split(label, 1)[1]
    colors = []
    for red, green, blue in re.findall(r"bgr555\(\s*(\d+),\s*(\d+),\s*(\d+)\)", text)[:7 * 16]:
        channels = [int(value) for value in (red, green, blue)]
        colors.append(tuple(value * 8 + value // 4 for value in channels) + (255,))
    # The map does not load the first palette.
    return [None] + [colors[start:start + 16] for start in range(0, len(colors), 16)]


def read_tiles(folder):
    """Four (piece, palette, flipped sideways, flipped upside down) for each tile."""
    entries = []
    with open(folder / "gfx/maps/acChapterMapPrologueTileEntries.csv", encoding="utf-8") as file:
        for cell in re.findall(r"\b([0-9A-Fa-f]{1,3}):([0-7])([phv]*)", file.read()):
            entries.append((int(cell[0], 16), int(cell[1]), "h" in cell[2], "v" in cell[2]))
    shared = (folder / "gfx/map/BaseMapTileEntries.bin").read_bytes()
    for (value,) in struct.iter_unpack("<H", shared):
        entries.append((value % 1024, value // 1024 % 8, bool(value & 0x4000), bool(value & 0x8000)))
    assert len(entries) == 1024 * 4, f"{len(entries)} pieces of tiles instead of 4096"
    return [entries[start:start + 4] for start in range(0, len(entries), 4)]


def read_terrains(folder):
    """The terrain of each tile. The disassembly names the known ones and leaves the rest as numbers."""
    text = (folder / "include/Terrain.h").read_text(encoding="utf-8")
    numbers = {name: int(value, 16) for name, value in re.findall(r"^\s*(Terrain\w+)\s*=\s*\$(\w+)", text, re.M)}
    with open(folder / "gfx/maps/acChapterMapPrologueTerrain.csv", encoding="utf-8") as file:
        rows = list(csv.reader(file))[1:]
    assert [int(tile) for tile, _ in rows] == list(range(1024)), "the terrains are not those of tiles 0 to 1023"
    return [int(value[1:], 16) if value.startswith("$") else numbers[value] for _, value in rows]


def draw(tile, pieces, palettes):
    pixels = [TRANSPARENT] * (TILE * TILE)
    corners = [(0, 0), (0, 8), (8, 0), (8, 8)]
    for (left, top), (piece, palette, sideways, upside_down) in zip(corners, tile):
        if palettes[palette] is None:
            continue
        for index, color in enumerate(pieces[piece]):
            y, x = divmod(index, 8)
            x, y = 7 - x if sideways else x, 7 - y if upside_down else y
            pixels[(top + y) * TILE + left + x] = palettes[palette][color] if color else TRANSPARENT
    return pixels


def cut(picture, column, row):
    left, top = column * TILE, row * TILE
    return list(picture.crop((left, top, left + TILE, top + TILE)).getdata())


def compare(source, extracted):
    count, mismatches = 0, []

    def check(where, actual, expected):
        nonlocal count
        count += 1
        if actual != expected:
            mismatches.append(f"{where}: extracted {actual!r}, expected {expected!r}")

    def check_picture(where, actual, expected):
        nonlocal count
        count += len(expected)
        different = sum(one != other for one, other in zip(actual, expected, strict=True))
        if different:
            mismatches.append(f"{where}: {different} pixels differ")

    data = json.loads((extracted / "map.json").read_text(encoding="utf-8"))
    tiles_picture = Image.open(extracted / "tiles.png")
    animated_picture = Image.open(extracted / "animated-tiles.png")

    with open(source / "gfx/maps/acChapterMapPrologueLayout.csv", encoding="utf-8") as file:
        layout = [[int(cell, 16) for cell in row] for row in csv.reader(file)]
    check("size", (data["width"], data["height"]), (64, 32))
    for y in range(32):
        for x in range(64):
            check(f"tile at {x}, {y}", data["tiles"][y][x], layout[y][x] % 1024)
            check(f"area at {x}, {y}", data["areas"][y][x], layout[y][x] // 1024)

    terrains = read_terrains(source)
    check("number of terrains", len(data["terrains"]), len(terrains))
    for tile, (actual, expected) in enumerate(zip(data["terrains"], terrains)):
        check(f"terrain of tile {tile}", actual, expected)

    tiles = read_tiles(source)
    palettes = read_palettes(source / "data/palettes/BackgroundPalettes.asm", "aChapterMapProloguePalette")
    still = piece_sheet(source / "gfx/map/MapTiles.4bpp.png")
    still += piece_sheet(source / "gfx/build/C70C80/g4bppcChapterMapPrologue.4bpp.png")
    first = piece_sheet(source / "gfx/map/MapTileAnimations1.4bpp.png")
    second = piece_sheet(source / "gfx/map/MapTileAnimations2.4bpp.png")
    frames = []
    for frame in range(FRAMES):
        pieces = list(still)
        pieces[192:256] = first[frame % 16 * 64:][:64]
        pieces[160:192] = second[frame * 32:][:32]
        frames.append(pieces)

    pictures = [[draw(tile, pieces, palettes) for pieces in frames] for tile in tiles]
    animated = [number for number, tile in enumerate(pictures) if any(frame != tile[0] for frame in tile)]
    check("animation", data["animation"], {"frameCount": FRAMES, "ticksPerFrame": 8, "tiles": animated})
    check("size of tiles.png", tiles_picture.size, (512, 512))
    check("size of animated-tiles.png", animated_picture.size, (FRAMES * TILE, len(animated) * TILE))
    if not mismatches:
        for number, tile in enumerate(pictures):
            check_picture(f"tile {number}", cut(tiles_picture, number % PER_ROW, number // PER_ROW), tile[0])
        for row, number in enumerate(animated):
            for frame in range(FRAMES):
                check_picture(
                    f"tile {number}, frame {frame}", cut(animated_picture, frame, row), pictures[number][frame])

    print(*mismatches, sep="\n", end="\n" if mismatches else "")
    print(f"{count} values compared, {len(mismatches)} mismatches.")
    return 1 if mismatches else 0


def render(extracted, target):
    data = json.loads((extracted / "map.json").read_text(encoding="utf-8"))
    tiles = Image.open(extracted / "tiles.png")
    picture = Image.new("RGBA", (data["width"] * TILE, data["height"] * TILE))
    for y, row in enumerate(data["tiles"]):
        for x, number in enumerate(row):
            left, top = number % PER_ROW * TILE, number // PER_ROW * TILE
            picture.paste(tiles.crop((left, top, left + TILE, top + TILE)), (x * TILE, y * TILE))
    picture.save(target)


def main():
    arguments = sys.argv[1:]
    target = None
    if arguments[:1] == ["--render"]:
        target = arguments[1] if len(arguments) > 1 else None
        arguments = arguments[1:]
    if len(arguments) not in (1, 2):
        sys.exit(__doc__)
    extracted = Path(arguments[1] if len(arguments) == 2 else "extracted") / "maps/prologue"
    if target:
        render(extracted, target)
        return
    sys.exit(compare(Path(arguments[0]), extracted))


if __name__ == "__main__":
    main()
