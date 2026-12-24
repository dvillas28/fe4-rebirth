#!/usr/bin/env python3
"""Compares the extracted combat tables with the FE4 disassembly.

Usage: compare_combat_with_disassembly.py <disassembly folder> [extracted folder]

Compares the weaknesses of every class, the weapon triangle, the leadership
bonuses, the siblings and trios that attack together and the critical chance
they give. It shares nothing with the extractor on purpose. Exits with 1 if
anything differs.
"""

import csv
import json
import re
import sys
from pathlib import Path

CLASSES = 72
WEAPON_TYPES = ["sword", "lance", "axe", "bow", "staff", "fire", "thunder", "wind", "light", "dark"]
# What the disassembly calls each weakness, by how its name starts.
WEAKNESSES = {"Cavalier": "cavalry", "Flier": "fliers", "Dragon": "dragons", "Armor": "armor", "Mage": "mages"}
LABEL = re.compile(r"^\s+(a\w+)(?=\s|$)(.*)$")


def read_csv(path):
    with open(path, encoding="utf-8", newline="") as file:
        return [row for row in csv.reader(file) if row]


def read_tables(path):
    """The values after each label of an assembly file, until the next one."""
    tables, values = {}, None
    for line in path.read_text(encoding="utf-8").splitlines():
        line = line.split(";")[0]
        label = LABEL.match(line)
        if label:
            values = tables.setdefault(label[1], [])
            line = label[2]
        found = re.match(r"\s*\.(?:byte|char|word|addr)\s+(.+)", line)
        if found and values is not None:
            values += [value.strip().removeprefix("<>") for value in found[1].split(",")]
        elif line.strip() and not label:
            values = None
    return tables


def read_groups(tables, pointers, ids):
    groups = []
    for entry in tables[pointers]:
        if entry != "0":
            groups.append([ids[name] for name in tables[entry] if name != "0"])
    return groups


def read_expected(source):
    header, *rows = read_csv(source / "data/class/ClassTables.csv")
    column = header.index("ClassWeakness")
    # The first column is the class, which the header takes for the kind of table.
    weaknesses = [
        [kind for name, kind in WEAKNESSES.items() if name in row[column]] for row in rows
    ]
    for row, kinds in zip(rows, weaknesses):
        if len(kinds) != row[column].count("Effectiveness"):
            sys.exit(f"The weakness {row[column]} of {row[0]} is not one this program knows.")

    characters = read_csv(source / "data/character/CharacterData.csv")[1:]
    # Each kind of character has its name in a column of its own.
    ids = {next(name for name in row[:3] if name): number for number, row in enumerate(characters, 1)}
    stats = read_tables(source / "engine/battle/battle_stats.asm")
    battle = read_tables(source / "engine/battle/battle.asm")
    together = read_tables(source / "engine/battle/scripted_crits.asm")
    sibling, lover, trio = (int(value) for value in battle["aScriptedCritChanceBoosts"][:3])
    return {
        "classWeaknesses": weaknesses,
        "weaponTriangle": [
            [
                value.removeprefix("WeaponType").lower()
                for value in stats[f"a{kind.capitalize()}WeaponDisadvantage"]
                if value != "-1"
            ]
            for kind in WEAPON_TYPES
        ],
        "leadershipBonuses": [int(value) for value in battle["aLeaderShipBonusTable"]],
        "siblings": read_groups(together, "aSiblingCritEntryPointers", ids),
        "triangleAttacks": read_groups(together, "aTriangleAttackEntryPointers", ids),
        "criticalBonuses": {"sibling": sibling, "lover": lover, "triangleAttack": trio},
    }


def main():
    if len(sys.argv) not in (2, 3):
        sys.exit(__doc__)
    extracted = Path(sys.argv[2] if len(sys.argv) == 3 else "extracted")
    expected = read_expected(Path(sys.argv[1]))
    actual = json.loads((extracted / "combat.json").read_text(encoding="utf-8"))
    mismatches, compared = [], 0
    if len(expected["classWeaknesses"]) != CLASSES:
        mismatches.append(f"the disassembly has {len(expected['classWeaknesses'])} classes, not {CLASSES}")
    if actual.keys() != expected.keys():
        mismatches.append(f"extracted {sorted(actual)}, expected {sorted(expected)}")
    for name, rows in expected.items():
        found = actual.get(name, [])
        if isinstance(rows, dict):
            rows, found = sorted(rows.items()), sorted(dict(found).items())
        if len(found) != len(rows):
            mismatches.append(f"{name}: extracted {len(found)} rows, expected {len(rows)}")
        for number, (row, other) in enumerate(zip(rows, found)):
            compared += 1
            if row != other:
                mismatches.append(f"{name}[{number}]: extracted {other}, expected {row}")
    print(*mismatches, sep="\n", end="\n" if mismatches else "")
    print(f"{compared} rows compared, {len(mismatches)} mismatches.")
    sys.exit(1 if mismatches else 0)


if __name__ == "__main__":
    main()
