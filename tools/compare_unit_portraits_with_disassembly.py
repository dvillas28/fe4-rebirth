"""Compares the portraits of the sheets of the units with the disassembly.

It checks that every unit of the prologue has its own, also those who come in its events, and every pixel of
each one. Run it with the pinned disassembly. Needs Pillow.
"""

import json
import re
import sys
from pathlib import Path

from PIL import Image

from compare_dialogue_with_disassembly import ROOT, expected_portrait
from compare_events_with_disassembly import read_rows

EXTRACTED = ROOT / "extracted"
WIDTH, HEIGHT = 48, 64
USES_CARD = "PortraitDataUseClassCard"


def read(name):
    return json.loads((EXTRACTED / name).read_text(encoding="utf-8"))


def arrivals(steps):
    """Who comes in the events, also in those that depend on another."""
    if isinstance(steps, list):
        return set().union(*map(arrivals, steps))
    if not isinstance(steps, dict):
        return set()
    own = {steps["characterId"]} if steps.get("step") == "arrive" else set()
    return own.union(*map(arrivals, steps.values()))


def units_of_prologue():
    chapter = read("chapters/prologue.json")
    ids = {unit["characterId"] for unit in chapter["startingUnits"] + chapter["arrivingUnits"]}
    return ids | arrivals(read("chapters/prologue-events.json"))


def main(folder):
    ids = units_of_prologue()
    found = {int(path.stem) for path in (EXTRACTED / "unit-portraits").glob("*.png")}
    if found != ids:
        sys.exit(f"The units of the prologue are {sorted(ids)}, and there are portraits of {sorted(found)}.")

    # The sheet changes a color of every portrait but the cards, and says where in the palettes, which start at $0200.
    # That of the portraits is the fifth of the sprites.
    code = (folder / "engine/menus/status_screen/open.asm").read_text(encoding="utf-8")
    color, position = re.findall(r"cmp #\$00F3\n\s*beq \+\n\s*lda #\$([0-9A-F]{4})\n\s*sta \$([0-9A-F]{4}),b", code)[0]
    parts = [int(color, 16) >> shift & 31 for shift in (0, 5, 10)]
    changed = ((int(position, 16) - 0x200 - 4 * 32) // 2, (*(part * 8 + part // 4 for part in parts), 255))

    data = read_rows(folder / "data/character/PortraitDataIDs.csv")
    cards = read_rows(folder / "data/class/ClassPortraitDataIDs.csv")
    classes = {character["id"]: character["classId"] for character in read("characters.json")}
    with_card = 0
    for number in sorted(ids):
        name, replaced = data[number - 1][1], changed
        if name == USES_CARD:
            name, replaced = cards[classes[number]][1], None
            with_card += 1
        (width, _), pixels = expected_portrait(folder, name, replaced)
        expected = [pixels[y * width + x] for y in range(HEIGHT) for x in range(WIDTH)]
        actual = Image.open(EXTRACTED / f"unit-portraits/{number}.png")
        if actual.size != (WIDTH, HEIGHT) or list(actual.getdata()) != expected:
            sys.exit(f"The portrait of character {number} differs from {name} or its palette.")
        print(f"  Character {number}: {name}.")
    print(f"{len(ids)} portraits, {with_card} of them cards, {len(ids) * WIDTH * HEIGHT} pixels. No differences.")


if __name__ == "__main__":
    main(Path(sys.argv[1]).resolve())
