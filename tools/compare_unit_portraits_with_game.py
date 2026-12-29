"""Compares the portraits of the sheets of the units with the original game, in Mesen.

It opens the sheets of units of the first turn and compares every pixel that is not transparent. For those that are
far or come later, it changes whose portrait the sheet of Sigurd loads. Needs Pillow and Mesen.
"""

import tempfile
from pathlib import Path

from PIL import Image

from compare_unit_portraits_with_disassembly import units_of_prologue
from mesen import emulator

PORTRAITS = emulator.ROOT / "extracted/unit-portraits"
LEFT, TOP, WIDTH, HEIGHT = 98, 12, 48, 64
# The tile where each one starts.
ON_MAP = {1: (60, 13), 2: (59, 12), 3: (61, 12), 4: (60, 10), 69: (51, 14), 70: (42, 22), 7: (33, 23), 77: (33, 25), 65: (34, 26), 67: (33, 26)}


def main():
    others = sorted(units_of_prologue() - set(ON_MAP))
    # The others first, while the cursor is still on Sigurd.
    sheets = [(*ON_MAP[1], number) for number in others] + [(*tile, 0) for tile in ON_MAP.values()]
    numbers = others + list(ON_MAP)
    total = 0
    with tempfile.TemporaryDirectory() as folder:
        folder = Path(folder)
        (folder / "sheets").write_text("".join(f"{x} {y} {number}\n" for x, y, number in sheets))
        emulator.run("capture_unit_portraits.lua", folder, emulator.find_japanese_rom())
        loaded = [int(line) for line in (folder / "loaded").read_text().split()]
        if loaded != numbers:
            raise SystemExit(f"The sheets loaded the portraits of {loaded} instead of {numbers}.")
        for i, number in enumerate(numbers):
            portrait = Image.open(PORTRAITS / f"{number}.png")
            screen = Image.open(folder / f"{i}.png").convert("RGB").crop((LEFT, TOP, LEFT + WIDTH, TOP + HEIGHT))
            opaque = [(own[:3], other) for own, other in zip(portrait.getdata(), screen.getdata(), strict=True) if own[3]]
            wrong = sum(own != other for own, other in opaque)
            if wrong or not opaque:
                raise SystemExit(f"The portrait of character {number} differs in {wrong} of {len(opaque)} pixels.")
            total += len(opaque)
            print(f"  Character {number}: {len(opaque)} pixels{'' if number in ON_MAP else ', on the sheet of Sigurd'}.")
    print(f"{len(numbers)} portraits, {len(ON_MAP)} of them in the sheet of their own unit, {total} opaque pixels. No differences.")


if __name__ == "__main__":
    main()
