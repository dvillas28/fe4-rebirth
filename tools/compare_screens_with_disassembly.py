#!/usr/bin/env python3
"""Compares the extracted full screens with the FE4 disassembly.

Usage: compare_screens_with_disassembly.py <disassembly folder>

Builds the pictures again, all but the drawing of the class change, from the disassembly's own graphics, tile maps, lists of
sprites and lists of colors, and compares all the pixels. It also compares the
shades, the light of the list of units, the places and times of the marks of holy
blood, how the sword and the shadow of the end of the game move, and that the parts
that repeat leave no seam. How the layers go together is in the disassembly's code,
and compare_screens_with_game.py compares it. Exits with 1 if anything differs.

Needs Pillow.
"""

import json
import re
import sys
from itertools import groupby
from pathlib import Path

from PIL import Image

from compare_windows_with_disassembly import BLANK, Comparison, Disassembly, draw, entry, numbered

SCREENS = Path(__file__).resolve().parents[1] / "extracted/screens"
LAYOUTS, STREAMS = "gfx/ui/layouts", "gfx/build"
COLUMNS, ROWS, LINES = 32, 28, 224
WINDOW = "data/palettes/WindowPalette.asm"
CASTLE = "data/palettes/BGPalettes8C.asm"
BLOODLINES = ("baldr", "naga", "dain", "njorun", "od", "ullr", "nal", "vala", "thrud", "forseti", "bragi", "hodr")
# Which tile the crest of each one starts with, by the weapon that it shows: its name in the wheel is next to it.
CRESTS = (0x146, 0x166, 0x14C, 0x140, 0x14A, 0x144, 0x142, 0x14E, 0x160, 0x162, 0x164, 0x148)
# The disassembly only has the tiles of this drawing packed, so only compare_screens_with_game.py compares it.
PACKED = "class-change-front.png"
SHOPS = {
    "secondhand": ("g4bppcCastleRepairShopBGTiles", "aCastleSecondhandShopBGPalettes", (2, 2, 2)),
    "repair": ("g4bppcCastlePawnShopBGTiles", "aCastleRepairShopBGPalettes", (6, 3, 2)),
    "depot": ("g4bppcDepotBGTiles", "aCastleDepotBGPalettes", (3, 3, 3)),
}
HOLY, STEPS = "engine/menus/status_screen/holy_blood_page.asm", "engine/menus/status_screen/open.asm"
UNITS, SAVE = "engine/menus/unit_window/sprites.asm", "engine/save/save_menu.asm"


def palettes(colors):
    return [colors[i:i + 16] for i in range(0, len(colors), 16)]


def grouped(tile, columns, rows, palette=0):
    return [[(tile + row * 16 + column, palette, False, False) for column in range(columns)] for row in range(rows)]


def beside(pictures):
    return [[pixel for row in rows for pixel in row] for rows in zip(*pictures, strict=True)]


def sprites(source, path, label, sizes=(8, 16)):
    """The place, size, tile and palette of each sprite of a list."""
    block = source.text(path)[re.search(rf"^\s*{label} ;", source.text(path), re.MULTILINE).end():]
    block = block[:block.index(".structSpriteArray")]
    found = re.findall(r"\(\s*(-?\d+),\s*(-?\d+)\), \$\w+, (Sprite\w+), \$([0-9A-F]+), \d, (\d), (\w+), (\w+)\]", block)
    if not found or any("true" in sprite[5:] for sprite in found):
        sys.exit(f"{path}: the list of sprites {label} is not as expected.")
    return [(int(x), int(y), sizes[size == "SpriteLarge"], int(tile, 16), int(palette)) for x, y, size, tile, palette, *_ in found]


