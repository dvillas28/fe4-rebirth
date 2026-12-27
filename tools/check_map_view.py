#!/usr/bin/env python3
"""Checks that the game draws the prologue map, the units and the cursor exactly, in several window sizes.
One of them leaves black bars above and below the map.

Usage: check_map_view.py [folder for the pictures]

Opens the game's window for a minute, so it needs a screen of 1920x1080. The game saves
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


def draw_map(folder, changes=None):
    """The whole map, once for each frame of the animation. Changes has other tiles for some places."""
    changes = changes or {}
    data = json.loads((folder / "map.json").read_text(encoding="utf-8"))
    still = Image.open(folder / "tiles.png").convert("RGB")
    animated = Image.open(folder / "animated-tiles.png").convert("RGB")
    rows = {tile: row for row, tile in enumerate(data["animation"]["tiles"])}
    frames = []
    for frame in range(data["animation"]["frameCount"]):
        picture = Image.new("RGB", (data["width"] * TILE, data["height"] * TILE))
        for y, line in enumerate(data["tiles"]):
            for x, tile in enumerate(line):
                tile = changes.get((x, y), tile)
                source, column, row = (animated, frame, rows[tile]) if tile in rows else (still, tile % PER_ROW, tile // PER_ROW)
                box = (column * TILE, row * TILE, (column + 1) * TILE, (row + 1) * TILE)
                picture.paste(source.crop(box), (x * TILE, y * TILE))
        frames.append(picture)
    return frames


def first_banners():
    """The tile of the banner of each castle in the first turn of the prologue."""
    chapter = json.loads((ROOT / "extracted/chapters/prologue.json").read_text(encoding="utf-8"))
    sides = {army["homeCastle"]: side for army, side in zip(chapter["armies"], chapter["armies"][0]["relations"]) if "homeCastle" in army}
    castles = [place for place in chapter["locations"] if place["kind"] == "castle"]
    return {(castle["banner"]["x"], castle["banner"]["y"]): castle["banner"][sides[castle["id"]]] for castle in castles}


def view(picture, shot):
    """The part of the map that a picture of the game should show."""
    zoom, left, top = shot["zoom"], shot["left"], shot["top"]
    first_x, first_y = left // zoom, top // zoom
    last_x, last_y = -(-(left + shot["width"]) // zoom), -(-(top + shot["height"]) // zoom)
    part = picture.crop((first_x, first_y, last_x, last_y))
    part = part.resize((part.width * zoom, part.height * zoom), Image.Resampling.NEAREST)
    x, y = left - first_x * zoom, top - first_y * zoom
    return part.crop((x, y, x + shot["width"], y + shot["height"]))


def draw_units(chapter, frame):
    """Only the units, on a transparent picture as large as the map."""
    chapter = json.loads(chapter.read_text(encoding="utf-8"))
    folder = ROOT / "extracted/map-sprites"
    looks = json.loads((folder / "map-sprites.json").read_text(encoding="utf-8"))
    characters = {row["id"]: row for row in json.loads((ROOT / "extracted/characters.json").read_text(encoding="utf-8"))}
    tall_sprites = {sprite["name"] for sprite in looks["sprites"] if sprite["isTall"]}
    colors = {side: [tuple(bytes.fromhex(color[1:])) for color in row] for side, row in looks["colors"].items()}
    colors["own"] = colors["player"]
    lower, upper = [], []
    for unit in chapter["startingUnits"]:
        character = characters[unit["characterId"]]
        rules = looks["classes"][character["classId"]]
        name = next(
            rule["sprite"]
            for rule in rules
            if rule.get("gender") in (None, character["gender"]) and rule.get("character") in (None, character["id"])
        )
        cell = looks["tall" if name in tall_sprites else "short"]
        size = cell["size"]
        change = dict(zip(colors["player"], colors[chapter["armies"][0]["relations"][unit["army"]]]))
        picture = Image.open(folder / f"{name}.png").convert("RGBA").crop((frame * size, 0, (frame + 1) * size, size))
        picture.putdata([(*change[pixel[:3]], 255) if pixel[3] else (0, 0, 0, 0) for pixel in picture.getdata()])
        x, y = unit["x"] * TILE + cell["x"], unit["y"] * TILE + cell["y"]
        if name in tall_sprites:
            upper.append((picture.crop((0, 0, size, size // 2)), x, y))
            lower.append((picture.crop((0, size // 2, size, size)), x, y + size // 2))
        else:
            lower.append((picture, x, y))
    result = Image.new("RGBA", (chapter["mapWidth"] * TILE, chapter["mapHeight"] * TILE))
    # The upper halves cover everything else, and the first units cover the ones after them.
    for picture, x, y in lower[::-1] + upper[::-1]:
        result.paste(picture, (x, y), picture)
    return result


def with_units(picture, units):
    picture = picture.copy()
    picture.paste(units, (0, 0), units)
    return picture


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
    # Waiting for the screen would take minutes if another window covers the game.
    command = ["godot", "--disable-vsync", "--path", ROOT / "game", "res://Tests/CaptureMap.tscn", "--", folder]
    run = subprocess.run(command, capture_output=True, text=True, timeout=180)
    if run.returncode != 0 or not (folder / "pictures.json").exists():
        sys.exit(f"The game could not save its pictures.\n{run.stdout}{run.stderr}")

    maps = draw_map(ROOT / "extracted/maps/prologue", first_banners())
    sprites = ROOT / "extracted/map-sprites"
    shots = json.loads((folder / "pictures.json").read_text(encoding="utf-8"))
    failures, frames, sizes, last = 0, set(), set(), 0
    units = {key: draw_units(Path(key[0]), key[1]) for key in {(shot["chapter"], shot["unitFrame"]) for shot in shots}}
    if len(units) != 6:
        sys.exit("The pictures do not have the three frames of the units, both in the prologue and in the crowd.")
    full = {}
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
            key = (shot["chapter"], shot["unitFrame"], frame)
            if key not in full:
                full[key] = with_units(maps[frame], units[key[:2]])
            count = different_pixels(view(with_cursor(full[key], shot, sprites), shot), actual)
            best = min(best or (count, frame), (count, frame))
            if count == 0:
                break
        last = best[1]
        frames.add(last)
        if best[0]:
            failures += 1
            print(f"{name}: {best[0]} pixels differ")

    # Pillow paints black what is out of the map, so the bars are compared too.
    with_bars = sum(shot["top"] < 0 or shot["left"] < 0 for shot in shots)
    if (1920, 1080, 2) not in sizes or not with_bars:
        sys.exit("No picture shows the map with bars in full screen. Use a screen of 1920x1080.")
    print(f"{len(shots)} pictures compared, {with_bars} with bars, {len(sizes)} sizes and zooms, {len(frames)} animation frames, {len(units)} pictures of the units, {failures} failures.")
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
