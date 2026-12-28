#!/usr/bin/env python3
"""Compares the extracted windows and icons with the FE4 disassembly.

Usage: compare_windows_with_disassembly.py <disassembly folder>

Builds every picture again, in all its colors, from the disassembly's own
graphics, tile maps and lists of colors, and compares all the pixels. It also
compares the shades of the options and of the fights that fill the screen, the
colors of the letters, the armies of the prologue, and which icon each item and
skill has. The shades of the other windows are in its code, and
compare_windows_with_game.py compares them. Exits with 1 if anything differs.

Needs Pillow.
"""

import csv
import json
import re
import sys
from pathlib import Path

from PIL import Image

ROOT = Path(__file__).resolve().parents[1]
WINDOWS, ICONS = ROOT / "extracted/windows", ROOT / "extracted/icons"
SIDES = ("own", "enemy", "allied", "neutral")
FIGHTS = range(9)
EMBLEMS = ("Leinster", "Dozel", "Yngvi", "Chalphy", "Nordion", "Isaach", "Thracia", "Velthomer", "Frisia", "Silesse", "Edda", "Belhalla", "Loptr", "Default")
BELHALLA, BELHALLA_FIGHT = 11, 8
WEAPON_TYPES = 10
OPTIONS = 9
# The numbers that the menus give to the skills with an icon.
SKILLS = {
    2: "pavise", 3: "wrath", 4: "pursuit", 5: "adept", 6: "steal", 8: "dance", 12: "charm", 14: "nihil", 15: "miracle", 16: "critical",
    17: "vantage", 18: "accost", 19: "astra", 20: "luna", 21: "sol", 22: "holy", 23: "darkness", 24: "renewal", 25: "paragon", 28: "bargain",
}


class Disassembly:
    def __init__(self, folder):
        self.folder = folder
        self.sources = {}

    def text(self, path):
        if path not in self.sources:
            self.sources[path] = (self.folder / path).read_text(encoding="utf-8")
        return self.sources[path]

    def values(self, path, label, count, skip=0):
        """The numbers after a label, whether they are bytes, words or colors."""
        text = self.text(path)
        start = re.search(rf"^\s*{label}\b(?!\+)[^\n]*\n", text, re.MULTILINE)
        if not start:
            sys.exit(f"{path} has no {label}. Check that the disassembly is at the commit that the skill says.")
        found = []
        for line in text[start.end():].splitlines():
            line = line.split(";")[0]
            if not re.match(r"\s*\.(byte|word)\b", line):
                continue
            for red, green, blue, number, plain in re.findall(r"bgr555\(\s*(\d+),\s*(\d+),\s*(\d+)\)|\$([0-9A-Fa-f]+)|(?<![\w$])(\d+)\b", line):
                found.append(int(red) | int(green) << 5 | int(blue) << 10 if red else int(number, 16) if number else int(plain))
            if len(found) >= skip + count:
                return found[skip:skip + count]
        sys.exit(f"{path}: {label} has {len(found)} values, fewer than {skip + count}.")

    def tiles(self, path):
        picture = Image.open(self.folder / path)
        pixels = picture.load()
        return [
            [[pixels[left + x, top + y] for x in range(8)] for y in range(8)]
            for top in range(0, picture.height, 8) for left in range(0, picture.width, 8)
        ]

    def flat_tiles(self, path):
        """Graphics of two bits that the disassembly has as if they were of four."""
        flat = []
        for tile in self.tiles(path):
            for low in (0, 2):
                # A tile of four bits has the rows of its two lower ones first, which are a whole tile of two.
                flat.append([[value >> low & 3 for value in row] for row in tile])
        return flat

    def grid(self, path):
        """The number, palette and flips of each tile of a map."""
        entries = []
        for row in csv.reader(self.text(path).splitlines()):
            entries.append([])
            for cell in row:
                number, palette, flags = re.fullmatch(r"([0-9A-F]+):(\d)(\w*)", cell).groups()
                entries[-1].append((int(number, 16), int(palette), "h" in flags, "v" in flags))
        return entries


