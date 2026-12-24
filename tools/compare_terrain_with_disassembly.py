#!/usr/bin/env python3
"""Compares the extracted terrains with the FE4 disassembly.

Usage: compare_terrain_with_disassembly.py <disassembly folder> [extracted folder]

Compares every movement cost index, avoid modifier, cost and name. Rows and
columns are matched by what the disassembly calls them, not by their position. It
reads the disassembly's own files, not the ROM, and shares nothing with the
extractor on purpose. Exits with 1 if anything differs.
"""

import csv
import json
import re
import sys
from pathlib import Path

CANNOT_ENTER = 0x80
MISSING = object()
# How many values each group has. Reading fewer means the comparison itself is wrong.
EXPECTED_COUNTS = {"movement cost indexes": 390, "avoid modifiers": 52, "costs": 8, "names": 26}
# The disassembly numbers these by their order in the file.
AVOID_TABLES = {"Ground": 0, "Flying": 1}
# The one terrain whose name has another label.
NAME_LABELS = {"CastleGate1": "CastleGate"}


def number(text):
    return int(text.replace("$", "0x"), 0)


def read_constants(path, prefix):
    """The number of each constant that starts with a prefix, by the rest of its name."""
    found = re.findall(rf"^\s*{prefix}(\w+)\s*=\s*(\$?[0-9A-Fa-f]+)", path.read_text(encoding="utf-8"), re.M)
    return {name: number(value) for name, value in found}


def read_table(path, terrains):
    """Each value of a table, by the name of its row and the number of its terrain."""
    with open(path, encoding="utf-8", newline="") as file:
        header, *rows = csv.reader(file)
    columns = [terrains[name.removeprefix("Terrain")] for name in header[1:]]
    return {
        (row[0], column): number(value)
        for row in rows if row
        for column, value in zip(columns, row[1:], strict=True)
    }


def read_expected(source):
    terrains = read_constants(source / "include/Terrain.h", "Terrain")
    movement_types = read_constants(source / "include/Classes.h", "MovementType")
    ids = {terrain: name for name, terrain in terrains.items()}

    indexes = {
        (movement_types[row.removeprefix("MovementType")], terrain, f"{row}, {ids[terrain]}"):
            None if value == CANNOT_ENTER else value
        for (row, terrain), value in read_table(source / "data/terrain/MovementCost.csv", terrains).items()
    }
    avoid = {
        (AVOID_TABLES[row], terrain, f"{row}, {ids[terrain]}"): value
        for (row, terrain), value in read_table(source / "data/terrain/TerrainAvoid.csv", terrains).items()
    }
    code = (source / "engine/map/range_maps.asm").read_text(encoding="utf-8")
    words = re.search(r"^\s*aTileMovementCosts\b.*?\.word ([^\n;]+)", code, re.M | re.S)[1]
    costs = {(index, f"index {index}"): number(word.strip()) for index, word in enumerate(words.split(","))}
    text = (source / "text/menutext/TerrainNames.asm").read_text(encoding="utf-8")
    names = {
        (terrains[NAME_LABELS.get(label, label)], label): name
        for label, name in re.findall(r'^\s*(\w+)\s+\.text "(.*?)\\n"', text, re.M)
    }
    return {"movement cost indexes": indexes, "avoid modifiers": avoid, "costs": costs, "names": names}


def flatten(rows):
    return {(i, j): value for i, row in enumerate(rows) for j, value in enumerate(row)}


def read_actual(path, mismatches):
    data = json.loads(path.read_text(encoding="utf-8"))
    names = {}
    for terrain in data["terrains"]:
        if terrain["id"] in names:
            mismatches.append(f"names: terrain {terrain['id']} is repeated")
        names[terrain["id"]] = terrain.get("japaneseName", MISSING)
    return {
        "movement cost indexes": flatten(data["moveCostIndexes"]),
        "avoid modifiers": flatten(data["avoid"]),
        "costs": dict(enumerate(data["moveCosts"])),
        "names": names,
    }


def show(value):
    return "nothing" if value is MISSING else repr(value)


def compare(group, actual, expected, mismatches):
    """Each key of the expected values ends with a description of the place."""
    if len(expected) != EXPECTED_COUNTS[group]:
        mismatches.append(f"{group}: the disassembly has {len(expected)}, not {EXPECTED_COUNTS[group]}")
    left = dict(actual)
    for (*key, place), value in expected.items():
        found = left.pop(key[0] if len(key) == 1 else tuple(key), MISSING)
        if found is MISSING or found != value or type(found) is not type(value):
            mismatches.append(f"{group}, {place}: extracted {show(found)}, expected {show(value)}")
    mismatches.extend(f"{group}, {key}: extracted {show(value)}, expected nothing" for key, value in left.items())


def main():
    if len(sys.argv) not in (2, 3):
        sys.exit(__doc__)
    extracted = Path(sys.argv[2] if len(sys.argv) == 3 else "extracted")
    mismatches = []
    actual = read_actual(extracted / "terrain.json", mismatches)
    expected = read_expected(Path(sys.argv[1]))
    for group, values in expected.items():
        before = len(mismatches)
        compare(group, actual[group], values, mismatches)
        print(f"{group}: {len(values)} compared, {len(mismatches) - before} mismatches")
    print(*mismatches, sep="\n", end="\n" if mismatches else "")
    print(f"{sum(map(len, expected.values()))} values compared, {len(mismatches)} mismatches.")
    sys.exit(1 if mismatches else 0)


if __name__ == "__main__":
    main()
