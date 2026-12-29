#!/usr/bin/env python3
"""Compares the extracted title screen with the FE4 disassembly.

Usage: compare_title_with_disassembly.py <disassembly folder>

Builds the pictures of the Japanese title again from the disassembly's own graphics,
tile maps, sprites and colors, and compares all the pixels. It also compares the
fades, the path of the sword, the places of each part and when each thing happens.
The disassembly does not have the letters of the English ROM: only
compare_title_with_game.py compares them. Exits with 1 if anything differs.

Needs Pillow.
"""

import json
import re
import sys
from pathlib import Path

from compare_screens_with_disassembly import COLUMNS, LAYOUTS, draw_sprites, palettes
from compare_windows_with_disassembly import Comparison, Disassembly, draw, entry, numbered

TITLE = Path(__file__).resolve().parents[1] / "extracted/title"
GRAPHICS, DATA, TIMELINES = "gfx/build/E02EBD", "engine/title/title_data.asm", "engine/title/title_timelines.asm"
COLORS = "engine/battle_scene/data.asm"
# What the routines of the timelines show. The rest prepares something, or is of the scenes of the intro.
EVENTS = {
    "rlPlayTitleIntroSong2": "lastSong", "rlSetUpTitleIntroScene8": "letters", "rlTitleIntroScene8FlashAndReveal": "flash",
    "rlStartTitleIntroScene8BG1Scroll": "fall", "rlTitleIntroScene8StartPaletteEffect2": "subtitle", "rlStartTitleIntroScene8Sprite": "sword",
    "rlStartTitleLogoBG2Reveal": "background", "rlStartTitleLogoGlintScroll": "light", "rlAllowStartOnTitle": "acceptsStart",
    "rlStartTitleLogoBG3Drift": "shadow", "rlStartTitleFadeIn": "fadeIn", "rlEndTitleScreen": "end",
    **{f"rlStartTitleLogoSprite{i}": "stroke" for i in range(1, 12)},
}
LAST_SCENE = 0x1719
LETTERS, SUBTITLE, COPYRIGHT = 3, 2, 4


def signed(value, bits):
    return value - (1 << bits) if value >> bits - 1 & 1 else value


