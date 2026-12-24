#!/usr/bin/env python3
"""Checks that the game draws the prologue map and the cursor exactly, in several window sizes.

Usage: check_map_view.py [folder for the pictures]

Opens the game's window for a few seconds, so it needs a screen. The game saves
pictures of itself, and each is compared, pixel by pixel, with the same part of
the map put together from the extracted files. Exits with 1 if any differs.

Needs Pillow, and the game built with 'dotnet build'.
"""

import json
import subprocess
import sys
import tempfile
from pathlib import Path

try:
    from PIL import Image, ImageChops
except ImportError:
    sys.exit("Pillow is missing. Install it, for example with 'apt install python3-pil'.")

ROOT = Path(__file__).resolve().parent.parent
TILE = 16
PER_ROW = 32


def draw_map(folder):
    """The whole map, once for each frame of the animation."""
    data = json.loads((folder / "map.json").read_text(encoding="utf-8"))
    still = Image.open(folder / "tiles.png").convert("RGB")
    animated = Image.open(folder / "animated-tiles.png").convert("RGB")
    rows = {tile: row for row, tile in enumerate(data["animation"]["tiles"])}
    frames = []
    for frame in range(data["animation"]["frameCount"]):
        picture = Image.new("RGB", (data["width"] * TILE, data["height"] * TILE))
        for y, line in enumerate(data["tiles"]):
            for x, tile in enumerate(line):
                source, column, row = (animated, frame, rows[tile]) if tile in rows else (still, tile % PER_ROW, tile // PER_ROW)
                box = (column * TILE, row * TILE, (column + 1) * TILE, (row + 1) * TILE)
                picture.paste(source.crop(box), (x * TILE, y * TILE))
        frames.append(picture)
    return frames


def view(picture, shot):
    """The part of the map that a picture of the game should show."""
    zoom, left, top = shot["zoom"], shot["left"], shot["top"]
    first_x, first_y = left // zoom, top // zoom
    last_x, last_y = -(-(left + shot["width"]) // zoom), -(-(top + shot["height"]) // zoom)
    part = picture.crop((first_x, first_y, last_x, last_y))
    part = part.resize((part.width * zoom, part.height * zoom), Image.Resampling.NEAREST)
    x, y = left - first_x * zoom, top - first_y * zoom
    return part.crop((x, y, x + shot["width"], y + shot["height"]))


def with_cursor(picture, shot, folder):
    """The same map, with the cursor if the picture of the game has it."""
    if not shot["cursor"]:
        return picture
    look = json.loads((folder / "map-sprites.json").read_text(encoding="utf-8"))["cursor"]
    size, place = look["cornerSize"], look["open" if shot["cursor"]["isOpen"] else "closed"]
    corners = Image.open(folder / "cursor.png")
    picture = picture.copy()
    for column, x in enumerate((place["near"], place["far"])):
        for row, y in enumerate((place["near"], place["far"])):
            corner = corners.crop((column * size, row * size, (column + 1) * size, (row + 1) * size))
            picture.paste(corner, (shot["cursor"]["x"] * TILE + x, shot["cursor"]["y"] * TILE + y), corner)
    return picture


def different_pixels(one, other):
    red, green, blue = ImageChops.difference(one, other).split()
    return one.width * one.height - ImageChops.lighter(ImageChops.lighter(red, green), blue).histogram()[0]


def check(folder):
    command = ["godot", "--path", ROOT / "game", "res://Tests/CaptureMap.tscn", "--", folder]
    run = subprocess.run(command, capture_output=True, text=True, timeout=180)
    if run.returncode != 0 or not (folder / "pictures.json").exists():
        sys.exit(f"The game could not save its pictures.\n{run.stdout}{run.stderr}")

    maps = draw_map(ROOT / "extracted/maps/prologue")
    sprites = ROOT / "extracted/map-sprites"
    shots = json.loads((folder / "pictures.json").read_text(encoding="utf-8"))
    failures, frames, sizes, last = 0, set(), set(), 0
    cursors = {shot["cursor"]["isOpen"] for shot in shots if shot["cursor"]}
    if cursors != {True, False}:
        sys.exit("The pictures do not have the cursor both closed and open.")
    for shot in shots:
        actual = Image.open(folder / shot["file"]).convert("RGB")
        name = f"{shot['file']}, {shot['width']}x{shot['height']}, zoom {shot['zoom']}"
        sizes.add((shot["width"], shot["height"], shot["zoom"]))
        if actual.size != (shot["width"], shot["height"]):
            failures += 1
            print(f"{name}: the picture measures {actual.size}")
            continue
        # Any frame of the animation will do, but all the tiles must show the same one.
        best = None
        for step in range(len(maps)):
            frame = (last + step) % len(maps)
            count = different_pixels(view(with_cursor(maps[frame], shot, sprites), shot), actual)
            best = min(best or (count, frame), (count, frame))
            if count == 0:
                break
        last = best[1]
        frames.add(last)
        if best[0]:
            failures += 1
            print(f"{name}: {best[0]} pixels differ")

    print(f"{len(shots)} pictures compared, {len(sizes)} sizes and zooms, {len(frames)} animation frames, {failures} failures.")
    return 1 if failures or not shots else 0


def main():
    if len(sys.argv) > 2 or sys.argv[1:] in (["-h"], ["--help"]):
        sys.exit(__doc__)
    if len(sys.argv) == 2:
        folder = Path(sys.argv[1]).resolve()
        folder.mkdir(parents=True, exist_ok=True)
        sys.exit(check(folder))
    with tempfile.TemporaryDirectory() as folder:
        sys.exit(check(Path(folder)))


if __name__ == "__main__":
    main()
