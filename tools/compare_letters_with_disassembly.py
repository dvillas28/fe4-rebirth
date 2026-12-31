#!/usr/bin/env python3
"""Compares the extracted letters of the original with the FE4 disassembly.

Usage: compare_letters_with_disassembly.py <disassembly folder>

Compares every pixel, every width and which letters get closer. It also compares what each Japanese
letter is with the reading of the disassembly, except for the ones in MISREAD, where it calls
another letter by the picture of this one. The disassembly also says which letters there have to be:
all of its readings but those in UNREAD. It draws its own English letters, so the
ones of Project Naga are read here again from the English ROM of the repository's root.
Exits with 1 if anything differs.

Needs Pillow.
"""

import json
import sys
from pathlib import Path

from PIL import Image

from compare_opening_with_disassembly import Letters
from compare_windows_with_disassembly import Disassembly

ROOT = Path(__file__).resolve().parents[1]
FOLDER = ROOT / "extracted/letters"
SIZE, COLUMNS = 16, 32
TONES = [None, (128, 128, 128, 255), (255, 255, 255, 255), (0, 0, 0, 255)]
ENGLISH_LETTERS, ENGLISH_WIDTHS, ENGLISH_CLOSER = 0x128000, 0x119971, 0x118686
ENGLISH_ALPHABET = (
    "ABCDEFGHIJKLMNOPQRSTUVWXYZabcdefghijklmnopqrstuvwxyz.,?!'-\"·:;()0123456789$%&*+/“”=[♪]~ß¡¿"
    "ÀÁÂÃÄÅÆÇÈÉÊËÌÍÎÏÑŒÒÓÔÕÖØÙÚÛÜÝŸàáâãäåæçèéêëìíîïñœòóôõöøùúûüýÿ")
ENGLISH_BLANK = 0xAF
# By the number of the glyph. The game never writes with these, so nothing says what they are but their picture.
MISREAD = {
    187: ("Ｆ", "𝑩"), 190: ("Ｉ", "𝑺"), 208: ("．", "，"),
    270: ("寺", "区"), 393: ("箱", "健"), 417: ("税", "即"), 533: ("港", "仰"), 552: ("域", "匹"), 587: ("枢", "蒼"), 654: ("電", "凡"),
    722: ("拐", "棒"), 800: ("勉", "比"), 813: ("溶", "閑"), 820: ("凍", "料"), 821: ("肌", "拝"), 849: ("複", "魅"), 873: ("貯", "射"),
    989: ("歯", "貌"), 1133: ("舌", "角"),
}
# The original has these glyphs. The disassembly adds others after them.
GLYPHS = 1218
# Those that the game does not read either: another set of capitals in bold, fractions and other blanks, kanji in bold, and four
# kanji whose picture is not enough to tell them apart from others. None of the texts has them.
UNREAD = {*range(219, 249), *range(251, 256), 841, 1009, 1010, 923, 959, 971, 992}
# The font of the menus: the two tiles of each sign, one above the other. It stands two pixels lower.
MENU_FONT = "gfx/build/C00A2B/gcHiraganaFont.2bpp.png"
SIGNS, DROP = {"％": (0xFF, 0x107), "＋": (0xFF, 0x11A), "／": (0xCD, 0xDD), "－": (0xFF, 0x109)}, 2


