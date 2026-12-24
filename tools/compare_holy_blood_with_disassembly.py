#!/usr/bin/env python3
"""Compares the extracted holy blood with the FE4 disassembly.

Usage: compare_holy_blood_with_disassembly.py <disassembly folder> [extracted folder]

Compares the weapon type, holy weapon, growth bonuses and weapon bonuses of every
bloodline. Holy weapons are matched by their place in the disassembly's item
table. It shares nothing with the extractor on purpose. Exits with 1 if anything
differs.
"""

import csv
import json
import sys
from pathlib import Path

BLOODLINES = 13
VALUES = BLOODLINES * 16
STATS = {
    "HP": "hp", "Str": "strength", "Mag": "magic", "Skl": "skill",
    "Spd": "speed", "Def": "defense", "Res": "resistance", "Luck": "luck",
}
# The bloodlines the extracted data spells in another way.
SPELLINGS = {"odo": "od", "thord": "thrud"}


def read_csv(path):
    with open(path, encoding="utf-8", newline="") as file:
        return [row for row in csv.reader(file) if row]


def read_expected(source):
    items = [row[0] for row in read_csv(source / "data/item/ItemData.csv")[1:]]
    header, *rows = read_csv(source / "data/character/HolyBloodData.csv")
    expected = {}
    for label, *values in rows:
        name = label.removesuffix("Blood").lower()
        name = SPELLINGS.get(name, name)
        for column, value in zip(header[1:], values, strict=True):
            if column == "BoostedWeaponRank":
                expected[name, "weaponType"] = value.removeprefix("WeaponType").lower()
            elif column == "HolyWeapon":
                expected[name, "holyItemId"] = items.index(value)
            elif column.endswith("Growth"):
                expected[name, f"growths.{STATS[column.removesuffix('Growth')]}"] = int(value)
            else:
                expected[name, f"weaponBonus.{STATS[column.removesuffix('Boost')]}"] = int(value)
    return expected


def read_actual(path):
    actual = {}
    for row in json.loads(path.read_text(encoding="utf-8"))["bloodlines"]:
        name = row["bloodline"]
        actual[name, "weaponType"] = row["weaponType"]
        actual[name, "holyItemId"] = row["holyItemId"]
        for group in ("growths", "weaponBonus"):
            for stat, value in row[group].items():
                actual[name, f"{group}.{stat}"] = value
    return actual


def main():
    if len(sys.argv) not in (2, 3):
        sys.exit(__doc__)
    extracted = Path(sys.argv[2] if len(sys.argv) == 3 else "extracted")
    expected = read_expected(Path(sys.argv[1]))
    actual = read_actual(extracted / "holy-blood.json")
    mismatches = []
    if len(expected) != VALUES:
        mismatches.append(f"the disassembly has {len(expected)} values, not {VALUES}")
    for key, value in expected.items():
        found = actual.pop(key, None)
        if found != value:
            mismatches.append(f"{' '.join(key)}: extracted {found!r}, expected {value!r}")
    # The original's holy weapons have no HP or luck, so the extracted ones must be 0.
    for key, value in actual.items():
        if key[1] not in ("weaponBonus.hp", "weaponBonus.luck") or value != 0:
            mismatches.append(f"{' '.join(key)}: extracted {value!r}, expected nothing")
    print(*mismatches, sep="\n", end="\n" if mismatches else "")
    print(f"{len(expected)} values compared, {len(mismatches)} mismatches.")
    sys.exit(1 if mismatches else 0)


if __name__ == "__main__":
    main()