def entry(word):
    return word & 0x3FF, word >> 10 & 7, bool(word & 0x4000), bool(word & 0x8000)


def draw(entries, tiles, palettes):
    """Rows of colors of 15 bits, or None where nothing is drawn."""
    rows = []
    for line in entries:
        for y in range(8):
            row = []
            for number, palette, flip_x, flip_y in line:
                pixels = tiles[number][7 - y if flip_y else y]
                row += [palettes[palette][value] if value else None for value in (pixels[::-1] if flip_x else pixels)]
            rows.append(row)
    return rows


def numbered(first, tiles):
    return {first + i: tile for i, tile in enumerate(tiles)}


BLANK = [[0] * 8] * 8


class Comparison:
    def __init__(self):
        self.seen = set()
        self.pixels = self.values = 0

    def picture(self, folder, name, expected):
        path = folder / f"{name}.png"
        self.seen.add(path)
        actual = Image.open(path).convert("RGBA")
        if actual.size != (len(expected[0]), len(expected)):
            sys.exit(f"{path.name} is {actual.size[0]}x{actual.size[1]} instead of {len(expected[0])}x{len(expected)}.")
        pixels = actual.load()
        for y, row in enumerate(expected):
            for x, color in enumerate(row):
                wanted = (0, 0, 0, 0) if color is None else (*(widen(color >> shift) for shift in (0, 5, 10)), 255)
                if pixels[x, y] != wanted:
                    sys.exit(f"{path.name} has {pixels[x, y]} at ({x}, {y}) instead of {wanted}.")
        self.pixels += actual.width * actual.height

    def value(self, what, actual, expected):
        if actual != expected:
            sys.exit(f"{what} is {actual} instead of {expected}.")
        self.values += 1


def widen(channel):
    channel &= 31
    return channel << 3 | channel >> 2


def nine_patch(border, columns, rows, fill):
    """The border around one repetition of the pattern, which starts in the second column."""
    def inside(column, row):
        return fill[row % rows * columns + (column - 1) % columns]

    lines = [[inside(column, row) for column in range(columns + 4)] for row in range(rows + 4)]
    lines[0] = [*border[0:2], *[border[2]] * columns, *border[3:5]]
    lines[-1] = [*border[15:17], *[border[17]] * columns, *border[18:20]]
    for row in range(1, rows + 3):
        lines[row][0], lines[row][-1] = border[9], border[10]
    lines[1][:2], lines[1][-2:] = border[5:7], border[7:9]
    lines[-2][:2], lines[-2][-2:] = border[11:13], border[13:15]
    return [[entry(word) for word in line] for line in lines]


def compare_menus(source, comparison):
    frames = "engine/menus/map_menu/frames.asm"
    tiles = numbered(0x360, source.tiles("gfx/build/C00A2B/g4bppcMapMenuTiles3600.4bpp.png"))
    plain = source.values("data/palettes/WindowPalette.asm", "aWindowPalette", 16)
    # These four are in the instructions that set them.
    code = source.text("engine/menus/menu_text.asm").split("rlLoadDefaultWindowBorderPalette ;")[1]
    plain[4:8] = [int(value, 16) for value in re.findall(r"lda #\$([0-9A-F]{4})", code)[:4]]
    relations = source.values("engine/map/popups.asm", "aWindowColoursByRelation", 32)
    border = source.values(frames, "aMapMenuFrameType0Border", 20)
    menu = nine_patch(border, 7, 3, source.values(frames, "aMapMenuFrameType0Fill", 21, skip=2))
    side = nine_patch(source.values(frames, "aMapMenuFrameType1Border", 20), 4, 3, source.values(frames, "aMapMenuFrameType1Fill", 12, skip=2))
    terrain = source.values("engine/map/windows.asm", "aTerrainWindowFrameTiles", 45)
    # The first row of the pattern is the third one inside, because the border hides the row 0 of the window.
    fill = [terrain[row * 9 + column] for row in (3, 1, 2) for column in range(1, 8)]
    for color in ("plain", *SIDES):
        palette = plain if color == "plain" else plain[:8] + relations[SIDES.index(color) * 8:][:8]
        comparison.picture(WINDOWS, f"menu-{color}", draw(menu, tiles, [palette]))
        comparison.picture(WINDOWS, f"terrain-{color}", draw(nine_patch(border, 7, 3, fill), tiles, [palette]))
    comparison.picture(WINDOWS, "menu-side-plain", draw(side, tiles, [plain]))

    unit = source.values("engine/map/windows.asm", "aUnitWindowFrameTiles", 45)
    grid = [[entry(unit[row * 9 + column]) for column in (0, 1, 2, 7, 8)] for row in range(5)]
    for color, value in zip(SIDES, source.values("engine/map/windows.asm", "aUnitWindowColours", 4), strict=True):
        palette = plain[:4] + [value] + plain[5:]
        comparison.picture(WINDOWS, f"unit-{color}", draw(grid, tiles, [palette]))
        comparison.picture(WINDOWS, f"unit-tail-{color}", draw([[entry(0x2362)]], tiles, [palette]))
    return plain


