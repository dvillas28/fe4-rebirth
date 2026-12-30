#!/usr/bin/env python3
"""Compares the extracted map of the continent with the FE4 disassembly.

Usage: compare_world_map_with_disassembly.py <disassembly folder>

Builds every picture again from the disassembly's own graphics, tile maps and colors, and
compares all the pixels. It also compares all the values of world-map.json: which regions and
markers the narration uses, the pieces and the shadow of each marker, the levels of the light,
the edges, the box and all the times, and the letters of the narration, with how wide they are
and which ones get closer. The disassembly draws its own English map, so that one
is built from the English ROM of the repository's root, and so are the English letters. Exits with 1 if anything differs.

Needs Pillow.
"""

import csv
import json
import re
import sys
from pathlib import Path

from compare_opening_with_disassembly import Letters
from compare_windows_with_disassembly import Comparison, Disassembly, draw, entry, numbered, widen

ROOT = Path(__file__).resolve().parents[1]
FOLDER = ROOT / "extracted/world-map"
STREAMS, ENGINE = "gfx/build/D05673", "engine/worldmap"
MAP, MARKERS, PORTRAITS, LIGHT = (f"{ENGINE}/{name}.asm" for name in ("world_map", "markers", "portraits", "highlight"))
# Where Project Naga has its map: the graphics, which square goes in each place, and the tiles of each square.
ENGLISH = (0x410010, 0x414EC0, 0x413800)
COLUMNS, SQUARES = 32, 64
# Its letters, how wide they are, and what it leaves of the code that puts some of them closer, all as places of the file.
ENGLISH_LETTERS, ENGLISH_WIDTHS, ENGLISH_CLOSER = 0x128000, 0x119971, 0x118686
ENGLISH_ALPHABET = "ABCDEFGHIJKLMNOPQRSTUVWXYZabcdefghijklmnopqrstuvwxyz.,?!'-\"·:;()0123456789$%&*+/"
ENGLISH_BLANK = 0xAF
LETTER = 16
OWN_COLORS = {1: "red", 2: "blue"}
SHADOWS = {"rsWorldMapMarkerShadowLoadBluePalette": ("shadow-red", "aWorldMapMarkerShadowBluePalette"),
           "rsWorldMapMarkerShadowLoadRedPalette": ("shadow-blue", "aWorldMapMarkerShadowRedPalette")}


def words(data):
    return [data[i] | data[i + 1] << 8 for i in range(0, len(data), 2)]


