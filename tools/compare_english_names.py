#!/usr/bin/env python3
"""Compares the extracted English names with the pictures and texts of the Project Naga ROM.

Usage: compare_english_names.py <English ROM> [extracted folder]

The extractor finds letters in each picture. This goes the other way: it draws
each extracted name with the ROM's font and compares every pixel with the picture
that the menus show. It follows the references of the English ROM's own records,
and shares nothing with the extractor on purpose. The font draws "I" and "l"
alike. Text confirms initials and names with a separate text entry. For other
characters, an interior lowercase l follows the positional convention only.
Exits with 1 if anything differs.
"""

import hashlib
import json
import sys
from pathlib import Path

ROM_SHA1 = "2b6eb74646a527ba293b0e004db3e0134a28dc6c"
FONT = 0x128000
ADVANCES = 0x119971
LETTERS = {chr(ord("A") + i): 0x10 + i for i in range(26)}
LETTERS |= {chr(ord("a") + i): 0x2A + i for i in range(26)}
LETTERS |= {".": 0x44, "'": 0x48, " ": 0xBF, "á": 0x89, "é": 0x91, "ö": 0x9E}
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

    pictures, texts = Comparison(), Comparison()
    for group, rows in data.items():
        compare_pictures(rom, group, rows, pictures)
        print(f"{group}: {len(rows)} names, {len({row.get('englishName') for row in rows})} different")
    compare_texts(rom, data["characters"], data["classes"], data["items"], texts)

    for name, result in (("pictures", pictures), ("texts", texts)):
        print(f"{name}: {result.count} checks, {len(result.mismatches)} mismatches")
        for mismatch in result.mismatches:
            print(f"  {mismatch}")
    return 1 if pictures.mismatches or texts.mismatches else 0


if __name__ == "__main__":
    sys.exit(main())
