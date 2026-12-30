#!/usr/bin/env python3
"""Compares the extracted English names, descriptions and history of Jugdral with the pictures and texts of the Project Naga ROM.

Usage: compare_english_names.py <English ROM> [extracted folder]

The extractor finds letters in each picture. This goes the other way: it draws
each extracted name with the ROM's font and compares every pixel with the picture
that the menus show. It follows the references of the English ROM's own records,
and shares nothing with the extractor on purpose. The font draws "I" and "l"
alike. Text confirms initials and names with a separate text entry. For other
characters, an interior lowercase l follows the positional convention only.
A description is drawn line by line, and all its words must be in the picture.
Only the names of the armies and the castles of the extracted chapters are compared.
Exits with 1 if anything differs.
"""

import hashlib
import json
import re
import sys
from pathlib import Path

ROM_SHA1 = "2b6eb74646a527ba293b0e004db3e0134a28dc6c"
FONT = 0x128000
ADVANCES = 0x119971
LETTERS = {chr(ord("A") + i): 0x10 + i for i in range(26)}
LETTERS |= {chr(ord("a") + i): 0x2A + i for i in range(26)}
LETTERS |= {letter: 0x44 + i for i, letter in enumerate(".,?!'-\"·:;()0123456789$%&*+/")}
LETTERS |= {" ": 0xBF, "á": 0x89, "é": 0x91, "ö": 0x9E}
STROKE = 2

# Offset of the labels, and of the list and number of records that refer to them.
GROUPS = {
    "characters": (0x500000, 0x3ADF5, 569),
    "classes": (0x502400, None, 72),
    "items": (0x504000, 0x3E9D0, 138),
}
# Where the name is in each kind of character record.
CHARACTER_NAME_FIELDS = {0: 0x0F, 1: 0x05, 2: 0x0F, 3: 0x03}

# The text list has the Paladin once, though there are two, and no Circlet.
SECOND_PALADIN = 10
CIRCLET = 137
# The menus shorten these to fit. The text list has them whole.
SHORTENED = {"Pegasus Knight": "Pegasus Kn.", "Armored Lance": "Armr. Lance", "Armored Sword": "Armr. Sword"}


# Records like those of the names, one for each name of an item. The picture has 16 tiles a row and lines of 8.
ITEM_DESCRIPTIONS = 0x507000
# This line of the Berserk staff's picture is there twice. The extracted text has it once.
REPEATED_LINES = {(0x5A7A00, 3)}
# Pointers by the number that the menus give each skill. The picture has four lines of 16 tiles, and the first is the name.
SKILL_PICTURES = 0x09AC56
SKILL_NUMBERS = {
    "pavise": 2, "wrath": 3, "pursuit": 4, "adept": 5, "steal": 6, "dance": 8, "charm": 12, "nihil": 14, "miracle": 15,
    "critical": 16, "vantage": 17, "accost": 18, "astra": 19, "luna": 20, "sol": 21, "renewal": 24, "paragon": 25,
    "bargain": 28,
}
SKILL_COUNT = 31
ARMY_NAMES = (0x03D8E8, 0x505000, 55)
# The menus of the original show the castles with their first label. The other two of each record only have other margins.
CASTLE_NAMES = (0x03F517, 0x503200, 46)
TERRAIN_LABELS, TERRAIN_COUNT = 0x503000, 26
# The rows of the history: a drawing, a year and where the record of its text is in its bank. A record starts with the size of its picture, which has
# two tiles for each column, and where it is.
HISTORY, HISTORY_RECORDS, HISTORY_COUNT = 0x11B34C, 0x110000, 54
HISTORY_TITLE = 0xFF
HISTORY_TOP = 224
# The title has letters of its own, in rows of 16 with the lower halves below, and starts with A. Its codes are apart, and two instructions say where it
# starts, in bytes of a map of two for each tile. Another one says how far to the left the screen is.
HISTORY_TITLE_CODES, HISTORY_TITLE_LETTERS, HISTORY_TITLE_A, HISTORY_TITLE_BLANK = 0x11FAE0, 0x44F000, 0x0A, 0x3F
HISTORY_TITLE_PLACES, HISTORY_TEXT_LEFT = (0x11B21B, 0x11B27F), 0x11DFAF
HISTORY_MAP = 0x9B88
# The only word of the history that starts with a capital I.
HISTORY_CAPITALS = {"Isaach."}


