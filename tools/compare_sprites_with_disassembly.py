#!/usr/bin/env python3
"""Compares the extracted map sprites with the FE4 disassembly.

Usage: compare_sprites_with_disassembly.py <disassembly folder> [extracted folder]

Compares every pixel of the sprites in the colors of each side, every pixel of
the cursor, where everything goes, how long it lasts, and the sprite of every
class. It reads the disassembly's own files, not the ROM, and shares nothing
with the extractor on purpose. Exits with 1 if anything differs.

Needs Pillow.
"""

import csv
import json
import re
import sys
from pathlib import Path

try:
    from PIL import Image
except ImportError:
    sys.exit("Pillow is missing. Install it, for example with 'apt install python3-pil'.")

SIDES = {"player": 0, "enemy": 1, "allied": 2, "neutral": 3, "gray": 6}
EMPTY = {"ShortEmpty", "TallEmpty"}
TRANSPARENT = (0, 0, 0, 0)


def words_after(text, label):
    """The words that follow a label, going on through the next labels."""
    numbers = re.findall(r"^\s*\.word (\$.+)$", re.split(rf"^\s*{label} ;", text, flags=re.M)[1], re.M)
    return [int(number, 16) for line in numbers for number in re.findall(r"\$([0-9A-Fa-f]{4})", line)]


