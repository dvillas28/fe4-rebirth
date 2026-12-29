#!/usr/bin/env python3
"""Compares the extracted full screens with the original game in Mesen.

It opens each screen without letters or sprites, builds the same one with the
extracted layers and shades, and compares every pixel. The ornaments that the
original draws as sprites are compared in the screens that show them. With --english
it does the same with the English ROM, without the ornaments, to check that the
translation only changes what is known.

Needs Pillow and Mesen. See docs/guide/comparisons.md.
"""

import argparse
import json
import sys
import tempfile
from pathlib import Path

from compare_windows_with_game import COLUMNS, LINES, TILE, Screen, flip, load
from mesen import emulator

# What Sigurd has at the start.
STEEL_SWORD, IRON_LANCE = 1, 28
SCREENS = emulator.ROOT / "extracted/screens"
WIDTH = COLUMNS * TILE
NO_LETTERS = "--snes.hideBgLayer3=true"
NO_SPRITES = "--snes.hideSprites=true"
PARTS = ("sheet", "lists", "castle", "saving", "sheet-marks", "list-marks", "castle-marks", "save-marks")
SHOPS = ("repair", "secondhand", "depot", "augury", "class-change")
# The first unit of the list, which starts chosen, and the rows of each one.
FIRST_UNIT, UNIT_LINES = 55, 16
# The icons of the commands that a unit may not have, in pixels.
COMMANDS = [(column * TILE, 168, 16, 16) for column in (9, 13, 17, 21, 25)]
TURNED = 0x8000
# What the translation draws again, which is left out of the comparison with the English ROM. Around the wheel of holy blood, the tiles
# with a # have its title, its names and what is left of other letters.
WHEEL_TOP = 84
WHEEL = '''
..#......#......#......#......#.
..#.......############.#......#.
..........###########...........
....######......................
....######......................
..######........................
..######...#...#................
................................
..####....................####..
..####....................####..
................................
..........................####..
..........................####..
....####........#...#...........
.....###........................
.....##................####.....
..#..##..#......#......###....#.
..#......#......#......#......#.
'''.split()
# The list of items does not have the box of how many there are.
ITEM_COUNT = [(x, y) for y in range(192, 208) for x in range(145, 255)]
TRANSLATED = {
    "blood": [
        (x, y) for y in range(WHEEL_TOP, LINES) for x in range(WIDTH) if WHEEL[(y - WHEEL_TOP) // TILE][x // TILE] == "#"
    ],
    "items": ITEM_COUNT, "items-order": ITEM_COUNT,
}
# Enough for the shadow of the end of the game to start and to stop.
GAME_OVER_FRAMES = 50
# The sword covers the left side of what it points to.
UNDER_SWORD = 8


class Comparison:
    def __init__(self, is_english=False):
        self.translated = TRANSLATED if is_english else {}
        self.data = json.loads((SCREENS / "screens.json").read_text(encoding="utf-8"))
        self.screens = {screen["name"]: screen for screen in self.data["screens"]}
        self.pixels = self.count = 0

    def build(self, name, move=None, lit=None):
        """The whole screen, as the console draws it. Move has how much some layers go down or to the right."""
        screen = self.screens[name]
        shade = [(band["red"], band["green"], band["blue"]) for band in screen["shade"] for _ in range(band["lines"])] or [(0, 0, 0)] * LINES
        rows = [[(0, 0, 0)] * WIDTH for _ in range(LINES)]
        for layer in screen["layers"]:
            x, y = (move or {}).get(layer["picture"], (0, 0))
            for top, row in enumerate(load(SCREENS, layer["picture"])[:layer.get("lines")], layer["y"] + y):
                if not 0 <= top < LINES:
                    continue
                levels = shade[top] if layer["isShaded"] else (0, 0, 0)
                for left, pixel in enumerate(row, layer["x"] + x):
                    if pixel is not None and 0 <= left < WIDTH:
                        if lit and top in lit:
                            color = lit[top]
                            rows[top][left] = tuple(min(31, max(0, value + color[key])) for value, key in zip(pixel, ("red", "green", "blue")))
                        else:
                            rows[top][left] = tuple(max(0, value - level) for value, level in zip(pixel, levels))
        return rows

    def check(self, screen, what, picture, left=0, top=0):
        wrong, compared = screen.difference(picture, left, top)
        if wrong:
            places = [(left + x, top + y) for y, row in enumerate(picture) for x, pixel in enumerate(row) if pixel is not None and screen.pixels[top + y][left + x] != pixel]
            box = [edge(place[axis] for place in places) for axis in (0, 1) for edge in (min, max)]
            sys.exit(f"{screen.name}: {what} differs in {wrong} of {compared} pixels, in columns {box[0]}-{box[1]} and lines {box[2]}-{box[3]}.")
        self.count += 1
        self.pixels += compared
        print(f"  {screen.name}: {what}, {len(picture[0])}x{len(picture)} at ({left}, {top}), {compared} pixels.")

    def check_screen(self, folder, capture, name=None, **options):
        rows = self.build(name or capture, **options)
        for x, y in self.translated.get(name or capture, ()):
            rows[y][x] = None
        self.check(Screen(folder, capture), name or capture, rows)

    def check_any(self, shots, what, picture, left, top):
        """For what blinks: it must be in one of the captures."""
        screen = next((shot for shot in shots if not shot.difference(picture, left, top, limit=0)[0]), None)
        if not screen:
            sys.exit(f"{shots[0].name} and those that follow: {what} is not at ({left}, {top}) in any.")
        self.check(screen, what, picture, left, top)

    def sheet(self, folder):
        self.check_screen(folder, "sheet-0", "sheet")
        # At the end it has moved 135 lines.
        self.check_screen(folder, "sheet-down-0", "sheet", move={"sheet-body": (0, -135)})
        self.check_screen(folder, "blood-0", "blood")

    def lists(self, folder):
        self.check_units(Screen(folder, "units"))
        for name in ("items", "items-order", "skills", "armies", "army"):
            self.check_screen(folder, name)

    def check_units(self, screen):
        glow = self.data["rowGlow"]
        for step in range(glow["steps"]):
            colors = glow["colors"][step:step + glow["lines"]]
            rows = self.build("units", lit={FIRST_UNIT + i: color for i, color in enumerate(colors)})
            if not screen.difference(rows, 0, 0, limit=0)[0]:
                self.check(screen, f"units, with the light in step {step}", rows)
                return
        # Says where the rest of the screen differs, or else that no step has this light.
        plain = self.build("units")
        self.check(screen, "units", plain[:FIRST_UNIT])
        self.check(screen, "units", plain[FIRST_UNIT + UNIT_LINES:], 0, FIRST_UNIT + UNIT_LINES)
        sys.exit("units: no step of the light is the one of the chosen row.")

    def castle(self, folder):
        self.check_screen(folder, "courtyard")
        self.check_commands(Screen(folder, "courtyard-commands"))
        self.check_screen(folder, "town")
        for shop in SHOPS:
            self.check_screen(folder, shop)

    def check_commands(self, screen):
        rows = self.build("courtyard-commands")
        off = load(SCREENS, "courtyard-commands-off")
        first = next(layer["y"] for layer in self.screens["courtyard-commands"]["layers"] if layer["picture"] == "courtyard-commands")
        icons = []
        for left, top, width, height in COMMANDS:
            icon = [row[left:left + width] for row in off[top - first:top - first + height]]
            if screen.difference(icon, left, top, limit=0)[0]:
                icons.append("on")
                continue
            icons.append("off")
            for y, row in enumerate(icon):
                rows[top + y][left:left + width] = row
        if set(icons) != {"on", "off"}:
            sys.exit(f"{screen.name}: all the commands are {icons[0]}, so the others cannot be compared.")
        self.check(screen, f"courtyard-commands, with the last five {', '.join(icons)}", rows)

    def saving(self, folder):
        self.check_screen(folder, "save")
        places = [(0, 0), *((place["x"], place["y"]) for place in self.data["gameOverShadow"])]
        # It is already bright, and it starts to move in one of these captures.
        builds = {place: self.build("game-over", move={"game-over-shadow": place}) for place in dict.fromkeys(places)}
        seen = []
        for i in range(GAME_OVER_FRAMES):
            screen = Screen(folder, f"game-over-{i}")
            place = next((place for place, rows in builds.items() if not screen.difference(rows, 0, 0, limit=0)[0]), None)
            if place is None:
                sys.exit(f"{screen.name}: the shadow is not in any of its places.")
            if place not in seen:
                self.check(screen, f"game-over, with the shadow in {place}", builds[place])
            seen.append(place)
        # A capture can miss a frame, so the places have to be in order and all there, but some can last less than in the list.
        order = iter(places[1:])
        moving = [place for place in seen if place not in (places[0], places[-1])]
        if seen[0] != places[0] or seen[-1] != places[-1] or set(seen) != set(places) or not all(place in order for place in moving):
            sys.exit(f"The shadow of the end of the game goes through {seen}.")

    def sheet_marks(self, folder):
        shots = [Screen(folder, f"sheet-{i}") for i in range(5)]
        down = load(SCREENS, "mark-more-down")
        self.check_any(shots, "mark-more-down", down[:LINES - 0xD3], 0x75, 0xD3)
        shots = [Screen(folder, f"sheet-down-{i}") for i in range(5)]
        self.check_any(shots, "mark-more-down, turned", flip(down, TURNED), 0x75, 0x55)
        # Sigurd has two stars.
        for left in (0x3F, 0x3F + 11):
            self.check(shots[0], "mark-star", load(SCREENS, "mark-star"), left, 0xF3 - 135)
        shots = [Screen(folder, f"blood-{i}") for i in range(40)]
        crests = load(SCREENS, "blood-crests")
        for i, mark in enumerate(mark for mark in self.data["bloodlines"] if "crest" in mark):
            crest = [row[i * 16:(i + 1) * 16] for row in crests]
            self.check(shots[0], f"crest of {mark['bloodline']}", crest, mark["crest"]["x"], mark["crest"]["y"])
        # Sigurd has all of the blood of Baldr. The small glint is in front of the center of the other one.
        mark = self.data["bloodlines"][0]
        small, big = mark["glint"], mark["majorGlint"]
        covers = [[row[i * 8:(i + 1) * 8] for row in load(SCREENS, "blood-glint")] for i in range(4)]
        cover = covers[0]
        if any(bool(pixel) != bool(first) for other in covers for row, own in zip(other, cover) for pixel, first in zip(row, own)):
            sys.exit("The pictures of the small glint do not cover the same.")
        for i in range(4):
            picture = [row[i * 8:(i + 1) * 8] for row in load(SCREENS, "blood-glint")]
            self.check_any(shots, f"blood-glint {i}", picture, small["x"], small["y"])
            picture = [row[i * 16:(i + 1) * 16] for row in load(SCREENS, "blood-glint-major")]
            for y, row in enumerate(cover, small["y"] - big["y"]):
                for x, pixel in enumerate(row, small["x"] - big["x"]):
                    picture[y][x] = None if pixel else picture[y][x]
            self.check_any(shots, f"blood-glint-major {i}", picture, big["x"], big["y"])

        self.check_items(Screen(folder, "sheet-0"), {STEEL_SWORD: [(134, 105)], IRON_LANCE: [(134, 121)]})

    def check_items(self, screen, places):
        numbers = json.loads((SCREENS.parent / "icons/icons.json").read_text(encoding="utf-8"))["items"]
        for item, spots in places.items():
            row, column = divmod(numbers[item], 8)
            icon = [line[column * 16:(column + 1) * 16] for line in load(SCREENS, "items-in-sheet")[row * 16:(row + 1) * 16]]
            for left, top in spots:
                self.check(screen, f"items-in-sheet, item {item}", icon, left, top)

    def castle_marks(self, folder):
        shots = [Screen(folder, f"target-{i}") for i in range(4)]
        target = load(SCREENS, "mark-target")
        cursor = json.loads((SCREENS.parent / "map-sprites/map-sprites.json").read_text(encoding="utf-8"))["cursor"]
        # Its four corners go where those of the cursor of the map do, closed and open.
        for name in ("closed", "open"):
            near, far = cursor[name]["near"], cursor[name]["far"]
            whole = [[None] * (far - near + 8) for _ in range(far - near + 8)]
            for y in range(16):
                for x in range(16):
                    whole[y + (far - near - 8 if y >= 8 else 0)][x + (far - near - 8 if x >= 8 else 0)] = target[y][x]
            shot = next((shot for shot in shots if self.places(shot, whole)), None)
            if not shot:
                sys.exit(f"target: the cursor is not {name} in any capture.")
            self.check(shot, f"mark-target, {name}", whole, *self.places(shot, whole)[0])
        screen = Screen(folder, "shop")
        hand = load(SCREENS, "mark-hand-shop")
        places = self.places(screen, hand)
        if len(places) != 1:
            sys.exit(f"shop: the hand is in {len(places)} places instead of in one.")
        self.check(screen, "mark-hand-shop", hand, *places[0])
        shots = [Screen(folder, f"goodbye-{i}") for i in range(12)]
        for i in range(2):
            arrow = [row[i * 16:(i + 1) * 16] for row in load(SCREENS, "mark-next-shop")]
            self.check_any(shots, f"mark-next-shop {i}", arrow, 232, 54)

    @staticmethod
    def places(screen, picture):
        return [
            (x, y) for y in range(LINES - len(picture) + 1) for x in range(WIDTH - len(picture[0]) + 1)
            if not screen.difference(picture, x, y, limit=0)[0]
        ]

    def list_marks(self, folder):
        for name, left in (("units", 0), ("items", 0), ("armies", 5)):
            self.check_line(Screen(folder, name), "mark-hand", load(SCREENS, "mark-hand"), left)
        # The units after Sigurd have an iron or steel sword.
        self.check_items(Screen(folder, "units-page-0"), {STEEL_SWORD: [(79, 55), (79, 71)]})
        order = load(SCREENS, "mark-order")
        self.check(Screen(folder, "units"), "mark-order, turned", flip(order, TURNED), 58, 9)
        shots = [Screen(folder, f"units-page-{i}") for i in range(5)]
        self.check_any(shots, "mark-more-left", load(SCREENS, "mark-more-left"), 0, 0x21)
        items = Screen(folder, "items")
        advantage = load(SCREENS, "mark-advantage")
        self.check_line(items, "mark-advantage", advantage, 165)
        self.check_line(items, "mark-advantage, turned", flip(advantage, TURNED), 204)
        screen = Screen(folder, "armies")
        banners = load(SCREENS, "banners")
        # The armies of Sigurd, Evans and Yngvi.
        armies = json.loads((SCREENS.parent / "windows/windows.json").read_text(encoding="utf-8"))["armies"][:3]
        for i, army in enumerate(armies):
            number = army["emblem"]
            self.check(screen, f"banner {number}", [row[number * 16:(number + 1) * 16] for row in banners], 22, 0x69 + i * 16)

    def check_line(self, screen, what, picture, left):
        """It must be in one single line."""
        tops = [top for top in range(LINES - len(picture)) if not screen.difference(picture, left, top, limit=0)[0]]
        if len(tops) != 1:
            sys.exit(f"{screen.name}: {what} is in {len(tops)} lines, instead of in one.")
        self.check(screen, what, picture, left, tops[0])

    def save_marks(self, folder):
        shots = [Screen(folder, f"save-{i}") for i in range(20)]
        self.check_line(shots[0], "save-title", load(SCREENS, "save-title"), 72)
        row = load(SCREENS, "save-row")
        auto = [line[UNDER_SWORD:] for line in load(SCREENS, "save-row-auto")]
        self.check_line(shots[0], "save-row-auto", auto, 32 + UNDER_SWORD)
        tops = [top for top in range(LINES - len(row)) if not shots[0].difference(row, 32, top, limit=0)[0]]
        if len(tops) != 3:
            sys.exit(f"{shots[0].name}: there are {len(tops)} rows for saving besides the automatic one, instead of 3.")
        for top in tops:
            self.check(shots[0], "save-row", row, 32, top)
        sword = load(SCREENS, "save-sword")
        for i in range(4):
            picture = [line[i * 32:(i + 1) * 32] for line in sword]
            places = [(shot, top) for shot in shots for top in range(LINES - 16) if not shot.difference(picture, 8, top, limit=0)[0]]
            if not places:
                sys.exit(f"save: the picture {i} of the sword is not in any capture.")
            self.check(places[0][0], f"save-sword {i}", picture, 8, places[0][1])
        confirm = [line[UNDER_SWORD:] for line in load(SCREENS, "save-confirm")]
        self.check_line(Screen(folder, "save-confirm"), "save-confirm", confirm, 193 + UNDER_SWORD)


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--english", action="store_true", help="play the English ROM, fe4_english.smc in the root")
    parser.add_argument("--part", choices=PARTS, action="append", help="compare only this part")
    parser.add_argument("--keep", type=Path, help="leave the captures in this folder")
    arguments = parser.parse_args()
    rom = emulator.read_rom(emulator.ROOT / "fe4_english.smc") if arguments.english else emulator.find_japanese_rom()
    comparison = Comparison(arguments.english)
    # The translation moves some of the ornaments.
    for part in arguments.part or [part for part in PARTS if not (arguments.english and part.endswith("-marks"))]:
        with tempfile.TemporaryDirectory() as folder:
            folder = arguments.keep / part if arguments.keep else Path(folder)
            folder.mkdir(parents=True, exist_ok=True)
            (folder / "part").write_text(part)
            emulator.run("capture_screens.lua", folder, rom, (NO_LETTERS,) if part.endswith("-marks") else (NO_LETTERS, NO_SPRITES))
            getattr(comparison, part.replace("-", "_"))(folder)
    print(f"{comparison.count} screens and ornaments, {comparison.pixels} pixels. No differences.")


if __name__ == "__main__":
    main()
