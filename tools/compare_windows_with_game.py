#!/usr/bin/env python3
"""Compares the extracted windows and icons with the original game in Mesen.

It opens each window without letters or sprites, builds the same one with the
extracted pictures, and compares every pixel. The icons are compared in the menus
that show them. With --english it does the same with the English ROM, to check that
the translation keeps the windows.

Needs Pillow and Mesen. See docs/guide/comparisons.md.
"""

import argparse
import json
import sys
import tempfile
from pathlib import Path

from PIL import Image

from mesen import emulator

TILE, COLUMNS, LINES = 8, 32, 224
EXTRACTED = emulator.ROOT / "extracted"
WINDOWS, ICONS = EXTRACTED / "windows", EXTRACTED / "icons"
# Among the armies of the prologue.
PLAYER, EVANS = 0, 1
# What Sigurd has at the start.
STEEL_SWORD, IRON_LANCE = 1, 28
NO_LETTERS = ("--snes.hideBgLayer3=true", "--snes.hideSprites=true")
# In the fight that fills the screen, the portraits and the numbers are in the layer of the fighters.
OPTIONS = {"scene": (*NO_LETTERS, "--snes.hideBgLayer1=true"), "icons": (), "map-arrow": (), "conversation-arrow": ()}
PARTS = ("map", "castles", "scene", "opening", "icons", "map-arrow", "conversation-arrow")
MIRRORED, TURNED = 0x4000, 0x8000
# The tiles of the map in three corners of each kind of window: the first, the last of the first row, and the last of all.
CORNERS = {
    "menu": (0x368, 0x36A, 0x37A), "side": (0x37B, 0x36A, 0x37A), "dialogue": (0x304, 0x307, 0x337),
    "unit": (0x364, 0x364 | MIRRORED, 0x364 | MIRRORED | TURNED), "fight": (0x343, 0x343 | MIRRORED, 0x342 | TURNED),
    "experience": (0x340, 0x342, 0x342 | TURNED),
}


def five_bits(picture):
    """The console has 5 bits for each channel, and the pictures repeat the upper ones."""
    picture = picture.convert("RGBA")
    data = picture.tobytes()
    pixels = [(data[i] >> 3, data[i + 1] >> 3, data[i + 2] >> 3) if data[i + 3] else None for i in range(0, len(data), 4)]
    return [pixels[y * picture.width:(y + 1) * picture.width] for y in range(picture.height)]


def load(folder, name):
    return five_bits(Image.open(folder / f"{name}.png"))


def darken(rows, levels):
    return [[pixel and tuple(max(0, channel - level) for channel in pixel) for pixel in row] for row, level in zip(rows, levels, strict=True)]


def pattern_column(column, period):
    """Which column of the pattern the original draws in a column of the window.

    It counts the border in the first repetition, so that one is a column shorter.
    """
    return column - 1 if column < period else (column - period) % period


def build(picture, columns, rows, is_whole=False):
    """A window of that many tiles, from a picture with corners of two tiles around the pattern.

    The windows of dialogue are whole in the original, so their pattern starts after the corner.
    """
    period, height = len(picture[0]) // TILE - 4, len(picture) // TILE - 4
    window = [[None] * (columns * TILE) for _ in range(rows * TILE)]

    def inside(column, row):
        first = column - 2 if is_whole else pattern_column(column, period) - 1
        return 2 + first % period, 2 + (row - 2) % height

    for row in range(rows):
        for column in range(columns):
            edge_x = 0 if column == 0 else period + 3 if column == columns - 1 else None
            edge_y = 0 if row == 0 else height + 3 if row == rows - 1 else None
            near_x = column if column < 2 else period + 4 - (columns - column) if column >= columns - 2 else None
            # In a window of three rows, the corners of below are drawn over those of above.
            near_y = height + 4 - (rows - row) if row >= rows - 2 else row if row < 2 else None
            if near_x is not None and near_y is not None:
                source = near_x, near_y
            elif edge_x is not None:
                source = edge_x, inside(column, row)[1]
            elif edge_y is not None:
                source = inside(column, row)[0], edge_y
            else:
                source = inside(column, row)
            for y in range(TILE):
                start = source[0] * TILE
                window[row * TILE + y][column * TILE:(column + 1) * TILE] = picture[source[1] * TILE + y][start:start + TILE]
    return window


