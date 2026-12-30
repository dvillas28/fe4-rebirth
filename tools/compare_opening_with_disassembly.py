#!/usr/bin/env python3
"""Compares the extracted history of Jugdral and card of the chapter with the FE4 disassembly.

Usage: compare_opening_with_disassembly.py <disassembly folder>

Builds the pictures again from the disassembly's own graphics, tile maps, texts,
letters and colors, and compares all the pixels. It also compares all the values of
opening.json that come from the Japanese ROM: what each line says, the places and the
times, how the texture waves, where the letters come from, and how the colors fade,
following step by step the division of the original. The disassembly has another
translation, so compare_opening_with_game.py and compare_english_names.py compare the
English pictures and texts. Exits with 1 if anything differs.

Needs Pillow.
"""

import json
import re
import sys
from pathlib import Path

from compare_screens_with_disassembly import LAYOUTS, palettes
from compare_windows_with_disassembly import Comparison, Disassembly, draw, entry, numbered

OPENING = Path(__file__).resolve().parents[1] / "extracted/opening"
HISTORY, CARD = "engine/save/jugdral_history.asm", "engine/worldmap/chapter_intro.asm"
SAVE, SAVE_COLORS = "engine/save/save_menu.asm", "data/palettes/SaveMenuPalettes.asm"
COLORS, CARD_COLORS = "engine/core/graphics/palettes.asm", "aChapterIntroAndUIBGPalettes"
WIDTH, HEIGHT, ROW, BRIGHTEST, MOST = 256, 224, 16, 15, 31
LETTERS_PER_PAGE = 240
BLANK = 0x3F
SPACE = "　"
# A blank of one pixel in the middle of a word.
THIN = "⅛"


def signed(word):
    return word - 0x10000 if word & 0x8000 else word