def compare_dialogue(source, comparison):
    tiles = numbered(0, source.tiles("gfx/ui/DialogueBoxFrames.4bpp.png"))
    palette = source.values("engine/menus/window_graphics.asm", "aDialogueBoxPalette", 16)
    grid = source.grid("gfx/ui/layouts/DialogueBox.csv")
    comparison.picture(WINDOWS, "dialogue-plain", draw([row[1:7] + row[29:31] for row in grid[1:9]], tiles, [palette]))
    for name, first in (("up", 0x28), ("down", 0x2A)):
        tail = [[(first + row + column, 0, False, False) for column in (0, 1)] for row in (0, 16)]
        comparison.picture(WINDOWS, f"dialogue-tail-{name}-plain", draw(tail, tiles, [palette]))
    return palette


def compare_fights(source, comparison):
    hud, frames = "engine/battle/map_battle_hud.asm", "engine/menus/map_menu/frames.asm"
    tiles = numbered(0x340, source.tiles("gfx/build/C00A2B/g4bppcMapMenuTiles3400.4bpp.png"))
    colors = [[0, *source.values(hud, f"aMapBattleHPWindowPalette{color}", 8, skip=1)] for color in FIGHTS]
    border = source.values(frames, "aMapMenuFrameType3Border", 20)
    fill = source.values(frames, "aMapMenuFrameType3Fill", 18, skip=2)
    tabs = [[0x2340 + tile for tile in source.values(frames, f"aMapMenuFrameType3WideEdge{line}", 9)] for line in (1, 2)]
    # The pattern has six columns, and in this row its first repetition is one shorter.
    row = [fill[12 + i] for i in (1, 2, 3, 4, 0, 1, 2, 3)]
    fight = [
        [border[0], *tabs[0], *border[3:5]], [border[5], *tabs[1], *border[7:9]],
        [*border[11:13], *row, *border[13:15]], [*border[15:17], *[border[17]] * 8, *border[18:20]],
    ]
    for color in FIGHTS:
        comparison.picture(WINDOWS, f"fight-{color}", draw([[entry(word) for word in line] for line in fight], tiles, [colors[color]]))
    experience = nine_patch(source.values(frames, "aMapMenuFrameType5Border", 20), 6, 3, source.values(frames, "aMapMenuFrameType5Fill", 18, skip=2))
    comparison.picture(WINDOWS, "experience-plain", draw(experience, tiles, [[0, *source.values(hud, "aMapBattleHUDPalette1", 8)]]))

    gauge = numbered(0, source.flat_tiles("gfx/build/C00A2B/g4bppcMapBattleHUDTiles.4bpp.png"))
    fighting = source.values(hud, "aMapBattlePalette", 16)
    # The map of the prologue lends these. They are the last ones of its first palette.
    falling = source.values("data/palettes/BackgroundPalettes.asm", "aChapterMapProloguePalette", 16)
    for name, parts in (("empty", (0x00, 0x07, 0x18)), ("full", (0x06, 0x0F, 0x1E))):
        line = [[(tile, 0, False, False) for tile in parts]]
        comparison.picture(WINDOWS, f"gauge-{name}-plain", draw(line, gauge, [[0, *fighting[8:11]]]))
        comparison.picture(WINDOWS, f"gauge-{name}-falling", draw(line, gauge, [falling[12:]]))
    return fighting


