#!/usr/bin/env python3
"""Compares the extracted seats of the home castle with the FE4 disassembly.

Usage: compare_castle_seats_with_disassembly.py <disassembly folder> [extracted folder]

Compares who sits in each of the 24 seats of each generation, and checks it
against the table that goes the other way, from the character to its seat. It
shares nothing with the extractor on purpose. Exits with 1 if anything differs.
"""

import json
import re
import sys
from pathlib import Path

SEATS = 24
GENERATIONS = {"firstGeneration": "Gen1", "secondGeneration": "Gen2"}


def read_table(source, label):
    """Returns the 16-bit values after a label, written as words or as bytes."""
    text = re.sub(r";.*", "", source.split(f"      {label} ;", 1)[1])
    data = []
    for kind, values in re.findall(r"^\s*\.(word|byte) (.*)$", text, re.MULTILINE):
        for value in re.findall(r"\$([0-9A-F]+)", values):
            data += int(value, 16).to_bytes(2 if kind == "word" else 1, "little")
        if len(data) >= SEATS * 2:
            break
    return [data[i] | data[i + 1] << 8 for i in range(0, SEATS * 2, 2)]


def main():
    if len(sys.argv) not in (2, 3):
        sys.exit(__doc__)
    extracted = Path(sys.argv[2] if len(sys.argv) == 3 else "extracted")
    source = (Path(sys.argv[1]) / "engine/castle/courtyard.asm").read_text(encoding="utf-8")
    actual = json.loads((extracted / "castle-seats.json").read_text(encoding="utf-8"))
    mismatches = []
    for name, label in GENERATIONS.items():
        characters = read_table(source, f"aCastleGridCharacters{label}")
        seats = read_table(source, f"aCastleCourtyardSpots{label}")
        if len(actual[name]) != SEATS:
            mismatches.append(f"{name} has {len(actual[name])} seats, not {SEATS}")
        for seat, (found, character) in enumerate(zip(actual[name], characters)):
            if found != character + 1:
                mismatches.append(f"{name}[{seat}]: extracted {found}, expected {character + 1}")
            if seats[found - 1] != seat:
                mismatches.append(f"{name}[{seat}]: character {found} sits in {seats[found - 1]}")
    print(*mismatches, sep="\n", end="\n" if mismatches else "")
    print(f"{SEATS * len(GENERATIONS)} seats compared, {len(mismatches)} mismatches.")
    sys.exit(1 if mismatches else 0)


if __name__ == "__main__":
    main()
