#!/usr/bin/env python3
"""Compares the window of the terrain with the original game in Mesen.

It makes the original show every terrain, every castle and the colors of every owner,
and compares what it draws with the extracted names, avoid and pictures. It also checks
where a castle starts and ends, and when the original hides the window. With --english
it plays the English ROM, whose names are pictures. The Japanese letters are compared
with each other: each one has to be always the same picture, and different from the rest.

Needs Pillow and Mesen. See docs/guide/comparisons.md.
"""

import argparse
import json
import tempfile
from pathlib import Path

import compare_english_names
import compare_windows_with_game as windows
from mesen import emulator

TILE = 8
LEFT, TOP, COLUMNS, ROWS = 2, 1, 9, 5
CASTLE_COUNT = 46
# In the window: where the name starts, and the tiles with what the terrain does.
NAME_X, NAME_Y, NAME_WIDTH = TILE, TILE, 7 * TILE
RECOVERY, AVOID, SIGN, TENS, UNITS = 2, 4, 5, 6, 7
VALUES_ROW = 3
# The colors of the letters, as compare_english_names.py counts them. The icons have the three.
KINDS = {(11, 12, 12): 1, (31, 31, 31): 2, (4, 4, 5): 3}
NO_SPRITES = ("--snes.hideSprites=true",)
# Those where it says no avoid, and those where it draws a heart.
WITHOUT_AVOID, HEALING = (0, 2, 13), (9, 22)
CASTLE_NAMES = 0x03F517
# Around the first castle.
AREA = [(x, y) for y in range(8, 15) for x in range(58, 63)]
SHOWN = {
    "free": True, "moving": True, "holding-y": False, "map-menu": False, "after-menu": True, "minimap": False, "on-unit": True,
    "selected": False, "choosing-tile": False, "unit-menu": False, "after-unit": True, "looking-at-enemy": False, "before-phase": True,
    "in-enemy-phase": False, "in-next-turn": True,
}


class Letters:
    """What the original writes in a window: all that is not the extracted window itself, which the owners compare."""

    def __init__(self, folder, name, color="plain"):
        self.name = name
        self.screen = windows.Screen(folder, name)
        self.window = windows.build(windows.load(windows.WINDOWS, f"terrain-{color}"), COLUMNS, ROWS)

    def cell(self, x, y, width, height):
        """The pixels of the letters in a place of the window."""
        found = {}
        for j in range(height):
            for i in range(width):
                pixel = self.screen.pixels[TOP * TILE + y + j][LEFT * TILE + x + i]
                if pixel != self.window[y + j][x + i]:
                    if pixel not in KINDS:
                        raise SystemExit(f"{self.name}: the color {pixel} is neither of the window nor of its letters, at ({x + i}, {y + j}).")
                    found[i, j] = KINDS[pixel]
        return found

    def value(self, column):
        return frozenset(self.cell(column * TILE, VALUES_ROW * TILE, TILE, TILE).items())