def compare_scenes(source, comparison):
    data = "engine/battle_scene/data.asm"
    status = {**numbered(0xE0, source.tiles("gfx/build/E02EBD/g4bppcBattleSceneHUDTiles.4bpp.png")), 0xFF: BLANK, **{0x80 + i: BLANK for i in range(0x1C)}}
    level = {
        **numbered(0x20, source.tiles("gfx/effects/battle_scene/tiles/LevelUpWindow.4bpp.png")),
        **numbered(0xC0, source.tiles("gfx/effects/battle_scene/tiles/LevelUpExtra.4bpp.png")), **status,
    }
    both = source.values(data, "aBattleSceneHUDColors", 9 * 11)
    grid = source.grid("gfx/ui/layouts/BattleSceneHUDWindow.csv")
    level_grid = source.grid("gfx/effects/battle_scene/LevelUpWindow.csv")
    for color in FIGHTS:
        palettes = [None] * 6 + [[0, *both[color * 11:][:8]]] * 2
        comparison.picture(WINDOWS, f"scene-left-{color}", draw([row[1:16] for row in grid[:10]], status, palettes))
        comparison.picture(WINDOWS, f"scene-right-{color}", draw([row[16:31] for row in grid[:10]], status, palettes))
        comparison.picture(WINDOWS, f"scene-experience-{color}", draw([row[1:32] for row in grid[10:14]], status, palettes))
        comparison.picture(WINDOWS, f"scene-level-{color}", draw([row[1:31] for row in level_grid[:10]], level, palettes))
    message = {**numbered(0xE0, source.tiles("gfx/effects/battle_scene/tiles/MessageWindow.4bpp.png")), 0xFF: BLANK}
    message_grid = source.grid("gfx/effects/battle_scene/MessageWindow.csv")
    palette = [0, *source.values(data, "aBattleSceneMessageWindowMode3Colors", 15)]
    comparison.picture(WINDOWS, "scene-message-plain", draw([row[8:31] for row in message_grid[1:9]], message, [palette]))
    return both


def compare_phases(source, comparison, gold):
    banner = "engine/map/phase_banner.asm"
    tiles = numbered(0x300, source.tiles("gfx/ui/WindowFrames.4bpp.png"))
    fill = source.values(banner, "aPhaseBannerFrameTiles", 21, skip=1)
    for number, side in enumerate(SIDES):
        palette = [None] * 8 + source.values(banner, f"aPhaseBannerTextPalette{number}", 8)
        comparison.picture(WINDOWS, f"phase-{side}", draw([[entry(word) for word in fill[row * 7:][:7]] for row in range(3)], tiles, [palette]))
    colors = source.values("data/palettes/BattleBannerPalettes.asm", "acBattleBannerPalettes", 256)
    for number, name in enumerate(EMBLEMS):
        emblem = numbered(0, source.tiles(f"gfx/build/9C8000/g4bppcBattleBanner{name}.4bpp.png"))
        palette = [None, gold if number == BELHALLA else None, *[None] * 6, *colors[number * 16 + 8:][:8]]
        comparison.picture(WINDOWS, f"emblem-{number}", draw([[(row * 3 + column, 0, False, False) for column in range(3)] for row in range(4)], emblem, [palette]))