class Letters:
    """The font of the dialogues: its letters, how wide they are, and which ones get closer to the next one."""

    def __init__(self, source):
        folder = "data/dialogue"
        self.numbers = {letter: i for i, letter in enumerate(
            letter for line in source.text("text/dialogue/DialogueFont.txt").splitlines() for letter in line.split("\t"))}
        self.tiles = [tile for name in ("DialogueFont", "DialogueFont2", "DialogueFont3") for tile in source.tiles(f"gfx/fonts/{name}.2bpp.png")]
        self.widths = self.numbers_in(source.text(f"{folder}/DialogueFontWidth.asm"))
        self.closer = self.numbers_in(source.text(f"{folder}/DialogueAdjustPriorCharacterWidth.asm"))
        lists, table = source.text(f"{folder}/DialogueCustomWidthAdjust.asm").split("aDialogueCustomWidthAdjustTable ;")
        self.bytes, self.starts = [], {}
        for line in lists.splitlines():
            if name := re.match(r"(aDialogueCustomWidth\w+)", line):
                self.starts[name.group(1)] = len(self.bytes)
            elif value := re.match(r"\s*\.(byte|word) \$(\w+)", line):
                number = int(value.group(2), 16)
                self.bytes += [number] if value.group(1) == "byte" else [number & 0xFF, number >> 8]
        self.lists = re.findall(r"\.word <>(\w+)", table)

    @staticmethod
    def numbers_in(text):
        return [int(value, 16) for value in re.findall(r"\.byte \$(\w+)", text)]

    def gets_closer(self, letter, following):
        """Only those of the first page."""
        if following is None or max(letter, following) >= LETTERS_PER_PAGE:
            return False
        if self.closer[following]:
            return True
        i = self.starts[self.lists[following]]
        # The lists go on until the first word $0200.
        while self.bytes[i:i + 2] != [0, 2]:
            if self.bytes[i] == letter + 0x10:
                return True
            i += 1
        return False

    def tiles_of(self, number):
        """The four of a letter: the two of above and the two of below."""
        first = number // 8 * 32 + number % 8 * 2
        return [self.tiles[first + i] for i in (0, 1, 16, 17)]

    def draw(self, text):
        numbers = [self.numbers[letter] for letter in text]
        pixels, left = {}, 0
        for number, following in zip(numbers, [*numbers[1:], None]):
            tiles = self.tiles_of(number)
            for y in range(ROW):
                for x in range(ROW):
                    value = tiles[y // 8 * 2 + x // 8][y % 8][x % 8]
                    pixels[left + x, y] = pixels.get((left + x, y), 0) | value
            left += self.widths[number] - self.gets_closer(number, following)
        return {place: value for place, value in pixels.items() if value}


class Opening:
    def __init__(self, source):
        self.source = source
        self.data = json.loads((OPENING / "opening.json").read_text(encoding="utf-8"))
        self.comparison = Comparison()

    def code(self, path, routine):
        """The numbers of a routine, in order."""
        block = self.source.text(path).split(f"      {routine} ;")[1].split(".databank 0")[0]
        # The first part of what depends on the language is that of the Japanese one.
        block = re.sub(r"\.if LANG == \"jpn\"(.*?)\.else.*?\.endif", r"\1", block, flags=re.DOTALL)
        return [int(value, 16) for value in re.findall(r"#\$([0-9A-F]+)\b", block)]

    def history(self):
        source, data, compare = self.source, self.data["history"], self.comparison
        colors = palettes(source.values(SAVE_COLORS, "acSaveMenuPalettes", 128))
        tiles = numbered(0, source.tiles("gfx/build/9C8000/g4bppcSaveMenuMainTiles.4bpp.png"))
        block = source.text(HISTORY).split("aJugdralHistoryEntries ;")[1].split(".else")[1].split(".endif")[0]
        entries = re.findall(r"\.word \$(\w+), \$(\w+), (\S+)", block)
        end = next(i for i, (row, *_) in enumerate(entries) if row == "FFFF")
        rows = source.values(HISTORY, "aJugdralHistoryBG2Rows", 640)
        grid = source.grid(f"{LAYOUTS}/SaveMenuBG1.csv")[4:]
        for row, *_ in entries[:end]:
            first = int(row, 16) * 64
            grid += [[entry(word) for word in rows[start:start + 32]] for start in (first, first + 32)]
        paper = draw(grid, tiles, colors)
        compare.picture(OPENING, data["paper"]["name"], paper)
        compare.value("Which parts of the paper repeat", [data["paper"]["columns"], data["paper"]["rows"][0]], [[], {"first": HEIGHT, "last": 920, "size": 64}])
        for part in data["paper"]["rows"]:
            for start in range(part["first"], part["last"] + 1, 8):
                compare.value(f"The seam of the paper in {start}", paper[start:start + 8], paper[start + part["size"]:start + part["size"] + 8])

        clouds = {4: source.values(HISTORY, "aJugdralHistoryBackgroundColors", 16)}
        compare.picture(OPENING, data["clouds"], draw(source.grid(f"{LAYOUTS}/SaveMenuBG2.csv"), tiles, clouds))
        self.text(data["japanese"], entries[:end])

        setup, scroll = self.code(HISTORY, "rsJugdralHistorySetup"), self.code(HISTORY, "rlScrollJugdralHistory")
        compare.value("The song", data["song"], setup[-1])
        compare.value("How long the paper waits", data["startTicks"], self.code(HISTORY, "rsJugdralHistoryFirstLine")[0])
        compare.value("How long the end stays", data["holdTicks"], self.code(HISTORY, "rsJugdralHistoryScroll")[-1])
        compare.value("How often the paper moves", data["scrollTicks"], scroll[1] + 1)
        compare.value("How often the clouds move", data["cloudTicks"], 1)
        compare.value("How far the paper goes", data["scrollPixels"], end * ROW - 1)

    def text(self, data, entries):
        source, letters = self.source, Letters(self.source)
        texts = {}
        for name, year, text in re.findall(r"^(\w+)[ \t]+(\d*)[ \t]*\|(.*)\|", source.text("text/JugdralHistory.txt"), re.MULTILINE):
            texts["aJugdralHistory" + ("HeadingText" if name == "Heading" else name)] = (int(year or 0), re.sub(r"\{\w+\}", "", text))
        menu = source.tiles("gfx/build/C00A2B/gcHiraganaFont.2bpp.png")[0x1200 // 16:]
        colors = [None, *source.values(HISTORY, "aJugdralHistoryTextColors", 3, skip=1)]
        side = int(re.search(r"lda #\$(\w+)\s+sta wBufferBG3HOFS\n", source.text(SAVE).split("rsSetSaveMenuScreenRegisters ;")[1]).group(1), 16)

        def added(routine):
            """What a routine adds to the place where the line starts, which are two bytes for each tile."""
            block = source.text(HISTORY).split(f"      {routine} ;")[1].split(".databank 0")[0]
            return [int(value, 16) for value in re.findall(r"adc #\$00(\w+)", block)]

        year_left, title_left = added("rsJugdralHistoryDrawYear")[0], next(value for value in added("rsJugdralHistoryDrawYear") if value == 8)
        text_left = added("rsJugdralHistoryStartText")[0]
        columns = year_left, year_left + title_left
        rows = [[None] * WIDTH for _ in range(HEIGHT + len(entries) * ROW)]
        lines = []

        def put(pixels, left, top):
            for (x, y), value in pixels.items():
                rows[top + y][left + x] = colors[value]
            return left + min(x for x, _ in pixels)

        def menu_letters(codes):
            found = {}
            for i, code in enumerate(codes):
                if code != BLANK:
                    first = (code >> 4) * 32 + (code & 15)
                    found |= {(i * 8 + x, half * 8 + y): menu[first + half * 16][y][x] for half in (0, 1) for y in range(8) for x in range(8)}
            return {place: value for place, value in found.items() if value}

        for i, (_, year, text) in enumerate(entries):
            top, year = HEIGHT + i * ROW, int(year, 16)
            if year == 0xFF:
                words = source.values(HISTORY, "aJugdralHistoryEraTiles", 9)
                codes = [byte for word in words for byte in (word & 0xFF, word >> 8)]
                x = put(menu_letters(codes), columns[1] // 2 * 8 - side, top)
                lines.append({"x": x, "y": top, "text": "".join(" " if code == BLANK else chr(ord("A") + code - 10) for code in codes)})
            elif text.startswith("<>"):
                said, words = texts[text[2:]]
                self.comparison.value(f"The year of {text}", said, year)
                if year:
                    put(menu_letters([int(digit) for digit in f"{year:03}"]), columns[0] // 2 * 8 - side, top)
                x = put(letters.draw(words), text_left // 2 * 8 - side, top)
                lines.append({"x": x, "y": top, **({"year": year} if year else {}), "text": words.strip(SPACE).replace(THIN, "")})
        self.comparison.picture(OPENING, data["picture"], rows)
        self.comparison.value("How many lines the history has", len(data["lines"]), len(lines))
        for actual, expected in zip(data["lines"], lines):
            self.comparison.value(f"The line at {expected['y']}", actual, expected)

    def card(self):
        source, data, compare = self.source, self.data["card"], self.comparison
        colors = palettes(source.values(COLORS, CARD_COLORS, 128))
        compare.value("The background", data["background"], dict(zip(("red", "green", "blue"), (colors[0][0] >> shift & 31 for shift in (0, 5, 10)))))
        colors[7] = colors[6]
        texture = numbered(0, source.tiles("gfx/build/DD0000/g4bppcReviveScreenTiles.4bpp.png"))
        compare.picture(OPENING, data["texture"], draw(source.grid(f"{LAYOUTS}/ReviveScreenBG2.csv"), texture, colors))

        tiles = numbered(0, source.tiles("gfx/build/DD0000/g4bppcChapterIntroBG1Tiles.4bpp.png"))
        names = source.grid(f"{LAYOUTS}/ChapterIntroBanners.csv")
        songs, holds = source.values(CARD, "aChapterIntroSongs", 12), source.values(CARD, "aChapterIntroHoldFrames", 12)
        compare.value("The chapters", [card["chapter"] for card in data["chapters"]], [0])
        for card in data["chapters"]:
            number, name = card["chapter"], card["japanese"]
            compare.value("The song of the card", card.get("song", 0), songs[number])
            compare.value("How long the card stays", card["holdTicks"], holds[number])
            routine = ("Prologue", *(f"Chapter{i:02}" for i in range(1, 11)), "ChapterFinal")[number]
            size, _, to = [int(value, 16) for value in re.search(
                r"structDMAToVRAM \S+, \$(\w+), \$(\w+), \$(\w+)", source.text(CARD).split(f"      rsDMA{routine}TitleGraphic ;")[1]).groups()]
            count, top = size // 64, (to - 0xA000) // 64
            rows = draw(names[number * count:(number + 1) * count], tiles, colors)
            used = [(x // 8, y // 8) for y, row in enumerate(rows) for x, pixel in enumerate(row) if pixel is not None]
            (left, right), (first, last) = ((min(cells), max(cells) + 1) for cells in zip(*used))
            compare.value("The place of the name", (name["x"], name["y"]), (left * 8, (top + first) * 8))
            compare.picture(OPENING, name["picture"], [row[left * 8:right * 8] for row in rows[first * 8:last * 8]])

        waves = source.values(CARD, "aChapterIntroWaveOffsets", 24)
        slides = [signed(value) for value in source.values(CARD, "aChapterIntroTitleSlideOffsets", 24)]
        plain, still = (
            int(re.search(r"lda #\$(\w\w)\s+sta aChapterIntro", source.text(CARD).split(f"      {routine} ;")[1]).group(1), 16)
            for routine in ("rlFillChapterIntroBG2VOFSTable", "rlFillChapterIntroBG1HOFSTable"))
        lines = [
            {"wave": waves[min(y - plain, 23)] if y >= plain else 0, "slide": -slides[min(y - still, 23)] if y >= still else 0} for y in range(HEIGHT)]
        compare.value("How many lines the card has", len(data["lines"]), HEIGHT)
        for y, (actual, expected) in enumerate(zip(data["lines"], lines)):
            compare.value(f"The line {y} of the card", actual, expected)
        compare.value("How often the texture goes up", data["textureTicks"], 2)
        self.fades()

    def fades(self):
        """Runs the routines of the original, which count frames, for each of the values that a channel can have."""
        begin = self.code(CARD, "rsChapterIntroBegin")
        interval, steps = begin[begin.index(1) + 2], next(value for value in begin if value == 0x44)
        brighten = self.code(CARD, "rsChapterIntroBrighten")[0]
        values, brightness, levels, shades = [0] * 32, 0, [], []
        fade, phase, step, ended = 0, 0, 0, False
        while not ended:
            if levels:
                if phase == brighten and brightness < BRIGHTEST:
                    phase, brightness = 0, brightness + 1
                if fade == interval:
                    fade, step, values, ended = 0, step + 1, *self.fade_step(values, range(32), step, steps)
                    if ended:
                        break
            levels.append(brightness)
            shades.append(values)
            fade, phase = fade + 1, phase + 1
        self.fade("fadeIn", levels, shades)

        darken, interval = self.code(CARD, "rsChapterIntroDarken")[0], self.code(CARD, "rsChapterIntroDarken")[-2]
        steps = next(value for value in self.code(CARD, "rlChapterIntroHold") if value == 0x5F)
        values, levels, shades, fade, phase, step = list(range(32)), [], [], 0, 0, 0
        while True:
            if levels:
                if phase == darken:
                    phase, brightness = 0, brightness - 1
                if brightness == 0:
                    break
                if fade == interval:
                    values, _ = self.fade_step(values, [0] * 32, step, steps)
                    fade, step = 0, step + 1
            levels.append(brightness)
            shades.append(values)
            fade, phase = fade + 1, phase + 1
        self.fade("fadeOut", levels, shades)

    def fade(self, name, levels, shades):
        data = self.data["card"][name]
        self.comparison.value(f"The brightness of {name}", data["brightness"], levels)
        self.comparison.value(f"The letters of {name}", [[max(0, value - shade) for value in range(32)] for shade in data["shade"]], shades)

    @staticmethod
    def fade_step(values, targets, step, steps):
        """What is left, divided by the steps that are left, in a number with eight bits of fraction."""
        if step > steps + 1:
            return values, True
        if step == 0:
            return values, False
        if step == steps + 1:
            return list(targets), False
        found = []
        for value, target in zip(values, targets):
            part = (abs(target - value) << 8) // (steps - step + 1)
            found.append((value << 8) + (part if target >= value else -part) >> 8 & 0xFF)
        return found, False


def main():
    if len(sys.argv) != 2:
        sys.exit(__doc__)
    opening = Opening(Disassembly(Path(sys.argv[1])))
    opening.history()
    opening.card()
    comparison = opening.comparison
    left = sorted(name for name in opening.data["pictures"] if OPENING / f"{name}.png" not in comparison.seen and not name.endswith("-english"))
    if left:
        sys.exit(f"These were not compared: {', '.join(left)}.")
    print(f"{len(comparison.seen)} pictures, {comparison.pixels} pixels and {comparison.values} other values. No differences.")


if __name__ == "__main__":
    main()