class Screen:
    def __init__(self, folder, name):
        self.name = name
        self.pixels = five_bits(Image.open(folder / f"{name}.png"))
        tiles = folder / f"{name}.tiles"
        data = tiles.read_bytes() if tiles.exists() else b""
        self.tiles = [int.from_bytes(data[i:i + 2], "little") for i in range(0, len(data), 2)]

    def windows(self, kind):
        """The left, top, columns and rows of each window of a kind, in tiles."""
        tiles = [tile & (0x3FF | MIRRORED | TURNED) for tile in self.tiles]
        first, right, last = CORNERS[kind]
        found = []
        for i in (i for i, tile in enumerate(tiles) if tile == first):
            row = i // COLUMNS * COLUMNS
            corner = tiles.index(right, i, row + COLUMNS)
            end = next(j for j in range(corner + COLUMNS, len(tiles), COLUMNS) if tiles[j] == last)
            found.append((i % COLUMNS, i // COLUMNS, corner - i + 1, end // COLUMNS - i // COLUMNS + 1))
        if not found:
            sys.exit(f"{self.name}: the original does not show any window of the kind {kind}.")
        return found

    def difference(self, window, left, top, limit=None):
        """How many pixels differ and how many are compared. Transparent ones show what is behind."""
        wrong = compared = 0
        for y, row in enumerate(window):
            for x, pixel in enumerate(row):
                if pixel is not None:
                    compared += 1
                    wrong += self.pixels[top + y][left + x] != pixel
            if limit is not None and wrong > limit:
                break
        return wrong, compared


class Comparison:
    def __init__(self):
        self.data = json.loads((WINDOWS / "windows.json").read_text(encoding="utf-8"))
        self.icon_data = json.loads((ICONS / "icons.json").read_text(encoding="utf-8"))
        self.shades = {shade["name"]: shade["levels"] for shade in self.data["shades"]}
        self.pixels = 0
        self.windows = 0

    def check(self, screen, what, window, left, top):
        wrong, compared = screen.difference(window, left, top)
        if wrong:
            sys.exit(f"{screen.name}: {what} differs in {wrong} of {compared} pixels, at ({left}, {top}).")
        self.pixels += compared
        self.windows += 1
        print(f"  {screen.name}: {what}, {len(window[0])}x{len(window)} at ({left}, {top}), {compared} pixels.")

    def check_kind(self, screen, kind, name, shade=None, change=None):
        for left, top, columns, rows in screen.windows(kind):
            window = build(load(WINDOWS, name), columns, rows)
            if change:
                change(window)
            if shade:
                window = darken(window, self.shades[shade])
            self.check(screen, name, window, left * TILE, top * TILE)

    def find(self, screen, what, window, left):
        """For what is not in a tile of the map: it must be in one single line."""
        tops = [top for top in range(LINES + 15 - len(window)) if top + len(window) <= len(screen.pixels) and not screen.difference(window, left, top, limit=0)[0]]
        if len(tops) != 1:
            sys.exit(f"{screen.name}: {what} is in {len(tops)} lines of the screen, instead of in one.")
        self.check(screen, what, window, left, tops[0])

    def map(self, folder):
        screen = Screen(folder, "terrain")
        self.check_kind(screen, "menu", "terrain-plain")
        self.check_kind(Screen(folder, "map-menu"), "menu", "menu-plain")
        screen = Screen(folder, "own-castle")
        self.check_kind(screen, "menu", "terrain-own")
        self.check_unit(screen, "own")
        self.check_unit(Screen(folder, "enemy-unit"), "enemy")
        self.check_kind(Screen(folder, "unit-menu"), "menu", "menu-plain")
        self.check_kind(Screen(folder, "weapons"), "menu", "menu-plain")
        self.check_forecast(Screen(folder, "forecast"))
        screen = Screen(folder, "fight")
        shade = self.shades["fight"]
        fights = sorted(screen.windows("fight"))
        # The soldier of Evans is on the left, and Sigurd on the right.
        for (left, top, *_), army in zip(fights, (EVANS, PLAYER), strict=True):
            name = f"fight-{self.data['armies'][army]['fight']}"
            self.check(screen, name, darken(load(WINDOWS, name), shade), left * TILE, top * TILE)
        self.check_kind(Screen(folder, "experience"), "experience", "experience-plain", "experience")
        self.check_kind(Screen(folder, "fight-notice"), "experience", "experience-plain", "fight-notice")
        self.check_phase(folder, "before-phase", "enemy-phase", "enemy")
        self.find(Screen(folder, "scene-message"), "scene-message", load(WINDOWS, "scene-message-plain"), 8 * TILE)
        self.check_dialogue(Screen(folder, "dialogue"))

    def check_unit(self, screen, side):
        tail = load(WINDOWS, f"unit-tail-{side}")
        for left, top, columns, rows in screen.windows("unit"):
            window = build(load(WINDOWS, f"unit-{side}"), columns, rows)
            tails = 0
            for row in (0, rows - 1):
                for column in range(columns):
                    tile = screen.tiles[(top + row) * COLUMNS + left + column]
                    if tile & 0x3FF == 0x362:
                        paste(window, flip(tail, tile), column * TILE, row * TILE)
                        tails += 1
            if tails != 1:
                sys.exit(f"{screen.name}: the window of the unit has {tails} tails.")
            self.check(screen, f"unit-{side}", window, left * TILE, top * TILE)

    def check_forecast(self, screen):
        # The one of the attacker is in front of the other.
        front = screen.windows("side")
        self.check_kind(screen, "side", "menu-side-plain")
        for left, top, columns, rows in screen.windows("menu"):
            window = build(load(WINDOWS, "menu-plain"), columns, rows)
            for x, y, width, height in front:
                cover = [[None] * (width * TILE)] * (height * TILE)
                clip(window, cover, (x - left) * TILE, (y - top) * TILE)
            self.check(screen, "menu-plain, behind the other", window, left * TILE, top * TILE)

    def check_dialogue(self, screen):
        boxes = screen.windows("dialogue")
        if len(boxes) != 2:
            sys.exit(f"{screen.name}: there are {len(boxes)} windows of dialogue instead of 2.")
        for (left, top, columns, rows), (tail, x, y) in zip(sorted(boxes, key=lambda box: box[1]), (("down", 9, 7), ("up", 17, -1)), strict=True):
            window = build(load(WINDOWS, "dialogue-plain"), columns, rows, is_whole=True)
            clip(window, [[None] * 16] * 16, x * TILE, y * TILE)
            self.check(screen, "dialogue-plain", window, left * TILE, top * TILE)
            self.check(screen, f"dialogue-tail-{tail}", load(WINDOWS, f"dialogue-tail-{tail}-plain"), (left + x) * TILE, (top + y) * TILE)

    def check_phase(self, folder, before, during, side):
        """Half of the color is that of the band and the other half, that of the map."""
        behind, screen = Screen(folder, before), Screen(folder, during)
        band = load(WINDOWS, f"phase-{side}")
        emblem = load(WINDOWS, f"emblem-{self.data['armies'][{'own': PLAYER, 'enemy': EVANS}[side]]['emblem']}")
        width, height = len(band[0]), len(band)
        columns = width // TILE
        window = []
        for y in range(88, 136):
            row = []
            for x in range(TILE, COLUMNS * TILE - TILE):
                color = band[y % height][pattern_column(x // TILE, columns) * TILE + x % TILE]
                inside = 0 <= x - 120 < len(emblem[0]) and 0 <= y - 96 < len(emblem)
                color = (emblem[y - 96][x - 120] if inside else None) or color
                row.append(tuple((a + b) // 2 for a, b in zip(color, behind.pixels[y][x])))
            window.append(row)
        self.check(screen, f"phase-{side}", window, TILE, 88)

    def castles(self, folder):
        screen = Screen(folder, "allied-castle")
        self.check_kind(screen, "menu", "terrain-allied")
        self.check_unit(screen, "enemy")
        self.check(Screen(folder, "options"), "options-plain", darken(load(WINDOWS, "options-plain"), self.shades["options"]), 0, 0)

    def scene(self, folder):
        own, enemy = self.data["armies"][PLAYER], self.data["armies"][EVANS]
        screen = Screen(folder, "scene-status")
        for name, army, left, slot in (("left", enemy, 1, 11 * TILE), ("right", own, 16, TILE)):
            window = load(WINDOWS, f"scene-{name}-{army['fight']}")
            paste(window, load(WINDOWS, f"emblem-{army['emblem']}"), slot, TILE)
            self.find(screen, f"scene-{name}", darken(opaque(window), self.shades["scene-status"]), left * TILE)
        # It is drawn half a tile to the left of the others.
        experience = load(WINDOWS, f"scene-experience-{own['fight']}")
        self.find(Screen(folder, "scene-experience"), "scene-experience", darken(experience, self.shades["scene-experience"]), 4)
        self.find(Screen(folder, "scene-level"), "scene-level", darken(load(WINDOWS, f"scene-level-{own['fight']}"), self.shades["scene-level"]), TILE)

    def opening(self, folder):
        screen = Screen(folder, "conversation")
        window = build(load(WINDOWS, "dialogue-plain"), 30, 8, is_whole=True)
        for top in (TILE, 20 * TILE):
            self.check(screen, "dialogue-plain", window, TILE, top)
        self.check_kind(Screen(folder, "castle-name"), "menu", "menu-own", "castle-name")

    def icons(self, folder):
        self.check_icon(Screen(folder, "hand"), "hand", 0)
        # The menu does not list these two.
        listed = [skill for skill in self.icon_data["skills"] if skill["skill"] not in ("holy", "darkness")]
        for i, skill in enumerate(listed):
            self.check_icon(Screen(folder, f"skill-{i}"), "skills", skill["icon"], left=COLUMNS * TILE // 2)
        # The last one only appears after finishing the game.
        for option in range(8):
            self.check_icon(Screen(folder, "option-icons"), "options", option)
        self.check_icon(Screen(folder, "avoid"), "avoid", 0)
        screen = Screen(folder, "weapon-icons")
        for item in (STEEL_SWORD, IRON_LANCE):
            self.check_icon(screen, "items", self.icon_data["items"][item])
        self.check_icon(screen, "weapon-types", 0)

    def conversation_arrow(self, folder):
        self.check_arrow(folder, "next-conversation")

    def map_arrow(self, folder):
        self.check_arrow(folder, "next")

    def check_arrow(self, folder, sheet):
        shots = [Screen(folder, f"arrow-{i}") for i in range(16)]
        for i in range(2):
            screen = next((shot for shot in shots if self.places(shot, load_icon(sheet, i))), None)
            if not screen:
                sys.exit(f"The arrow {i} of {sheet} is not in any capture.")
            self.check_icon(screen, sheet, i)

    @staticmethod
    def places(screen, icon, left=0):
        return [
            (x, y) for y in range(len(screen.pixels) - len(icon) + 1) for x in range(left, COLUMNS * TILE - len(icon[0]) + 1)
            if not screen.difference(icon, x, y, limit=0)[0]
        ]

    def check_icon(self, screen, sheet, number, left=0):
        icon = load_icon(sheet, number)
        places = self.places(screen, icon, left)
        if len(places) != 1:
            sys.exit(f"{screen.name}: icon {number} of {sheet} is in {len(places)} places instead of in one.")
        self.check(screen, f"icon {number} of {sheet}", icon, *places[0])


def load_icon(sheet, number):
    pixels = load(ICONS, sheet)
    size = min(16, len(pixels))
    left, top = number % 8 * size, number // 8 * size
    return [row[left:left + size] for row in pixels[top:top + size]]


def opaque(window):
    """Behind the windows of the fight, the original has black."""
    return [[pixel or (0, 0, 0) for pixel in row] for row in window]


def paste(window, picture, left, top):
    for y, row in enumerate(picture):
        for x, pixel in enumerate(row):
            if pixel is not None:
                window[top + y][left + x] = pixel


def clip(window, cover, left, top):
    """Leaves out of the comparison what something else covers."""
    for y in range(len(cover)):
        for x in range(len(cover[0])):
            if 0 <= top + y < len(window) and 0 <= left + x < len(window[0]):
                window[top + y][left + x] = None


def flip(picture, tile):
    rows = picture[::-1] if tile & 0x8000 else picture
    return [row[::-1] for row in rows] if tile & 0x4000 else rows


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--english", action="store_true", help="play the English ROM, fe4_english.smc in the root")
    parser.add_argument("--part", choices=PARTS, action="append", help="compare only this part")
    parser.add_argument("--keep", type=Path, help="leave the captures in this folder")
    arguments = parser.parse_args()
    rom = emulator.read_rom(emulator.ROOT / "fe4_english.smc") if arguments.english else emulator.find_japanese_rom()
    comparison = Comparison()
    for part in arguments.part or PARTS:
        with tempfile.TemporaryDirectory() as folder:
            folder = arguments.keep or Path(folder)
            folder.mkdir(parents=True, exist_ok=True)
            (folder / "part").write_text(part)
            emulator.run("capture_windows.lua", folder, rom, OPTIONS.get(part, NO_LETTERS))
            getattr(comparison, part.replace("-", "_"))(folder)
    print(f"{comparison.windows} windows and icons, {comparison.pixels} pixels. No differences.")


if __name__ == "__main__":
    main()