def compare_options(source, comparison, data):
    tiles = numbered(0x300, source.tiles("gfx/ui/WindowFrames.4bpp.png"))
    colors = source.values("data/palettes/WindowPalette.asm", "aWindowPalette", 256)
    grid = source.grid("gfx/ui/layouts/OptionsMenuBG1.csv")
    comparison.picture(WINDOWS, "options-plain", draw(grid[:28], tiles, [colors[i * 16:][:16] for i in range(8)]))
    table = source.values("engine/menus/options_menu.asm", "aOptionsMenuCOLDATAHDMATable", 22)
    levels = [table[i + 1] & 31 for i in range(0, 20, 2) for _ in range(table[i])]
    scene = [value & 31 for word in source.values("engine/battle_scene/data.asm", "aBattleSceneWindowScrollInitValues", 40) for value in (word & 0xFF, word >> 8)]
    experience = [value & 31 for value in source.values("engine/battle_scene/data.asm", "aBattleSceneExpWindowScrollSteps", 32)]
    shades = {shade["name"]: shade["levels"] for shade in data["shades"]}
    for name, expected in (("options", levels), ("scene-status", scene), ("scene-level", scene[1:] + scene[-1:]), ("scene-experience", experience)):
        comparison.value(f"The shade {name}", shades[name], expected)

    options = numbered(0x20, source.tiles("gfx/build/DD0000/g4bppcOptionsMenuTiles.4bpp.png"))
    places = source.values("engine/menus/options_menu.asm", "aOptionsMenuIconTiles", OPTIONS)
    comparison.picture(ICONS, "options", sheet(places, options, colors[160:176]))
    return colors


def sheet(places, tiles, palette):
    """Icons of 16x16, eight in each row."""
    lines = []
    for start in range(0, len(places), 8):
        icons = places[start:start + 8]
        width = min(8, len(places))
        for below in (0, 16):
            line = [(place + below + x, 0, False, False) for place in icons for x in (0, 1)]
            lines.append(line + [(-1, 0, False, False)] * (2 * width - len(line)))
    return draw(lines, {**tiles, -1: BLANK}, [palette])