class Title:
    def __init__(self, source):
        self.source = source
        self.data = json.loads((TITLE / "title.json").read_text(encoding="utf-8"))
        self.comparison = Comparison()

    def words(self, name):
        data = (self.source.folder / GRAPHICS / f"{name}.bin").read_bytes()
        return [data[i] | data[i + 1] << 8 for i in range(0, len(data), 2)]

    def colors(self, label, count):
        return self.source.values(COLORS, label, count)

    def map(self, words, tiles, colors, wanted=None):
        """A picture of the whole map, or only of the tiles that are wanted."""
        cells = [entry(word) if wanted is None or wanted(i % COLUMNS, i // COLUMNS, word) else None for i, word in enumerate(words)]
        empty = [[None] * 8] * 8
        rows = []
        for start in range(0, len(cells), COLUMNS):
            blocks = [empty if cell is None else draw([[cell]], tiles, colors) for cell in cells[start:start + COLUMNS]]
            rows += [[pixel for block in blocks for pixel in block[y]] for y in range(8)]
        return rows

    def cut(self, part, rows):
        """Compares a part of the map and its place, which is that of the tiles that have something."""
        used = [(x // 8, y // 8) for y, row in enumerate(rows) for x, pixel in enumerate(row) if pixel is not None]
        left, top, right, bottom = (edge(cell[axis] for cell in used) for edge, axis in ((min, 0), (min, 1), (max, 0), (max, 1)))
        name = part["picture"]
        self.comparison.value(f"The place of {name}", (part["x"], part["y"]), (left * 8, top * 8))
        self.comparison.picture(TITLE, name, [row[left * 8:(right + 1) * 8] for row in rows[top * 8:(bottom + 1) * 8]])

    def letters(self):
        data = self.data["japanese"]
        tiles = numbered(0, self.source.tiles(f"{GRAPHICS}/g4bppcTitleSceneTilesF55B0E.4bpp.png"))
        colors = {
            0: [None] * 16, LETTERS: [None, *self.colors("aTitleScreenPalette1", 15)], SUBTITLE: [None, *self.colors("aTitleScreenPalette3", 15)],
            COPYRIGHT: [None, *self.colors("aTitleScreenPalette5", 8), *self.colors("aTitleScreenPalette6", 1)],
        }
        words = self.words("acTitleSceneTilemapF57599")
        # The trade mark is the only thing in these two tiles.
        marks = {(29, 15), (30, 15)}
        palette = lambda word: word >> 10 & 7
        self.cut(data["name"], self.map(words, tiles, colors, lambda x, y, word: palette(word) in (0, LETTERS) and (x, y) not in marks))
        self.cut(data["subtitle"], self.map(words, tiles, colors, lambda x, y, word: palette(word) == SUBTITLE))
        self.cut(data["tradeMark"], self.map(words, tiles, colors, lambda x, y, word: (x, y) in marks))
        self.cut(data["copyright"], self.map(words, tiles, colors, lambda x, y, word: palette(word) == COPYRIGHT))

        small = {**numbered(0, [[[0] * 8] * 8] * 0x20), **numbered(0x20, self.source.tiles(f"{GRAPHICS}/g2bppcTitleSceneTilesF57765.2bpp.png"))}
        own = [None, *self.colors("aTitleLogoGlintColors", 12), *self.colors("aTitleLogoPaletteE02753", 3)]
        light = self.words("acTitleSceneTilemapF57B55")
        halves = [self.map(light[i:i + 1024], small, [own[p:p + 4] for p in range(0, 16, 4)]) for i in (0, 1024)]
        self.comparison.picture(TITLE, data["light"], [left + right for left, right in zip(*halves, strict=True)])
        places = [{"x": -((0xF8 - 12 * i) % 512), "y": 0} for i in range(1, 33)]
        self.comparison.value("The places of the light", data["lightPlaces"], places)

        shadow = self.words("acTitleSceneTilemapF57C2D")
        for part, number, level in zip(data["shadows"], (3, 0), (None, 4), strict=True):
            self.cut(part, self.map(shadow, small, {i: [None, 0, None, None] for i in (0, 3)}, lambda x, y, word: palette(word) == number))
            self.comparison.value(f"The level of {part['picture']}", part.get("level"), level)
        self.comparison.value("The color of the shadow of the trade mark", own[1], 4 | 4 << 5 | 4 << 10)
        # It starts with 22 and ends with 6, and moves one pixel in both directions every four frames.
        self.comparison.value("The steps of the shadow", self.data["shadowSteps"], [{"x": i // 4, "y": i // 4, "level": 22 - i} for i in range(1, 17)])
        self.comparison.value("The last color of the shadow", own[13], 6 | 6 << 5 | 6 << 10)

    def sprite(self, frame):
        """The sprites of a frame, which the disassembly has as bytes."""
        text = self.source.text(DATA)
        labels = re.findall(r"\.word (_FAC1_\w+) - aTitleSpriteFrames", text)
        block = re.split(r"\n\s*\w+ ;", text.split(f"\n      {labels[frame]} ;")[1])[0]
        data = [int(value, 16) for line in block.splitlines() if ".byte" in line for value in re.findall(r"\$([0-9A-F]{2})", line)]
        found = []
        for i in range(2, 2 + 5 * (data[0] | data[1] << 8), 5):
            x, look = data[i] | data[i + 1] << 8, data[i + 3] | data[i + 4] << 8
            found.append((signed(x & 0x1FF, 9), signed(data[i + 2], 8), 16 if x & 0x8000 else 8, look & 0x1FF, look >> 9 & 7))
        return found

    def sprites(self):
        source = self.source
        tiles = numbered(0, source.tiles(f"{GRAPHICS}/g4bppcTitleSceneTilesF57E44.4bpp.png"))
        colors = {2: [None, *self.colors("aTitleScreenPalette4", 15)], 4: [None, *self.colors("aTitleScreenPalette6", 15)]}
        definitions = re.findall(r"TITLE_SPRITE aTitleSpriteStill(\d+), aTitleSpriteFrames, \$(\w+), \$(\w+)", source.text(DATA))
        flying, trail, sword, *strokes = [(int(number), signed(int(x, 16), 9), int(y, 16)) for number, x, y in definitions]
        self.comparison.value("How many strokes there are", len(self.data["strokes"]), len(strokes))
        entrance = self.data["entrance"]
        for part, (frame, x, y) in ((self.data["sword"], sword), (entrance["swordTrail"], (trail[0], *sword[1:])), *zip(self.data["strokes"], strokes)):
            found = self.sprite(frame)
            self.comparison.value(f"The place of {part['picture']}", (part["x"], part["y"]), (x + min(s[0] for s in found), y + min(s[1] for s in found)))
            self.comparison.picture(TITLE, part["picture"], draw_sprites(found, tiles, colors))

        steps = source.values(DATA, "aTitleSprite0Motion", 37)
        self.comparison.value("The end of the path of the sword", steps[-1], 0x80)
        x, y = self.data["sword"]["x"] - sword[1] + flying[1], self.data["sword"]["y"] - sword[2] + flying[2]
        path = [{"x": x + sum(steps[0:i:2]), "y": y + sum(steps[1:i:2])} for i in range(0, 37, 2)]
        self.comparison.value("The path of the sword", entrance["swordPath"], path)

    def background(self):
        source = self.source
        tiles = numbered(0, source.tiles("gfx/build/9C8000/g4bppcSaveMenuMainTiles.4bpp.png"))
        colors = palettes(source.values("data/palettes/SaveMenuPalettes.asm", "acSaveMenuPalettes", 128))
        self.comparison.picture(TITLE, "background", draw(source.grid(f"{LAYOUTS}/SaveMenuBG1.csv")[4:], tiles, colors))

    def times(self):
        for what, label in (("fadeIn", "aTitleFadeInBrightness"), ("fadeOut", "aTitleSceneFadeOutBrightness")):
            levels = self.fade(label)
            self.comparison.value(f"The levels of {what}", self.data[what], levels)
        for what, label in (("afterIntro", "aTitleIntroTimeline"), ("atOnce", "aTitleTimeline")):
            cues = [{"at": 0, "what": "introSong"}] if what == "afterIntro" else []
            for frame, routines in self.timeline(label):
                for routine in routines:
                    event = EVENTS.get(routine)
                    if what == "atOnce" or frame >= LAST_SCENE or event == "lastSong":
                        event = "fadeOut" if routine == "rlStartTitleSceneFadeOut" else event
                        cues += [{"at": frame, "what": "marks"}] if event == "light" and what == "afterIntro" else []
                        cues += [{"at": frame, "what": event}] if event else []
            self.comparison.value(f"What happens {what}", self.data[what], cues)
        effects = dict(re.findall(r"(aTitle\w+Effect\w*) ;[^\n]*\n(?:\s*;[^\n]*\n|\s*\n)*\s*PALETTE_EFFECT_VALUE\w* ([^\n]*)", self.source.text(DATA)))
        ticks = lambda label: int(effects[label].split(",")[4].strip(" $"), 16) + 1
        entrance = self.data["entrance"]
        for what, actual, label in (
            ("the name", entrance["lettersTicks"], "aTitleIntroScene8PaletteEffect1"), ("the flash", entrance["flashTicks"], "aTitleIntroScene8FlashPaletteEffect"),
            ("the subtitle", entrance["subtitleTicks"], "aTitleIntroScene8PaletteEffect2"), ("the letters that go away", self.data["exit"]["lettersTicks"], "aTitleFadeOutPaletteEffect0"),
            ("the sword that goes away", self.data["exit"]["spritesTicks"], "aTitleFadeOutPaletteEffect1"), ("the emblem that goes away", self.data["exit"]["spritesTicks"], "aTitleFadeOutPaletteEffect2"),
        ):
            self.comparison.value(f"How fast {what} changes", actual, ticks(label))
        self.comparison.value("How long the title takes to go away", self.data["exit"]["ticks"], self.timeline("aTitleFadeOutTimeline")[-1][0])

    def fade(self, label):
        levels = []
        while 0xFF not in levels:
            levels = self.source.values(DATA, label, len(levels) + 1)
        return [level & 15 for level in levels[:-1]]

    def timeline(self, label):
        """The routines of each entry. One entry runs per frame at most, so those out of order wait."""
        block = self.source.text(TIMELINES).split(f"{label} ;")[1].split("TITLE_TIMELINE_END")[0]
        now, entries = -1, []
        for part in block.split("TITLE_TIMELINE_AT $")[1:]:
            now = max(now + 1, int(part[:4], 16))
            entries.append((now, re.findall(r"TITLE_TIMELINE_(?:SLOT|CALL) \d+, (\w+)", part)))
        return entries


def main():
    if len(sys.argv) != 2:
        sys.exit(__doc__)
    title = Title(Disassembly(Path(sys.argv[1])))
    title.letters()
    title.sprites()
    title.background()
    title.times()
    comparison = title.comparison
    left = sorted(name for name in title.data["pictures"] if TITLE / f"{name}.png" not in comparison.seen and not name.endswith("-english"))
    if left:
        sys.exit(f"These were not compared: {', '.join(left)}.")
    print(f"{len(comparison.seen)} pictures, {comparison.pixels} pixels and {comparison.values} other values. No differences. Those of the English ROM are only compared with the game.")


if __name__ == "__main__":
    main()