class Comparison:
    def __init__(self):
        self.compared, self.differences = 0, []

    def value(self, name, actual, expected):
        self.compared += 1
        if actual != expected:
            self.differences.append(f"{name}: {actual} instead of {expected}")

    def sheet(self, name, sheet, expected, closer):
        """Expected has the 256 color numbers and the width of each letter."""
        self.value(f"The letters in {name}", sorted(sheet["letters"]), sorted(expected))
        picture = Image.open(FOLDER / f"{sheet['picture']}.png").convert("RGBA")
        self.value(f"The size of {name}", picture.size, (COLUMNS * SIZE, -(-len(expected) // COLUMNS) * SIZE))
        for i, letter in enumerate(sheet["letters"]):
            if letter not in expected:
                continue
            left, top = i % COLUMNS * SIZE, i // COLUMNS * SIZE
            numbers, width = expected[letter]
            self.value(f"The width of {letter} in {name}", sheet["widths"][i], width)
            for at, pixel in enumerate(picture.crop((left, top, left + SIZE, top + SIZE)).getdata()):
                self.value(f"The pixel {at} of {letter} in {name}", pixel if pixel[3] else None, TONES[numbers[at]])
        found = {before + pair["next"] for pair in sheet["closer"] for before in pair["before"]}
        self.value(f"What gets closer in {name}", sorted(found), sorted(closer))
        return len(found)


def glyph(tiles, i):
    """The four tiles of a letter, whose lower half is a row of eight letters below."""
    first = i // 8 * 32 + i % 8 * 2
    return [tiles[first + tile] for tile in (0, 1, 16, 17)]


def numbers_of(tiles):
    """The pixels of a letter, by rows, from its four tiles."""
    return [number for y in range(SIZE) for side in (0, 1) for number in tiles[y // 8 * 2 + side][y % 8]]


def graphics(data):
    return [
        [[data[at + y * 2] >> 7 - x & 1 | (data[at + y * 2 + 1] >> 7 - x & 1) << 1 for x in range(8)] for y in range(8)]
        for at in range(0, len(data), 16)
    ]


def japanese(source, sheet, comparison):
    font = Letters(source)
    readings = (source.folder / "text/dialogue/DialogueFont.txt").read_text(encoding="utf-8").replace("\n", "\t").split("\t")
    signs, places = source.tiles(MENU_FONT), {}
    for i, reading in enumerate(readings[:GLYPHS]):
        if i in UNREAD:
            continue
        letter, other = MISREAD.get(i, (reading, reading))
        comparison.value(f"The reading of the glyph {i}", reading, other)
        # The disassembly calls some of the thin capitals by the letters of mathematics.
        places.setdefault(unwritten(letter), i)
    expected = {letter: (numbers_of(glyph(font.tiles, i)), font.widths[i]) for letter, i in places.items()}
    for letter, numbers in SIGNS.items():
        rows = [row + [0] * 8 for tile in numbers for row in signs[tile]]
        expected[letter] = [number for row in rows[DROP:] + [[0] * SIZE] * DROP for number in row], 8
    first = [letter for letter, i in places.items() if i < 240]
    closer = {a + b for a in first for b in first if font.gets_closer(places[a], places[b])}
    return comparison.sheet("Japanese", sheet, expected, closer)


def unwritten(letter):
    code = ord(letter[0]) if letter else 0
    # Bold italic and bold capitals of the mathematical alphabets.
    for start in (0x1D468, 0x1D400):
        if start <= code < start + 26:
            return chr(code - start + ord("Ａ"))
    return letter


def english(sheet, comparison):
    rom = (ROOT / "fe4_english.smc").read_bytes()
    rom = rom[len(rom) % 1024:]
    tiles = graphics(rom[ENGLISH_LETTERS:ENGLISH_LETTERS + 0x4000])
    expected = {}
    for letter, i in [*((letter, i) for i, letter in enumerate(ENGLISH_ALPHABET)), (" ", ENGLISH_BLANK)]:
        expected[letter] = numbers_of(glyph(tiles, i)), rom[ENGLISH_WIDTHS + i]
    # Three instructions that do nothing, in the place of the call that the Japanese one has.
    comparison.value("What puts the English letters closer", rom[ENGLISH_CLOSER:ENGLISH_CLOSER + 3], bytes([0xEA] * 3))
    comparison.sheet("English", sheet, expected, set())


def main():
    if len(sys.argv) != 2:
        sys.exit(__doc__)
    data = json.loads((FOLDER / "letters.json").read_text(encoding="utf-8"))
    comparison = Comparison()
    closer = japanese(Disassembly(Path(sys.argv[1])), data["japanese"], comparison)
    english(data["english"], comparison)
    if comparison.differences:
        print("\n".join(comparison.differences[:20]))
        sys.exit(f"{len(comparison.differences)} differences of {comparison.compared}.")
    print(f"{len(data['japanese']['letters'])} Japanese letters and {len(data['english']['letters'])} English ones, {closer} pairs that get closer: {comparison.compared} values, all the same.")


if __name__ == "__main__":
    main()