class Comparison:
    def __init__(self, english):
        self.count = 0
        self.english = english
        self.terrains = json.loads((windows.EXTRACTED / "terrain.json").read_text(encoding="utf-8"))
        self.chapter = json.loads((windows.EXTRACTED / "chapters/prologue.json").read_text(encoding="utf-8"))
        self.map = json.loads((windows.EXTRACTED / "maps/prologue/map.json").read_text(encoding="utf-8"))
        self.translation = compare_english_names.Rom(emulator.ROOT / "fe4_english.smc") if english else None
        self.pictures = {}

    def check(self, where, is_right, problem):
        self.count += 1
        if not is_right:
            raise SystemExit(f"{where}: {problem}")

    def same(self, where, kind, meaning, picture):
        """Each meaning has one picture, and each picture one meaning."""
        known = self.pictures.setdefault(kind, {})
        self.check(where, known.setdefault(meaning, picture) == picture, f"{meaning!r} is not drawn as in other places")
        self.check(where, sum(other == picture for other in known.values()) == 1, f"{meaning!r} is drawn as something else")

    def name(self, letters, japanese, english):
        if self.english:
            self.check(letters.name, letters.cell(NAME_X, NAME_Y, NAME_WIDTH, 16) == (english if isinstance(english, Label) else self.translation.draw(english)), f"it does not say {english!r}")
            return
        # Its letters are 8 pixels wide.
        for i in range(NAME_WIDTH // TILE):
            picture = frozenset(letters.cell(NAME_X + i * TILE, NAME_Y, TILE, 16).items())
            self.same(letters.name, "letter", japanese[i] if i < len(japanese) else " ", picture)

    def values(self, letters, terrain):
        avoid = None if terrain in WITHOUT_AVOID else self.terrains["avoid"][0][terrain]
        self.same(letters.name, "recovery", terrain in HEALING, letters.value(RECOVERY))
        self.same(letters.name, "shield", avoid is not None, letters.value(AVOID))
        self.same(letters.name, "sign", (avoid > 0) - (avoid < 0) if avoid else 0, letters.value(SIGN))
        self.same(letters.name, "digit", " " if avoid is None else abs(avoid) // 10, letters.value(TENS))
        self.same(letters.name, "units", avoid is not None, letters.value(UNITS))

    def letters(self, folder):
        for terrain in self.terrains["terrains"]:
            letters = Letters(folder, f"terrain-{terrain['id']}")
            self.name(letters, terrain["japaneseName"], terrain.get("englishName"))
            self.values(letters, terrain["id"])
        for sheet, terrain in (("avoid", 1), ("recovery", 9)):
            screen = Letters(folder, f"terrain-{terrain}").screen
            column = {"avoid": AVOID, "recovery": RECOVERY}[sheet]
            wrong, compared = screen.difference(windows.load(windows.ICONS, sheet), (LEFT + column) * TILE, (TOP + VALUES_ROW) * TILE)
            self.check(sheet, compared and not wrong, f"the icon differs in {wrong} of {compared} pixels")
        castles = {castle["japaneseName"]: castle for castle in self.chapter["locations"] if castle["kind"] == "castle"}
        found = 0
        for number, (japanese, english) in enumerate(self.castle_names()):
            self.name(Letters(folder, f"castle-{number}", "own"), japanese, english)
            if castle := castles.get(japanese):
                found += 1
                self.check(japanese, not self.english or castle["englishName"] == english, f"the original says {english!r}")
        self.check("castles", found == len(castles), "the original does not have some of those extracted")
        self.area(folder)

    def castle_names(self):
        """Those of all the chapters, which are not all extracted: the ones in the ROM, read by the comparison of the names."""
        if not self.english:
            rom = emulator.find_japanese_rom()
            return [(japanese_text(rom, CASTLE_NAMES, number), None) for number in range(CASTLE_COUNT)]
        labels = compare_english_names.CASTLE_NAMES[1]
        names = []
        for number in range(CASTLE_COUNT):
            japanese = self.translation.japanese(CASTLE_NAMES, number)
            extracted = next((place["englishName"] for place in self.chapter["locations"] if place.get("japaneseName") == japanese), None)
            names.append((japanese, extracted or Label(self.translation.label(labels + number * 16))))
        return names

    def area(self, folder):
        castle = next(place for place in self.chapter["locations"] if place["kind"] == "castle")
        inside = 0
        for x, y in AREA:
            terrain = self.map["terrains"][self.map["tiles"][y][x]]
            is_castle = abs(x - castle["x"]) <= 1 and -1 <= y - castle["y"] <= 2
            inside += is_castle
            letters = Letters(folder, f"tile-{x}-{y}", "own" if is_castle else "plain")
            place = castle if is_castle else self.terrains["terrains"][terrain]
            self.name(letters, place["japaneseName"], place.get("englishName"))
            self.values(letters, terrain)
        self.check("the castle", inside == 12, f"it takes {inside} tiles")

    def owners(self, folder):
        comparison = windows.Comparison()
        for name, color in {"none": "plain", "own": "own", "enemy": "enemy", "allied": "allied", "neutral": "neutral"}.items():
            window = windows.build(windows.load(windows.WINDOWS, f"terrain-{color}"), COLUMNS, ROWS)
            comparison.check(windows.Screen(folder, f"owner-{name}"), f"terrain-{color}", window, LEFT * TILE, TOP * TILE)
            self.count += 1

    def hiding(self, folder):
        notes = dict(line.split() for line in (folder / "notes").read_text(encoding="utf-8").splitlines())
        self.check("hiding", notes.keys() == SHOWN.keys(), f"it looked at {', '.join(notes)}")
        for name, shown in SHOWN.items():
            self.check(name, notes[name] == str(shown).lower(), "the original " + ("hides" if shown else "shows") + " the window")


class Label(dict):
    """A name that only the ROM says, already drawn."""


def japanese_text(rom, table, number):
    start = end = table + int.from_bytes(rom[table + number * 2:table + number * 2 + 2], "little")
    while rom[end:end + 2] != b"\0\0":
        end += 2
    return rom[start:end].decode("cp932")


PARTS = {"letters": NO_SPRITES, "owners": windows.NO_LETTERS, "hiding": ()}


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--english", action="store_true", help="play the English ROM, fe4_english.smc in the root")
    parser.add_argument("--part", choices=PARTS, action="append", help="compare only this part")
    parser.add_argument("--keep", type=Path, help="leave the captures in this folder")
    arguments = parser.parse_args()
    rom = emulator.read_rom(emulator.ROOT / "fe4_english.smc") if arguments.english else emulator.find_japanese_rom()
    comparison = Comparison(arguments.english)
    for part in arguments.part or PARTS:
        with tempfile.TemporaryDirectory() as folder:
            folder = arguments.keep or Path(folder)
            folder.mkdir(parents=True, exist_ok=True)
            (folder / "part").write_text(part)
            emulator.run("capture_terrain.lua", folder, rom, PARTS[part])
            before = comparison.count
            getattr(comparison, part)(folder)
            print(f"{part}: {comparison.count - before} checks", flush=True)
    print(f"{comparison.count} checks. No differences.")


if __name__ == "__main__":
    main()