def draw_sprites(found, tiles, colors, palette=None):
    left, top = (min(sprite[axis] for sprite in found) for axis in (0, 1))
    right, bottom = (max(sprite[axis] + sprite[2] for sprite in found) for axis in (0, 1))
    rows = [[None] * (right - left) for _ in range(bottom - top)]
    # The first one is in front.
    for x, y, size, tile, own in reversed(found):
        picture = draw(grouped(tile, size // 8, size // 8, own if palette is None else palette), tiles, colors)
        for line, row in enumerate(picture, y - top):
            for column, pixel in enumerate(row, x - left):
                if pixel is not None:
                    rows[line][column] = pixel
    return rows


def bands(table):
    """Pairs of lines and level up to a 0, which leaves the last level until the end."""
    levels = []
    for lines, level in zip(table[::2], table[1::2]):
        if lines == 0:
            break
        levels += [level & 31] * lines
    levels += [levels[-1]] * (LINES - len(levels))
    return levels[:LINES]


def runs(levels):
    return [(level, len(list(lines))) for level, lines in groupby(levels)]


def split(words):
    return [value for word in words for value in (word & 0xFF, word >> 8)]


class Screens:
    def __init__(self, source):
        self.source = source
        self.data = json.loads((SCREENS / "screens.json").read_text(encoding="utf-8"))
        self.comparison = Comparison()
        self.shades = {
            screen["name"]: [(band["red"], band["green"], band["blue"]) for band in screen["shade"] for _ in range(band["lines"])]
            for screen in self.data["screens"]
        }

    def picture(self, name, expected):
        self.comparison.picture(SCREENS, name, expected)

    def layout(self, name, grid, tiles, colors, rows=ROWS):
        self.picture(name, draw(self.source.grid(f"{LAYOUTS}/{grid}.csv")[:rows], tiles, palettes(colors)))

    def shade(self, names, levels):
        # By how many lines in a row have each level.
        expected = runs(level if isinstance(level, tuple) else (level,) * 3 for level in levels)
        for name in names:
            self.comparison.value(f"The shade of {name}", runs(self.shades.pop(name)), expected)

    def stream(self, bank, name):
        return self.source.tiles(f"{STREAMS}/{bank}/{name}.4bpp.png")

    def sheet(self):
        source = self.source
        frames = source.tiles("gfx/ui/WindowFrames.4bpp.png")
        tiles = {**numbered(0, self.stream("DD0000", "gcGenealogyWheelTiles")), **numbered(0x300, frames)}
        colors = source.values(WINDOW, "aStatusScreenBGPalettes", 128)
        self.layout("sheet-header", "StatusScreenTilemap1", tiles, colors)
        self.layout("sheet-body", "StatusScreenTilemap2", tiles, colors, rows=35)
        self.layout("blood-frame", "StatusScreenTilemap3", tiles, colors)
        self.layout("blood-wheel", "GenealogyWheel", tiles, colors)
        # Each word has the lines first, and then the level.
        self.shade(["sheet"], bands(split(source.values(STEPS, "aStatusScreenStatPageGradient", 19))))
        self.shade(["blood"], bands(split(source.values(STEPS, "aStatusScreenHolyBloodPageGradient", 18))))

    def blood(self):
        source = self.source
        tiles = numbered(0x140, source.tiles("gfx/ui/StatusScreenHolyBloodIcons.4bpp.png"))
        colors = [None] * 5 + [source.values(WINDOW, "aStatusScreenBGPalettes", 16, skip=128 + 5 * 16), None, source.values(WINDOW, "aStatusScreenHolyBloodOBJPalette", 16)]
        for name, label in (("blood-glint", "aStatusScreenGlint"), ("blood-glint-major", "aStatusScreenMajorGlint"), ("blood-glint-loptous", "aStatusScreenLoptousGlintA")):
            self.picture(name, beside([draw_sprites(sprites(source, HOLY, f"{label}{i}"), tiles, colors) for i in range(4)]))
        ring = {sprite[3]: sprite for sprite in sprites(source, HOLY, "aStatusScreenHolyBloodRingSprites")}
        self.comparison.value("The crests", sorted(ring), sorted(CRESTS))
        self.picture("blood-crests", beside([draw_sprites([ring[tile]], tiles, colors) for tile in CRESTS]))
        left, top, times, pauses, major = (
            source.values(HOLY, label, 12)
            for label in ("aStatusScreenHolyBloodRingX", "aStatusScreenHolyBloodRingY", "aStatusScreenGlintFrameTimes", "aStatusScreenGlintPauseTimes", "aStatusScreenMajorGlintFrameTimes")
        )
        glint, big = (sprites(source, HOLY, label)[0] for label in ("aStatusScreenGlint0", "aStatusScreenMajorGlint0"))
        for i, mark in enumerate(self.data["bloodlines"][:-1]):
            crest = ring[CRESTS[i]]
            # The code takes 1 and 4 from the place of each glint, and puts the ring in ($7E, $AC).
            x, y = left[i] - 1, top[i] - 4
            self.comparison.value(f"The marks of {BLOODLINES[i]}", mark, {
                "bloodline": BLOODLINES[i], "crest": {"x": 0x7E + crest[0], "y": 0xAC + crest[1]},
                "glint": {"x": x + glint[0], "y": y + glint[1]}, "glintTicks": times[i], "glintPause": pauses[i],
                "majorGlint": {"x": x + big[0], "y": y + big[1]}, "majorGlintTicks": major[i],
            })
        # In the code of who has a part of this blood.
        self.comparison.value("The marks of Loptous", self.data["bloodlines"][-1], {"bloodline": "loptous", "glint": {"x": 0x7C, "y": 0xA0}, "glintTicks": 0x0B, "glintPause": 0x19})

    def lists(self):
        source = self.source
        tiles = numbered(0x300, source.tiles("gfx/ui/WindowFrames.4bpp.png"))
        colors = source.values(WINDOW, "aWindowPalette", 256)
        for name, grid in (("menu-paper", "MenuWindowBackground"), ("items", "ItemWindowBG1"), ("items-order", "ItemWindowBG2"), ("skills", "SkillWindowBG1"), ("armies", "DataWindowBG1"), ("army", "DataWindowBG2")):
            self.layout(name, grid, tiles, colors[:128])
        body = source.values("engine/menus/unit_window/open.asm", "aUnitWindowListHeaderTiles0", 96)
        end = source.values("engine/menus/unit_window/open.asm", "aUnitWindowListHeaderTiles1", 64)
        words = [body[(row * COLUMNS + column) % 96] for row in range(19) for column in range(COLUMNS)] + end
        grid = source.grid(f"{LAYOUTS}/UnitWindowList.csv") + [[entry(word) for word in words[row * COLUMNS:][:COLUMNS]] for row in range(21)]
        self.picture("units", draw(grid, tiles, palettes(colors[:128])))
        self.shade(["items", "items-order", "skills"], bands(split(source.values("engine/menus/item_window.asm", "aMapMenuWindowCOLDATAHDMATable", 11))))
        self.shade(["armies", "army"], bands(source.values("engine/menus/data_window.asm", "aDataWindowCOLDATAHDMATableSource", 29)))

        rows = split(source.values(UNITS, "aUnitWindowLineHighlightColors2", 18))
        # Those above the first unit are in the code.
        self.shade(["units"], ([0] * 24 + [1] * 26 + [2] * 5 + [rows[i * 3 + 2] & 31 for i in range(11) for _ in range(16)])[:LINES])
        steps = split(source.values(UNITS, "aUnitWindowLineHighlightColors1", 66))
        lights = []
        for mode, *parts in zip(steps[::3], steps[1::3], steps[2::3]):
            channels = {name: (part & 31) * (-1 if mode & 0x80 else 1) for part in parts for name, bit in (("red", 0x20), ("green", 0x40), ("blue", 0x80)) if part & bit}
            lights.append(channels)
        glow = self.data["rowGlow"]
        self.comparison.value("The steps of the light", (glow["lines"], glow["steps"], glow["ticks"]), (16, 0x16, 6))
        self.comparison.value("The light of the list of units", glow["colors"], lights[:len(glow["colors"])])
        self.banners(colors)
        self.marks(colors)

    def banners(self, colors):
        tiles = numbered(0, self.stream("DD0000", "g4bppcDataWindowBannerTiles"))
        places = self.source.values("engine/menus/data_window.asm", "aDataWindowBannerGraphicsOffsets", 14)
        self.picture("banners", beside([draw(grouped(place // 32, 2, 2), tiles, [colors[208:224]]) for place in places]))

    def marks(self, colors):
        tiles = numbered(0, self.source.tiles("gfx/ui/MenuCursorSprites.4bpp.png"))
        for name, tile, columns, rows, palette in (
            ("advantage", 0x00, 2, 2, 0), ("more-left", 0x0A, 2, 2, 0), ("more-down", 0x0C, 2, 2, 0), ("star", 0x0E, 2, 2, 0),
            ("drop", 0x07, 2, 2, 3), ("order", 0x09, 1, 2, 4),
        ):
            first = 128 + palette * 16
            self.picture(f"mark-{name}", draw(grouped(tile, columns, rows), tiles, [colors[first:first + 16]]))
        cursors = numbered(0, self.source.tiles("gfx/ui/CursorSprites.4bpp.png"))
        castle, shop = (self.source.values("engine/core/graphics/palettes.asm", label, 16) for label in ("aMapAndCastleSpriteOAMPalettes", "aCastleVendorOAMPalettes"))
        self.picture("mark-hand", draw(grouped(0x02, 2, 2), cursors, [colors[128:144]]))
        self.picture("mark-hand-shop", draw(grouped(0x02, 2, 2), cursors, [shop]))
        self.picture("mark-target", draw(grouped(0x06, 2, 2), cursors, [castle]))
        self.picture("mark-next-shop", beside([draw(grouped(tile, 2, 2), cursors, [shop]) for tile in (0x0A, 0x08)]))
        self.picture("items-in-sheet", draw(grouped(0, 16, 32), numbered(0, self.source.tiles("gfx/icons/ItemIcons.4bpp.png")), [colors[176:192]]))

    def castle(self):
        source = self.source
        shop = source.tiles("gfx/ui/ShopScreen.4bpp.png")
        colors = source.values(CASTLE, "aCastleCourtyardBGPalettes", 128)
        tiles = {**numbered(0, shop), **numbered(0x200, self.stream("9C8000", "g4bppcBattleBannerChalphy"))}
        self.layout("courtyard", "CastleCourtyard", tiles, colors)
        words = source.values("engine/castle/courtyard.asm", "aCastleUnitCommandIconTiles", 256)
        self.picture("courtyard-commands", draw([[entry(word) for word in words[row * COLUMNS:][:COLUMNS]] for row in range(8)], tiles, palettes(colors)))
        for row in (1, 2):
            for icon in (9, 13, 17, 21, 25):
                for column in (icon, icon + 1):
                    words[row * COLUMNS + column] &= 0xE3FF
        self.picture("courtyard-commands-off", draw([[entry(word) for word in words[row * COLUMNS:][:COLUMNS]] for row in range(8)], tiles, palettes(colors)))
        self.shade(["courtyard", "courtyard-commands"], [])

        tiles = {**numbered(0, shop[:256]), **numbered(0x100, self.stream("D05673", "g4bppcCastleTownBGTiles"))}
        self.layout("town", "CastleTownBG", tiles, source.values(CASTLE, "aCastleTownBGPalettes", 128))
        self.shade(["town"], bands(source.values("engine/castle/courtyard.asm", "aCastleTownCOLDATATable3", 34)))

        frames = {**numbered(0x300, source.tiles("gfx/ui/DialogueBoxFrames.4bpp.png")), **{0x200 + i: BLANK for i in range(0x41)}}
        for name, (stream, label, levels) in SHOPS.items():
            tiles = {**numbered(0, self.stream("D05673", stream)), **frames}
            colors = source.values(CASTLE, label, 128)
            self.layout(f"{name}-front", "CastleShopAndArenaBG1", tiles, colors)
            self.layout(f"{name}-back", "CastleFacilityBG2", tiles, colors)
            # These levels, and the line where they start, are in the code.
            self.shade([name], [0] * 72 + [levels] * (LINES - 72))
        for name, plain, drawing, label, grid in (
            ("augury", "g4bppcAuguryBG1Tiles", "g4bppcAuguryBG2Tiles", "aCastleAuguryBGPalettes", "AuguryBG"),
            ("class-change", "g4bppcClassChangeBGTiles", None, "aCastleClassChangeBGPalettes", None),
        ):
            tiles = {**numbered(0, self.stream("D05673", plain)), **(numbered(0x100, self.stream("D05673", drawing)) if drawing else {}), **frames}
            colors = source.values(CASTLE, label, 128)
            if grid:
                self.layout(f"{name}-front", grid, tiles, colors)
            # Where the background has nothing, the console shows the first color.
            back = draw(source.grid(f"{LAYOUTS}/CastleFacilityBG2.csv")[:ROWS], tiles, palettes(colors))
            self.picture(f"{name}-back", [[colors[0] if pixel is None else pixel for pixel in row] for row in back])
            self.shade([name], [])

    def saving(self):
        source = self.source
        main = self.stream("9C8000", "g4bppcSaveMenuMainTiles")
        colors = source.values("data/palettes/SaveMenuPalettes.asm", "acSaveMenuPalettes", 256)
        # The screen starts in the fourth row of the map.
        self.picture("save", draw(source.grid(f"{LAYOUTS}/SaveMenuBG1.csv")[4:], numbered(0, main), palettes(colors[:128])))
        self.shade(["save"], [])
        tiles = {**numbered(0, main[0x200:]), **numbered(0x100, self.stream("9C8000", "g4bppcSaveMenuWindowTiles"))}
        own = palettes(colors[128:])
        for name, label, palette in (("title", "aSaveMenuRowSprites0", 1), ("row", "aSaveMenuRowSprites1", 1), ("row-auto", "aSaveMenuRowSprites1", 2), ("confirm", "aSaveMenuConfirmSprites", 1)):
            self.picture(f"save-{name}", draw_sprites(sprites(source, SAVE, label, (16, 32)), tiles, own, palette))
        self.picture("save-sword", beside([draw_sprites(sprites(source, SAVE, f"aSaveMenuHandSprites{i}", (16, 32)), tiles, own) for i in range(4)]))
        order = split(source.values(SAVE, "aSaveMenuHandFrames", 32))
        self.comparison.value("The times of the sword", self.data["swordTicks"], [order.count(i) for i in range(4)])

    def game_over(self):
        colors = self.source.values("engine/menus/game_over.asm", "aGameOverPalettes", 64)
        for name, number, used in (("letters", 1, (0, 2)), ("shadow", 2, (0, 1, 3))):
            # Where the original shows what is behind, these pictures have the first color of a palette, which none of them uses for anything else.
            behind = {None, *(colors[palette * 16] for palette in used)}
            picture = Image.open(self.source.folder / f"gfx/scenes/screens/GameOverBG{number}.png").convert("RGBA")
            pixels = [[picture.getpixel((x, y)) for x in range(picture.width)] for y in range(LINES)]
            rows = [[red >> 3 | green >> 3 << 5 | blue >> 3 << 10 if alpha else None for red, green, blue, alpha in row] for row in pixels]
            self.picture(f"game-over-{name}", [[None if color in behind else color for color in row] for row in rows])
        self.shade(["game-over"], [])
        offsets = self.source.values("engine/menus/game_over.asm", "aGameOverShakeOffsets", 46)
        moves = list(zip(offsets[:44:2], offsets[1:44:2]))
        self.comparison.value("The end of the list of the shadow", offsets[44:], [0, 0])
        self.comparison.value("The places of the shadow", self.data["gameOverShadow"], [{"x": 256 - x, "y": 256 - y} for x, y in moves])

    def repeats(self):
        """Draws each part twice in a row: where both meet must be as where the part meets what follows it."""
        for picture in self.data["pictures"]:
            image = Image.open(SCREENS / f"{picture['name']}.png").convert("RGBA")
            for axis, parts in enumerate((picture["columns"], picture["rows"])):
                length = image.size[axis]
                for part in parts:
                    for first in range(part["first"], part["last"] + 1, 8):
                        lines = []
                        for start in (first, first + part["size"]):
                            box = (start, 0, start + 8, image.height) if axis == 0 else (0, start, image.width, start + 8)
                            lines.append(image.crop(box).tobytes())
                        self.comparison.value(f"What follows the part of {picture['name']} at {first} of {length}", lines[1] == lines[0], True)


def main():
    if len(sys.argv) != 2:
        sys.exit(__doc__)
    screens = Screens(Disassembly(Path(sys.argv[1])))
    screens.sheet()
    screens.blood()
    screens.lists()
    screens.castle()
    screens.saving()
    screens.game_over()
    screens.repeats()
    comparison = screens.comparison
    left = sorted(path.name for path in SCREENS.glob("*.png") if path not in comparison.seen and path.name != PACKED)
    if left or screens.shades:
        sys.exit(f"These were not compared: {', '.join([*left, *(f'the shade of {name}' for name in screens.shades)])}.")
    print(f"{len(comparison.seen)} pictures, {comparison.pixels} pixels and {comparison.values} other values. No differences. {PACKED} is only compared with the game.")


if __name__ == "__main__":
    main()