def graphics(data, bits):
    """Tiles of eight by eight numbers."""
    size = bits * 8
    return [
        [[sum((data[start + (bit // 2) * 16 + y * 2 + bit % 2] >> 7 - x & 1) << bit for bit in range(bits)) for x in range(8)] for y in range(8)]
        for start in range(0, len(data) // size * size, size)
    ]


def rows_of(cells, columns):
    return [cells[i:i + columns] for i in range(0, len(cells), columns)]


class WorldMap:
    def __init__(self, folder):
        sys.path.insert(0, str(folder / "tools"))
        import decompress
        self.unpack = lambda data, address: bytes(decompress.decompress(data, address)[0])
        self.source = Disassembly(folder)
        self.data = json.loads((FOLDER / "world-map.json").read_text(encoding="utf-8"))
        self.narration = json.loads((ROOT / "extracted/chapters/prologue-narration.json").read_text(encoding="utf-8"))["steps"]
        self.comparison = Comparison()
        # The table of the first colors goes on in the two after it.
        blue = self.source.text(MARKERS).split("aWorldMapMarkerShadowBluePalette ;")[1].split("aWorldMapMarkerShadowRedPalette ;")[0]
        japanese = re.sub(r"\.else.*?\.endif", "", blue, flags=re.S)
        middle = [int(value, 16) for value in re.findall(r"\$([0-9A-F]{4})\b", "\n".join(line for line in japanese.splitlines() if ".word" in line))]
        self.colors = [*self.source.values(MARKERS, "aWorldMapPartialBGPalettes", 24), *middle, *self.source.values(MARKERS, "aWorldMapMarkerShadowRedPalette", 168)]
        assert len(self.colors) == 256

    def stream(self, name):
        data = (self.source.folder / STREAMS / f"{name}.comp").read_bytes()
        # Its routine reads by address, and a stream of its own can be at the start of any bank.
        return self.unpack(data + bytes(4), 0xC00000)

    def palettes(self, first=0, size=16):
        return [self.colors[first + i:first + i + size] for i in range(0, 128, size)]

    def compare(self):
        self.maps()
        self.lines()
        self.light()
        self.markers()
        self.box()
        self.times()
        self.letters()
        value = self.comparison.value
        value("The list of pictures", sorted([*self.data["pictures"], "letters", "letters-english"]), sorted(path.stem for path in self.comparison.seen))
        value("The files", sorted(path.stem for path in FOLDER.glob("*.png")), sorted([*self.data["pictures"], "letters", "letters-english"]))

    def maps(self):
        self.whole_map(self.data["map"], *(self.stream(name) for name in ("gcWorldMapTiles.4bpp", "gcWorldMapTilemap.bin", "gcWorldMapTileset.bin")))
        rom = (ROOT / "fe4_english.smc").read_bytes()
        rom = rom[len(rom) % 1024:]
        # The routine of the disassembly does not know the banks that the translation adds, but they are like the first ones.
        self.whole_map(self.data["englishMap"], *(self.unpack(rom[0x400000:], address) for address in ENGLISH))

    def whole_map(self, name, tiles, places, squares):
        places, squares = words(places), words(squares)
        cells = []
        for row in range(SQUARES * 2):
            cells.append([entry(squares[places[row // 2 * SQUARES + column // 2] * 4 + column % 2 * 2 + row % 2]) for column in range(SQUARES * 2)])
        picture = draw(cells, numbered(0, graphics(tiles, 4)), self.palettes())
        self.comparison.picture(FOLDER, name, picture)

    def raw(self, name):
        return words((self.source.folder / f"gfx/build/ui/tilemaps/{name}.bin").read_bytes())

    def lines(self):
        cells = [entry(word) for word in self.raw("WorldMapTilemap")]
        drawn = draw(rows_of(cells, COLUMNS), numbered(0, graphics(self.stream("acWorldMapData4000.bin"), 2)), self.palettes(size=4))
        # The screen subtracts these from what is left of dividing the place of the map.
        left = int(re.search(r"and #\$000F\s+sec\s+sbc #\$(\w+)", self.source.text(MAP).split("rlWorldMapUpkeep ;")[1]).group(1), 16)
        self.comparison.picture(FOLDER, self.data["lines"], [[row[(x - left) % 256] for x in range(16)] for row in drawn])

    def used(self):
        """The regions and markers of the narration, whose own comparison is that of compare_narration_with_disassembly.py."""
        regions, markers = set(), set()
        for step in self.narration:
            cues = [cue for language in step.get("text", {}).values() for cue in language]
            regions |= {part["region"] for part in (step, *cues) if "region" in part}
            markers |= {cue["marker"] for cue in cues if cue["cue"] == "showMarker"}
        return regions, sorted(markers)

    def overlay(self, name, colors):
        tiles = numbered(0, graphics(self.stream("g4bppcWorldMapOverlayTiles.4bpp"), 4))
        cells = rows_of([entry(word) for word in words(self.stream(f"{name}.bin"))], COLUMNS)
        return draw(cells, tiles, [[None] * 16, colors])

    def light(self):
        levels = self.source.values(PORTRAITS, "aWorldMapHighlightFadeColors", 48)
        code = self.source.text(PORTRAITS)
        count = int(re.search(r"cmp #(\d+)", code.split("rlProcWorldMapFadeInHighlightColorCycle ;")[1]).group(1))
        self.comparison.value("The levels of the light", self.data["light"]["levels"], levels[:count])
        rows = [row[1] for row in csv.reader(self.source.text("data/worldmap/WorldMapHighlights.csv").splitlines()[1:])]
        found = {}
        for routine in rows:
            name = routine.removeprefix("rsDecompress").removesuffix("MapHighlight")
            found[name[0].lower() + name[1:]] = name
        self.comparison.value("The regions", {region["region"] for region in self.data["regions"]}, self.used()[0])
        for region in self.data["regions"]:
            drawn = self.overlay(f"a{found[region['region']]}MapHighlightTilemap", [None, levels[count - 1]] + [None] * 14)
            self.comparison.picture(FOLDER, region["picture"], drawn[:21 * 8])

    def markers(self):
        code = self.source.text(MARKERS)
        names = [row[1] for row in csv.reader(self.source.text("data/worldmap/WorldMapMarkerSprites.csv").splitlines()[1:])]
        shadows = re.findall(r"\.word <>(\w+)", code.split("aWorldMapMarkerShadowPalettes ;")[1].split("rsWorldMapMarkerShadowLoadRedPalette ;")[0])
        across, down = (
            [int(value) for value in re.findall(r"\.sint (-?\d+)", code.split(f"aWorldMapMarkerShadow{axis}OFS ;")[1].split("\n      r")[0].split("\n      a")[0])]
            for axis in "HV"
        )
        self.comparison.value("The markers", [marker["marker"] for marker in self.data["markers"]], self.used()[1])
        for marker in self.data["markers"]:
            number = marker["marker"]
            block = code.split(f"      {names[number]} ;")[1].split(".structSpriteArray")[0]
            pieces = []
            for x, y, size, tile, palette, flip_x, flip_y in re.findall(
                    r"\[\[\(\s*(-?\d+),\s*(-?\d+)\), \$21, (\w+), \$(\w+), 3, (\d), (\w+), (\w+)\]\]", block):
                assert size == "SpriteLarge" and flip_x == flip_y
                kind = {0: "step", 2: "castle"}[int(tile, 16)]
                pieces.append({"picture": f"marker-{kind}-{OWN_COLORS[int(palette)]}", "x": int(x), "y": int(y), "flipped": flip_x == "true"})
            self.comparison.value(f"The pieces of the marker {number}", marker["pieces"], pieces)
            shadow = SHADOWS.get(shadows[number])
            place = {"picture": shadow[0], "x": -across[number], "y": -down[number]} if shadow else None
            self.comparison.value(f"The shadow of the marker {number}", marker.get("shadow"), place)
        for name, label in SHADOWS.values():
            drawn = self.overlay("aWorldMapMarkerShadowTilemap", [None] * 8 + self.source.values(MARKERS, label, 5) + [None] * 3)
            self.comparison.value(f"What {name} has outside of its picture", {pixel for y, row in enumerate(drawn) for pixel in row[32 if y < 32 else 0:]}, {None})
            self.comparison.picture(FOLDER, name, [row[:32] for row in drawn[:32]])

        self.tiles = numbered(0, graphics(self.stream("acWorldMapBG3Tilemap.bin"), 4))
        for palette, name in OWN_COLORS.items():
            colors = self.sprite_colors(palette)
            shining = self.source.values(MAP, f"aWorldMapSpriteColorCycle{palette}", self.data["markerTimes"]["colors"])
            strips = [self.square(2, [*colors[:5], color, *colors[6:]]) for color in shining]
            self.comparison.picture(FOLDER, f"marker-castle-{name}", [[pixel for strip in strips for pixel in strip[y]] for y in range(16)])
            # The steps do not have the color that changes.
            self.comparison.picture(FOLDER, f"marker-step-{name}", self.square(0, [*colors[:5], None, *colors[6:]]))

    def sprite_colors(self, palette):
        return self.colors[128 + palette * 16:144 + palette * 16]

    def square(self, tile, colors):
        return draw([[(tile + row * 16 + column, 0, False, False) for column in (0, 1)] for row in (0, 1)], self.tiles, [colors])

    def number(self, path, routine, pattern):
        """A number in the code of a routine, in the base that it uses there."""
        code = self.source.text(path).split(f"      {routine} ;")[1].split("\n        rtl\n\n        .databank")[0]
        found = re.search(pattern, code)
        if not found:
            sys.exit(f"{path} does not have what is expected in {routine}. Check that the disassembly is at the commit that the skill says.")
        return int(found.group(1)[1:], 16) if found.group(1).startswith("$") else int(found.group(1))

    def box(self):
        box = self.data["box"]
        drawn = draw(rows_of([entry(word) for word in self.raw("WorldMapDataD97940")], COLUMNS),
                     numbered(0, graphics(self.stream("g4bppcWorldMapOverlayTiles.4bpp"), 4)), self.palettes())
        used = [(x, y) for y, row in enumerate(drawn) for x, pixel in enumerate(row) if pixel is not None]
        left, right = min(x for x, _ in used), max(x for x, _ in used) + 1
        top, bottom = min(y for _, y in used), max(y for _, y in used) + 1
        self.comparison.picture(FOLDER, box["picture"], [row[left:right] for row in drawn[top:bottom]])
        # Its map of tiles goes 21 rows after the start of that of the panel: $9D40 and $9800, in bytes.
        place = int(re.search(r"gWorldMapDataD97940, \$01C0, \$80, \$(\w+)", self.source.text(MAP)).group(1), 16)
        self.comparison.value("The place of the box", (box["x"], box["y"]), (left, (place - 0x9800) // 64 * 8 + top))
        text = self.number("engine/events/event_commands.asm", "rlInitWorldMapDialogueSlot", r"lda #(\$1\w+)\n\s*sta wR1")
        self.comparison.value("The place of the text", (box["textX"], box["textY"], box["lineHeight"]), ((text & 0xFF) // 2 * 8, (text >> 8) * 8, 16))
        self.comparison.value("The speed of the text", box["letterTicks"], self.number(
            "engine/events/event_commands.asm", "rlInitWorldMapDialogueSlot", r"lda #(\d+)\n\s*sta aDialogue.wTextSpeed"))
        colors = ["#" + "".join(f"{widen(color >> shift):02x}" for shift in (0, 5, 10)) for color in self.colors[1:4]]
        self.comparison.value("The colors of the text", box["text"], dict(zip(("name", "soft", "stroke", "outline"), ("narration", *colors))))
        code = self.source.text(MAP).split("rlWorldMapRunFrame ;")[1]
        x, y = (int(value, 16) for value in re.search(r"lda #\$(\w+)\s+sta wR0\s+lda #\$(\w+)\s+sta wR1", code).groups())
        cycle = self.source.text("engine/dialogue/dialogue.asm").split("rlRunDialogueCycle ;")[1]
        ticks, dark = re.search(r"ldx #DialogueStatusCaretLight.*?and #\$(\w+)\s+cmp #(\d+)", cycle, re.S).groups()
        self.comparison.value("The arrow", box["next"], {"bright": "next-bright", "dark": "next-dark", "x": x, "y": y, "ticks": int(ticks, 16) + 1, "darkTicks": int(dark)})
        arrows = self.source.text("engine/castle/conversation.asm")
        for name, label in (("next-bright", "aDialogueAPressArrowFrame0Sprite"), ("next-dark", "aDialogueAPressArrowFrame1Sprite")):
            tile = int(re.search(rf"{label} ;.*?SpriteLarge, \$(\w+)", arrows, re.S).group(1), 16)
            self.comparison.picture(FOLDER, name, self.square(tile, self.sprite_colors(0)))

    def times(self):
        value, number = self.comparison.value, self.number
        period = r"and #(\$\w+)\s+bne"
        marker = {
            "pieceTicks": number(MARKERS, "rsHandleWorldMapMarkersEffect", period) + 1,
            "colors": 16, "colorTicks": 4,
            "shadowSteps": number(MARKERS, "rlProcWorldMapMarkerShadowFadeInCycle", r"lda #(\d+)\s+sta aPaletteFading.wMaxSteps"),
            "shadowInTicks": number(MARKERS, "rlProcWorldMapMarkerShadowFadeInCycle", period) + 1,
            "shadowOutTicks": number(MARKERS, "rlProcWorldMapMarkerShadowFadeOutCycle", period) + 1,
        }
        value("The bits of the colors that shine", number(MAP, "rsCycleWorldMapSpriteColors", r"and #(\$\w+)"), (marker["colors"] - 1) * marker["colorTicks"])
        value("The times of the markers", self.data["markerTimes"], marker)
        value("The time of the light", self.data["light"]["ticks"], number(PORTRAITS, "rlProcWorldMapFadeInHighlightColorCycle", period) + 1)
        value("The same, as it goes away", self.data["light"]["ticks"], number(PORTRAITS, "rlProcWorldMapFadeOutHighlightColorCycle", period) + 1)
        floors = self.source.values(PORTRAITS, "aModifyColorBrightnessRed", 16)
        fade = {"floors": floors[number(PORTRAITS, "rlProcFadeInWorldMapPortraitSlotInit", r"lda #(\$\w+)") // 2::-1],
                "inTicks": number(PORTRAITS, "rlProcFadeInWorldMapPortraitSlotCycle", period) + 1,
                "outTicks": number(PORTRAITS, "rlProcFadeOutWorldMapPortraitSlotCycle", period) + 1}
        value("The fade of the portraits", self.data["portraitFade"], fade)

        code = self.source.text(MAP)
        levels = lambda routine: [int(level, 16) for level in re.findall(r"lda #\$(\w+)\s+cmp @l bBufferINIDISP", code.split(f"      {routine} ;")[1].split("rtl")[0])]
        table = code.split("rlWorldMapBuildLayersHDMATable ;")[1]
        counts = [int(count, 16) for count in re.findall(r"lda #\$(\w+)\s+sta @l \$0008(?:BC|BE|C0)\b", table)[:3]]
        left, right = (int(edge, 16) for edge in re.search(r"lda #\$(\w+)\s+sta bBufferWH0\s+lda #\$(\w+)\s+sta bBufferWH1", code).groups())
        first, last = (int(re.search(rf"aWorldMap{edge}IRQInfo ;[^\n]*\n\s*\.word \$\w+, \$(\w+)", code).group(1), 16) + 2 for edge in ("Top", "Bottom"))
        view = {
            "left": left, "top": first, "width": right - left + 1, "height": sum(counts) - first,
            "topEdge": levels("rlWorldMapTopEdgeFadeIn")[:8], "bottomEdge": levels("rlWorldMapBottomEdgeFadeOut")[:sum(counts) - last],
            "fadeInTicks": number(MAP, "rsWorldMapStepFadeIn", period) + 1,
            "fadeOutTicks": int(re.search(r"lda #(\d+)\s+sta wScreenFadingProcInput", self.source.text("engine/events/commands/world_map.asm")).group(1)),
            "scrollStep": number("engine/events/event_procs.asm", "rlProcWorldMapScrollCycle", r"lda #(\d+)\s+sta wMapScrollSpeed"),
        }
        value("What is seen of the map", self.data["view"], view)
        # A line for each level, and one in black. The panel is only shown after that.
        dimmed = levels("rlWorldMapBottomEdgeFadeOut")[:-1]
        value("The levels of the bottom edge", dimmed, list(range(14, 0, -2)))
        value("The hidden rows of the box", self.data["box"]["hiddenRows"], last + len(dimmed) + 1 - sum(counts))
        value("How fast Start leaves", view["fadeOutTicks"], number(MAP, "rlWorldMapRunFrame", r"lda #(\d+)\s+sta wScreenFadingProcInput"))

    def letters(self):
        """The Japanese ones are in the disassembly. The English ones are read from the ROM here again."""
        sheets = json.loads((FOLDER / "letters.json").read_text(encoding="utf-8"))
        font = Letters(self.source)
        self.sheet(sheets["japanese"], "japanese", lambda letter: font.tiles_of(font.numbers[letter]), lambda letter: font.widths[font.numbers[letter]],
                   lambda letter, following: font.gets_closer(font.numbers[letter], font.numbers[following]))

        rom = (ROOT / "fe4_english.smc").read_bytes()
        rom = rom[len(rom) % 1024:]
        numbers = {letter: i for i, letter in enumerate(ENGLISH_ALPHABET)} | {" ": ENGLISH_BLANK}
        tiles = graphics(rom[ENGLISH_LETTERS:ENGLISH_LETTERS + 0x4000], 2)

        def tiles_of(letter):
            first = numbers[letter] // 8 * 32 + numbers[letter] % 8 * 2
            return [tiles[first + i] for i in (0, 1, 16, 17)]

        # Three instructions that do nothing, in the place of the call that the Japanese one has.
        self.comparison.value("What puts the English letters closer", rom[ENGLISH_CLOSER:ENGLISH_CLOSER + 3], bytes([0xEA] * 3))
        self.sheet(sheets["english"], "english", tiles_of, lambda letter: rom[ENGLISH_WIDTHS + numbers[letter]], lambda *_: False)

    def sheet(self, sheet, language, tiles_of, width_of, gets_closer):
        said = {letter for step in self.narration if step["step"] == "narrate" for cue in step["text"][language] if cue["cue"] == "text" for letter in cue["text"]}
        letters, value = sheet["letters"], self.comparison.value
        value(f"The letters in {language}", (sorted(letters), len(letters)), (sorted(said), len(said)))
        value(f"The widths in {language}", sheet["widths"], [width_of(letter) for letter in letters])
        pairs = [first + following for first in letters for following in letters if gets_closer(first, following)]
        value(f"The letters that get closer in {language}", sorted(sheet["closer"]), sorted(pairs))
        colors = [None, *self.colors[1:4]]
        rows = [[] for _ in range(LETTER)]
        for letter in letters:
            tiles = tiles_of(letter)
            for y, row in enumerate(rows):
                row += [colors[number] for side in (0, 1) for number in tiles[y // 8 * 2 + side][y % 8]]
        self.comparison.picture(FOLDER, sheet["picture"], rows)


def main():
    if len(sys.argv) != 2:
        sys.exit(__doc__)
    world_map = WorldMap(Path(sys.argv[1]).resolve())
    world_map.compare()
    comparison = world_map.comparison
    print(f"{len(comparison.seen)} pictures with {comparison.pixels} pixels, and {comparison.values} values. No differences.")


if __name__ == "__main__":
    main()