class Rom:
    def __init__(self, path):
        data = Path(path).read_bytes()
        self.data = data[len(data) % 1024:]
        if hashlib.sha1(self.data).hexdigest() != ROM_SHA1:
            sys.exit(f"{path} is not the supported Project Naga ROM.")
        self.glyphs = {letter: self.pixels(self.glyph_tiles(code)) for letter, code in LETTERS.items()}

    def number(self, offset, size):
        return int.from_bytes(self.data[offset:offset + size], "little")

    def glyph_tiles(self, code):
        row, column = divmod(code - 0x10, 8)
        first = FONT + row * 0x200 + column * 0x20
        return [[first, first + 0x10], [first + 0x100, first + 0x110]]

    def pixels(self, tile_offsets):
        """The pixels that are not clear, by position."""
        found = {}
        for tile_y, line in enumerate(tile_offsets):
            for tile_x, offset in enumerate(line):
                for y in range(8):
                    low, high = self.data[offset + y * 2:offset + y * 2 + 2]
                    for x in range(8):
                        color = (low >> 7 - x & 1) + 2 * (high >> 7 - x & 1)
                        if color:
                            found[tile_x * 8 + x, tile_y * 8 + y] = color
        return found

    def label(self, record):
        width, picture = self.data[record], self.number(record + 1, 3)
        return self.pixels([[picture + (row * width + x) * 16 for x in range(width)] for row in range(2)])

    def line(self, picture, row, first_tile, width):
        tiles = [[picture + ((row * 2 + half) * 16 + first_tile + x) * 16 for x in range(width)] for half in range(2)]
        return self.pixels(tiles)

    def japanese(self, table, index):
        start = table + self.number(table + index * 2, 2)
        end = start
        while self.number(end, 2):
            end += 2
        return self.data[start:end].decode("cp932")

    def draw(self, name):
        drawn, left = {}, 0
        for letter in name:
            for (x, y), color in self.glyphs[letter].items():
                if drawn.get((left + x, y)) != STROKE:
                    drawn[left + x, y] = color
            left += self.data[ADVANCES + LETTERS[letter] - 0x10]
        return drawn

    def text(self, offset):
        """A name kept as text: ends in 1, and codes 9 to 15 only change the font."""
        letters = {code: letter for letter, code in LETTERS.items()}
        codes = self.data[offset:offset + 16]
        return "".join(letters[code] for code in codes[:codes.index(1)] if not 9 <= code <= 15)

    def first_letters(self, group, record):
        """How the name starts as text, in the records with this same picture. Some have no text."""
        labels, _, count = GROUPS[group]
        letters = {code: letter for letter, code in LETTERS.items()}
        records = [labels + index * 16 for index in range(count)]
        same = [other for other in records if self.data[other:other + 4] == self.data[record:record + 4]]
        return {letters.get(self.data[other + 8]) for other in same if self.data[other + 8]}

    def name_id(self, group, index):
        records = GROUPS[group][1]
        if records is None:
            return index
        record = records + self.number(records + index * 2, 2)
        if group == "items":
            return self.data[record]
        return self.number(record + CHARACTER_NAME_FIELDS[self.data[record]], 2)


class Comparison:
    def __init__(self):
        self.count = 0
        self.mismatches = []

    def check(self, where, is_right, problem):
        self.count += 1
        if not is_right:
            self.mismatches.append(f"{where}: {problem}")


def compare_pictures(rom, group, rows, result):
    labels, _, count = GROUPS[group]
    first_id = 1 if group == "characters" else 0
    ids = [row["id"] for row in rows]
    result.check(group, ids == list(range(first_id, first_id + count)), "some IDs are missing, repeated or out of order")
    for row in rows:
        where = f"{group} {row['id']}"
        name = row.get("englishName")
        if not name or any(letter not in LETTERS for letter in name):
            result.check(where, False, f"extracted {name!r}")
            continue
        record = labels + rom.name_id(group, row["id"] - first_id) * 16
        result.check(where, rom.draw(name) == rom.label(record), f"{name!r} is not what the picture shows")
        if name.startswith(("I", "l")):
            result.check(where, rom.first_letters(group, record) == {name[0]}, f"{name!r} starts with another letter")
        result.check(where, "I" not in name[1:], f"{name!r} has an I that may be an l")


def lines_left(rom, words, lines, width):
    """Takes from the words what each line shows. Returns the words that no line has, or None if a line has something else."""
    for line in lines:
        for count in range(len(words) + 1):
            drawn = rom.draw(" ".join(words[:count]))
            if {place: color for place, color in drawn.items() if place[0] < width * 8} == line:
                words = words[count:]
                break
        else:
            return None
    return words