def slots(count):
    return [slot // 8 * 32 + slot % 8 * 2 for slot in range(count)]


def compare_icons(source, comparison, colors):
    icons = json.loads((ICONS / "icons.json").read_text(encoding="utf-8"))
    own = "engine/menus/unit_window/icons.asm"
    comparison.picture(ICONS, "items", sheet(slots(128), numbered(0, source.tiles("gfx/icons/ItemIcons.4bpp.png")), source.values(own, "aItemIconPalette", 16)))
    comparison.picture(ICONS, "skills", sheet(slots(24), numbered(0, source.tiles("gfx/ui/SkillIcons.4bpp.png")), colors[96:112]))
    comparison.picture(
        ICONS, "weapon-types", sheet(slots(WEAPON_TYPES), numbered(0, source.tiles("gfx/ui/WeaponTypeIcons.4bpp.png")), source.values(own, "aUnitWindowSpritePalette2", 16)))
    cursors = numbered(0, source.tiles("gfx/ui/CursorSprites.4bpp.png"))
    cursor_colors = source.values("engine/core/graphics/palettes.asm", "aMapAndCastleSpriteOAMPalettes", 16)
    comparison.picture(ICONS, "hand", sheet([0x02], cursors, cursor_colors))
    comparison.picture(ICONS, "next", sheet([0x0A, 0x08], cursors, cursor_colors))
    vendor = source.values("engine/core/graphics/palettes.asm", "aCastleVendorOAMPalettes", 8)
    dialogue = source.values("engine/menus/window_graphics.asm", "aDialogueBoxPalette", 16)
    comparison.picture(ICONS, "next-conversation", sheet([0x0A, 0x08], cursors, vendor + dialogue[8:]))
    labels = numbered(0x180, source.tiles("gfx/build/C00A2B/gcMenuLabelsAndIcons.2bpp.png"))
    for name, tile in (("avoid", 0x1DB), ("recovery", 0x1EA)):
        comparison.picture(ICONS, name, draw([[(tile, 0, False, False)]], labels, [colors[:4]]))

    listed = json.loads(source.text("gfx/icons/ItemIcons.json"))
    if len(icons["items"]) > len(listed["items"]):
        sys.exit(f"There are icons for {len(icons['items'])} items, and the disassembly has {len(listed['items'])}.")
    for number, (icon, item) in enumerate(zip(icons["items"], listed["items"])):
        comparison.value(f"The icon of the item {number}", icon, listed["icons"].index(item["icon"]))
    places = source.values("engine/menus/status_screen/skills.asm", "aStatusScreenSkillIcons", 31)
    expected = {SKILLS[number]: place // 32 * 8 + place % 32 // 2 for number, place in enumerate(places) if place != 0xFFFF}
    comparison.value("The icon of each skill", {skill["skill"]: skill["icon"] for skill in icons["skills"]}, expected)


def compare_texts(source, comparison, data, menu, dialogue, fighting, both):
    banner = "engine/map/phase_banner.asm"
    expected = {
        "menu": menu[1:4], "unit": menu[5:8], "number": source.values("engine/menus/map_menu/effects.asm", "aMapMenuTextColors", 3),
        "dialogue": dialogue[1:4], "experience": fighting[4:7],
        **{f"fight-{color}": both[color * 11 + 8:][:3] for color in FIGHTS},
        **{f"phase-{side}": source.values(banner, f"aPhaseBannerFramePalette{number}", 3, skip=1) for number, side in enumerate(SIDES)},
    }
    actual = {text["name"]: [text["soft"], text["stroke"], text["outline"]] for text in data["texts"]}
    comparison.value("The list of texts", sorted(actual), sorted(expected))
    for name, colors in expected.items():
        wanted = ["#" + "".join(f"{widen(color >> shift):02x}" for shift in (0, 5, 10)) for color in colors]
        comparison.value(f"The colors of the text {name}", actual[name], wanted)


def compare_armies(source, comparison, data):
    script = source.text("events/ChapterPrologue.asm")
    numbers = dict(re.findall(r"^\s*((?:BattleHUDColor|BattleBanner)\w+)\s*=\s*(\d+)", source.text("include/Battle.h"), re.MULTILINE))
    groups = dict(line.split(",")[:2] for line in source.text("data/chapter/FactionGroupPointers.csv").splitlines() if "," in line)
    expected = []
    for group in re.findall(r"LOAD_FACTION_GROUP \w+,\s*(\w+)", script):
        block = script[re.search(rf"^\s*{groups[group]} ;", script, re.MULTILINE).end():]
        color, emblem = re.search(r"\.structFactionGroupData [$\w]+, (\w+), (\w+)", block).groups()
        expected.append({"fight": int(numbers[color]), "emblem": int(numbers[emblem])})
    comparison.value("The colors and emblems of the armies", data["armies"], expected)


def main():
    if len(sys.argv) != 2:
        sys.exit(__doc__)
    source = Disassembly(Path(sys.argv[1]))
    data = json.loads((WINDOWS / "windows.json").read_text(encoding="utf-8"))
    comparison = Comparison()
    menu = compare_menus(source, comparison)
    dialogue = compare_dialogue(source, comparison)
    fighting = compare_fights(source, comparison)
    both = compare_scenes(source, comparison)
    compare_phases(source, comparison, both[BELHALLA_FIGHT * 11])
    colors = compare_options(source, comparison, data)
    compare_icons(source, comparison, colors)
    compare_texts(source, comparison, data, menu, dialogue, fighting, both)
    compare_armies(source, comparison, data)
    left = sorted(path.name for folder in (WINDOWS, ICONS) for path in folder.glob("*.png") if path not in comparison.seen)
    if left:
        sys.exit(f"These pictures were not compared: {', '.join(left)}.")
    print(f"{len(comparison.seen)} pictures, {comparison.pixels} pixels and {comparison.values} other values. No differences.")


if __name__ == "__main__":
    main()