def read_palette(words, start):
    channels = [[word >> shift & 31 for shift in (0, 5, 10)] for word in words[start:start + 16]]
    return [TRANSPARENT] + [tuple(value * 8 + value // 4 for value in color) + (255,) for color in channels[1:]]


def read_names(path):
    with open(path, encoding="utf-8") as file:
        return [row[0] for row in csv.reader(file)][1:]


def read_character_ids(folder):
    with open(folder / "data/character/CharacterData.csv", encoding="utf-8") as file:
        # Each kind of character has its own column for the name.
        return {"".join(row[:3]): number for number, row in enumerate(csv.reader(file))}


def read_classes(folder, names, characters):
    """The rules of each class, as (sprite, gender, character)."""
    text = (folder / "data/class/ClassMapSpriteAssignment.asm").read_text(encoding="utf-8")
    genders = {"GenderMale": "male", "GenderFemale": "female", "Genderless": None}
    labels, rules = {}, []
    for line in text.splitlines():
        if label := re.match(r"\s*a(\w+)MapSpriteAssignment\b", line):
            labels[label[1]] = len(rules)
        elif rule := re.match(r"\s*\.structClassMapSpriteAssignment (\w+), (\w+), aMapMovement(Short|Tall)SpritePointers\.(\w+)", line):
            character, gender, shape, name = rule.groups()
            rules.append((
                names[shape.lower()][name],
                genders[gender],
                None if character == "None" else characters[character],
            ))
    with open(folder / "data/class/ClassData.csv", encoding="utf-8") as file:
        classes = [row[0] for row in csv.reader(file)][1:]

    def rules_from(start):
        # A class without a last rule goes on to those of the next.
        end = next(i for i in range(start, len(rules)) if rules[i][1] is None)
        return rules[start:end + 1]

    return [rules_from(labels[name]) for name in classes]


def read_entries(text, label):
    """Where each piece of an arrangement goes, by the number of its graphic."""
    after = re.split(rf"^\s*{label} ;", text, flags=re.M)[1]
    after = re.split(r"^\s*a\w+ ;|\.structSpriteArray|\.endsection", after, flags=re.M)[0]
    found = re.findall(r"\(\s*(-?\d+),\s*(-?\d+)\), \$\w+, \w+, \$(\w+)", after)
    return {int(graphic, 16): (int(x), int(y)) for x, y, graphic in found}


def main():
    if len(sys.argv) not in (2, 3):
        sys.exit(__doc__)
    source = Path(sys.argv[1])
    extracted = Path(sys.argv[2] if len(sys.argv) == 3 else "extracted") / "map-sprites"
    count, mismatches = 0, []

    def check(where, actual, expected):
        nonlocal count
        count += 1
        if actual != expected:
            mismatches.append(f"{where}: extracted {actual!r}, expected {expected!r}")

    def check_picture(where, actual, expected):
        nonlocal count
        count += len(expected)
        different = sum(one != other for one, other in zip(actual, expected, strict=True))
        if different:
            mismatches.append(f"{where}: {different} pixels differ")

    data = json.loads((extracted / "map-sprites.json").read_text(encoding="utf-8"))
    code = (source / "engine/map/map_sprites.asm").read_text(encoding="utf-8")
    cursor_code = (source / "engine/map/map_cursor.asm").read_text(encoding="utf-8")
    colors = (source / "engine/core/graphics/palettes.asm").read_text(encoding="utf-8")

    # The label is one word before the first palette.
    side_words = words_after(colors, "aPortraitAndMapUIOAMPalettes")
    palettes = {side: read_palette(side_words, 1 + 16 * number) for side, number in SIDES.items()}
    swaps = {
        side: {
            tuple(bytes.fromhex(player[1:])) + (255,): tuple(bytes.fromhex(color[1:])) + (255,)
            for player, color in zip(data["colors"]["player"], data["colors"][side], strict=True)
        }
        for side in SIDES
    }

    offsets = words_after(code, "aMapSpriteWalkOffsets")[:48]
    for number, word in enumerate(offsets):
        group, facing, frame = number // 16, number // 4 % 4, number % 4
        where = f"walk offset {group}, {facing}, {frame}"
        check(f"{where}, x", data["walkOffsets"][group]["x"][facing][frame], word % 256)
        check(f"{where}, y", data["walkOffsets"][group]["y"][facing][frame], word // 256)
    check("sets of walk offsets", len(data["walkOffsets"]), 3)
    offset_sets = words_after(code, "aMapSpriteWalkOffsetPointers")[:31]

    names, expected_sprites = {}, []
    for shape in ("short", "tall"):
        path = source / f"data/class/MapMovement{shape.title()}SpritePointers.csv"
        order = [name for name in read_names(path) if name]
        names[shape] = {name: f"{shape}-{number:02d}" for number, name in enumerate(order)}
        for number, name in enumerate(order):
            if name in EMPTY:
                continue
            title = names[shape][name]
            picture = Image.open(source / f"gfx/map_sprites/{shape}/{name}.png")
            indices = list(picture.getdata())
            size = picture.width // 4
            check(f"cell of {title}", data[shape]["size"], size)
            sprite = {
                "name": title,
                "isTall": shape == "tall",
                "hasStandingFrames": any(indices[:size * picture.width]),
            }
            if shape == "tall":
                sprite["walkOffsets"] = offset_sets[number] // 32
            expected_sprites.append(sprite)

            actual = Image.open(extracted / f"{title}.png")
            check(f"size of {title}", actual.size, picture.size)
            if actual.size != picture.size:
                continue
            pixels = list(actual.getdata())
            for side, palette in palettes.items():
                swapped = [swaps[side].get(pixel, pixel) if pixel[3] else TRANSPARENT for pixel in pixels]
                check_picture(f"{title}, {side}", swapped, [palette[index] for index in indices])
    check("number of sprites", len(data["sprites"]), len(expected_sprites))
    for actual, expected in zip(data["sprites"], expected_sprites):
        check(f"sprite {expected['name']}", actual, expected)
    for shape, label in (("short", "aMovingUnitSprite24x24"), ("tall", "aMovingUnitSprite32x32")):
        # These entries are written as a list, each with its position first.
        entries = re.split(rf"^\s*{label} ;", code, flags=re.M)[1].split(".structSpriteArray")[0]
        places = [(int(x), int(y)) for x, y in re.findall(r"\(\s*(-?\d+),\s*(-?\d+)\)", entries)]
        check(f"place of {shape}", (data[shape]["x"], data[shape]["y"]), (min(x for x, _ in places), min(y for _, y in places)))

    delay = int(re.search(r"aMapSpriteWalkFrameDelays ;.*?\.fill 65, (\d+)", code, re.S)[1])
    check("walking", data["walking"], {"frames": [0, 1, 2, 3], "ticksPerFrame": delay + 1})
    # The code picks the frame from bits 4 and 5 of a counter.
    check("standing", data["standing"], {"frames": [0, 1, 2, 1], "ticksPerFrame": 16})

    classes = read_classes(source, names, read_character_ids(source))
    check("number of classes", len(data["classes"]), len(classes))
    for number, (actual, expected) in enumerate(zip(data["classes"], classes)):
        found = [(rule["sprite"], rule.get("gender"), rule.get("character")) for rule in actual]
        check(f"class {number}", found, expected)

    # The cursor is closed while bits 3 and 4 of a counter are zero, and open otherwise.
    for position, label, ticks in (("closed", "aMapCursorSprite", 8), ("open", "aMapCursorSpriteWide", 24)):
        actual = data["cursor"][position]
        near, far = actual["near"], actual["far"]
        found = {0x00: (near, near), 0x01: (far, near), 0x10: (near, far), 0x11: (far, far)}
        check(f"{position} cursor", found, read_entries(cursor_code, label))
        check(f"ticks of the {position} cursor", actual["ticks"], ticks)
    check("corner", data["cursor"]["cornerSize"], 8)
    sheet = Image.open(source / "gfx/ui/CursorSprites.4bpp.png")
    palette = read_palette(words_after(colors, "aMapAndCastleSpriteOAMPalettes"), 0)
    cursor = Image.open(extracted / "cursor.png")
    check("size of cursor.png", cursor.size, (16, 32))
    for number, left in enumerate((0, 32)):
        indices = sheet.crop((left, 0, left + 16, 16)).getdata()
        actual = cursor.crop((0, number * 16, 16, number * 16 + 16)).getdata()
        check_picture(f"cursor {number}", list(actual), [palette[index] for index in indices])

    print(*mismatches, sep="\n", end="\n" if mismatches else "")
    print(f"{count} values compared, {len(mismatches)} mismatches.")
    sys.exit(1 if mismatches else 0)


if __name__ == "__main__":
    main()