def compare_descriptions(rom, items, skills, result):
    for row in items:
        record = ITEM_DESCRIPTIONS + rom.name_id("items", row["id"]) * 16
        tiles, picture = rom.data[record], rom.number(record + 1, 3)
        lines = [rom.line(picture, i // 2, i % 2 * 8, 8) for i in range(tiles // 8) if (picture, i) not in REPEATED_LINES]
        check_description(rom, f"items {row['id']}", row.get("englishDescription"), lines, 8, result)
        result.check(
            f"items {row['id']}", ("englishDescription" in row) == ("japaneseDescription" in row),
            "only one language has a description")
    for picture, i in REPEATED_LINES:
        result.check(
            f"line {i} at 0x{picture:X}", rom.line(picture, i // 2, i % 2 * 8, 8) == rom.line(picture, (i - 1) // 2, (i - 1) % 2 * 8, 8),
            "it is not repeated")

    pictures = [rom.number(SKILL_PICTURES + i * 3, 3) for i in range(SKILL_COUNT)]
    drawn = [i for i, picture in enumerate(pictures) if picture]
    result.check("skills", sorted(SKILL_NUMBERS[row["skill"]] for row in skills) == drawn, "some are missing or repeated")
    for row in skills:
        picture = pictures[SKILL_NUMBERS[row["skill"]]]
        name, *lines = [rom.line(picture, i, 0, 16) for i in range(4)]
        result.check(row["skill"], rom.draw(row["skill"].capitalize()) == name, "the picture is of another skill")
        check_description(rom, row["skill"], row.get("english"), lines, 16, result)


def check_description(rom, where, text, lines, width, result):
    words = (text or "").split(" ") if text else []
    if any(letter not in LETTERS for letter in text or ""):
        result.check(where, False, f"extracted {text!r}")
        return
    left = lines_left(rom, words, lines, width)
    result.check(where, left == [], f"{text!r} is not what the picture shows")
    sentences = re.split(r"(?<=\.) ", text or "")
    result.check(
        where, not any(sentence.startswith("l") or "I" in sentence[1:] for sentence in sentences),
        f"{text!r} has an I or an l that may be the other")


def compare_places(rom, folder, result):
    """The castles and the terrains."""
    table, labels, count = CASTLE_NAMES
    names = {}
    for index in range(count):
        names.setdefault(rom.japanese(table, index), []).append(index)
    chapters = [json.loads(path.read_text(encoding="utf-8")) for path in sorted(folder.glob("chapters/*.json"))]
    places = [place for chapter in chapters if "startingUnits" in chapter for place in chapter["locations"]]
    castles = [place for place in places if place["kind"] == "castle"]
    result.check("castles", bool(castles), "there are none")
    for castle in castles:
        for index in names[castle["japaneseName"]]:
            check_label(rom, castle["japaneseName"], castle.get("englishName"), labels + index * 16, result)
    result.check("villages", not any("englishName" in place for place in places if place["kind"] != "castle"), "one has a name")

    terrains = json.loads((folder / "terrain.json").read_text(encoding="utf-8"))["terrains"]
    result.check("terrains", [terrain["id"] for terrain in terrains] == list(range(TERRAIN_COUNT)), "some are missing or out of order")
    for terrain in terrains:
        check_label(rom, f"terrain {terrain['id']}", terrain.get("englishName"), TERRAIN_LABELS + terrain["id"] * 16, result)
    return len(castles), len(terrains)


def check_label(rom, where, name, record, result):
    is_right = bool(name) and all(letter in LETTERS for letter in name) and rom.draw(name) == rom.label(record)
    result.check(where, is_right, f"{name!r} is not what the picture shows")
    result.check(where, "I" not in (name or "")[1:] and not (name or "").startswith("l"), f"{name!r} has an I or an l that may be the other")


def compare_armies(rom, folder, result):
    table, labels, count = ARMY_NAMES
    names = {}
    for index in range(count):
        names.setdefault(rom.japanese(table, index), []).append(index)
    chapters = [json.loads(path.read_text(encoding="utf-8")) for path in sorted(folder.glob("chapters/*.json"))]
    armies = [army for chapter in chapters if "startingUnits" in chapter for army in chapter["armies"]]
    result.check("armies", bool(armies), "there are none")
    for army in armies:
        japanese, english = army.get("japaneseName"), army.get("englishName")
        if japanese is None:
            result.check("an army without a name", english is None, f"extracted {english!r}")
            continue
        for index in names[japanese]:
            is_right = english is not None and rom.draw(english) == rom.label(labels + index * 16)
            result.check(japanese, is_right, f"{english!r} is not what the picture shows")
    return len(armies)


def compare_history(rom, folder, result):
    """Draws each line again, in its place."""
    side = rom.data[HISTORY_TEXT_LEFT]
    lines = json.loads((folder / "opening/opening.json").read_text(encoding="utf-8"))["history"]["english"]["lines"]
    rows = [[rom.number(HISTORY + i * 6 + field, 2) for field in (0, 2, 4)] for i in range(HISTORY_COUNT + 1)]
    result.check("the history", rows[-1][0] == 0xFFFF, "it does not end where it should")
    shown = [(i, year, record) for i, (_, year, record) in enumerate(rows[:-1]) if year == HISTORY_TITLE or record]
    result.check("the history", len(shown) == len(lines), f"{len(lines)} lines, and {len(shown)} in the ROM")
    for line, (i, year, record) in zip(lines, shown):
        where, text = f"the history, row {i}", line["text"]
        result.check(where, line["y"] == HISTORY_TOP + i * 16, f"it is at {line['y']}")
        if year == HISTORY_TITLE:
            codes = [HISTORY_TITLE_BLANK if letter == " " else ord(letter) - ord("A") + HISTORY_TITLE_A for letter in text]
            stored = list(rom.data[HISTORY_TITLE_CODES:HISTORY_TITLE_CODES + len(codes) + 1])
            result.check(where, stored == [*codes, 0], f"{text!r} is not the title")
            tile = HISTORY_TITLE_LETTERS + (codes[0] // 16 * 32 + codes[0] % 16) * 16
            left = min(x for x, _ in rom.pixels([[tile], [tile + 0x100]]))
            place = sum(rom.number(offset, 2) for offset in HISTORY_TITLE_PLACES) // 2 * 8 + left - side
            result.check(where, line["x"] == place, f"it starts at {line['x']} instead of {place}")
            continue
        result.check(where, line.get("year", 0) == year, f"the year is {year}")
        size, picture = rom.number(HISTORY_RECORDS + record, 2), rom.number(HISTORY_RECORDS + record + 2, 3)
        shown_pixels = rom.pixels([[picture + (column * 2 + half) * 16 for column in range(size // 32)] for half in range(2)])
        left = min(x for x, _ in shown_pixels)
        place = (rom.number(HISTORY_RECORDS + record + 7, 2) - HISTORY_MAP) // 2 % 32 * 8 + left - side
        result.check(where, line["x"] == place, f"it starts at {line['x']} instead of {place}")
        drawn = rom.draw(text)
        first = min(x for x, _ in drawn)
        result.check(where, {(x + left - first, y): color for (x, y), color in drawn.items()} == shown_pixels, f"{text!r} is not what the picture shows")
        for word in text.split(" "):
            result.check(where, not word.startswith("l") and ("I" not in word or word in HISTORY_CAPITALS), f"{word!r} has an I or an l that may be the other")
    return len(lines)


def compare_texts(rom, characters, classes, items, result):
    for index, row in enumerate(characters[:63]):
        text = rom.text(0x505C00 + index * 16)
        result.check(f"characters {row['id']}", row.get("englishName") == text, f"the text is {text!r}")

    named = [row for row in classes if row["id"] != SECOND_PALADIN]
    for index, row in enumerate(named):
        text = rom.text(0x506200 + index * 16)
        expected = SHORTENED.get(text, text)
        result.check(f"classes {row['id']}", row.get("englishName") == expected, f"the text is {text!r}")

    # Items that share a name have a single text, in the place of the first one.
    first = {}
    for row in items:
        if row["id"] != CIRCLET:
            first.setdefault(row.get("englishName"), row["id"])
    texts = [rom.text(0x506700 + index * 16) for index in range(110)]
    result.check("items", len(first) == len(texts), f"{len(first)} different names, but {len(texts)} texts")
    for (name, item_id), text in zip(first.items(), texts):
        result.check(f"items {item_id}", name == text, f"extracted {name!r}, but the text is {text!r}")


def main():
    if len(sys.argv) not in (2, 3):
        sys.exit(__doc__)
    rom = Rom(sys.argv[1])
    folder = Path(sys.argv[2] if len(sys.argv) == 3 else "extracted")
    data = {group: json.loads((folder / f"{group}.json").read_text(encoding="utf-8")) for group in GROUPS}

    pictures, texts, descriptions, armies, places, history = (Comparison() for _ in range(6))
    for group, rows in data.items():
        compare_pictures(rom, group, rows, pictures)
        print(f"{group}: {len(rows)} names, {len({row.get('englishName') for row in rows})} different")
    compare_texts(rom, data["characters"], data["classes"], data["items"], texts)

    skills = json.loads((folder / "skills.json").read_text(encoding="utf-8"))["skills"]
    compare_descriptions(rom, data["items"], skills, descriptions)
    print(f"descriptions: {sum('englishDescription' in row for row in data['items'])} items and {len(skills)} skills")
    print(f"armies: {compare_armies(rom, folder, armies)}")

    print("castles: {}, terrains: {}".format(*compare_places(rom, folder, places)))
    print(f"history: {compare_history(rom, folder, history)} lines")

    results = {"pictures": pictures, "texts": texts, "descriptions": descriptions, "armies": armies, "places": places, "history": history}
    for name, result in results.items():
        print(f"{name}: {result.count} checks, {len(result.mismatches)} mismatches")
        for mismatch in result.mismatches:
            print(f"  {mismatch}")
    return 1 if any(result.mismatches for result in results.values()) else 0


if __name__ == "__main__":
    sys.exit(main())
