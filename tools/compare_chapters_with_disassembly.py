#!/usr/bin/env python3
"""Compares the extracted prologue with the FE4 disassembly.

Usage: compare_chapters_with_disassembly.py <disassembly folder> [extracted folder]

Compares every value of the armies, the castles and villages, and the units. It
reads the disassembly's own files, not the ROM, and shares nothing with the
extractor on purpose. Exits with 1 if anything differs.
"""

import csv
import json
import re
import sys
from pathlib import Path

RELATIONS = {"Enemies": "enemy", "Allies": "allied", "Neutral": "neutral"}


def read_rows(path):
    with open(path, encoding="utf-8") as file:
        return list(csv.reader(file))[1:]


def read_names(path):
    """The text of each label, without the end of line."""
    return dict(re.findall(r'^\s*(\w+)\s+\.text "(.*?)\\n"', path.read_text(encoding="utf-8"), re.M))


def section(text, label):
    """What follows a label, up to the next one of the same kind."""
    after = re.split(rf"^\s*{label} ;", text, flags=re.M)[1]
    return re.split(r"^\s*a\w+ ;", after, flags=re.M)[0]


def read_expected(source):
    script = (source / "events/ChapterPrologue.asm").read_text(encoding="utf-8")
    opening = (source / "events/ChapterPrologue/EventPrologueOpening.asm").read_text(encoding="utf-8")
    slots = {name: int(value) for name, value in re.findall(r"(FS_\w+)\s*:=\s*(\d+)", script)}
    # Each kind of character has its own column for the name.
    characters = {
        "".join(row[:3]): number
        for number, row in enumerate(read_rows(source / "data/character/CharacterData.csv"), start=1)
    }
    location_ids = {row[0]: number for number, row in enumerate(read_rows(source / "data/chapter/ChapterPrologueLocationData.csv"))}
    army_names = read_names(source / "text/menutext/FactionNames.asm")
    castle_names = read_names(source / "text/menutext/CastleNames.asm")
    groups = dict(read_rows(source / "data/chapter/FactionGroupPointers.csv"))

    armies = {}
    for slot, group in re.findall(r"LOAD_FACTION_GROUP (\w+),\s*(\w+)", script):
        text = section(script, groups[group])
        name = re.search(r"\.structFactionGroupData ([$\w]+)", text)[1]
        army = {} if name == "$FF" else {"japaneseName": army_names[name]}
        if home := re.search(r"_Locations ;.*?\.word (\w+)", text, re.S):
            army["homeCastle"] = location_ids[home[1]]
        armies[slots[slot]] = army
    count = len(armies)
    table = [["own" if one == other else "neutral" for other in range(count)] for one in range(count)]
    start = section(script, "aChapterPrologueOpeningEvent")
    for kind, one, other in re.findall(r"macroSetFactions(\w+)\s*\[(\w+),\s*(\w+)\]", start):
        table[slots[one]][slots[other]] = table[slots[other]][slots[one]] = RELATIONS[kind]
    for number, army in armies.items():
        army["relations"] = table[number]

    # The castles have no gold, and the disassembly calls the villages' kind by its name.
    types = (source / "engine/map/locations.asm").read_text(encoding="utf-8")
    gold = {
        kind: int(re.search(rf"^\s*a{kind}LocationTypeData ;.*?\.structEventLocationType (\d+),", types, re.S | re.M)[1])
        for kind in ("Castle", "Village")
    }

    def read_tiles(label):
        """The rows of tiles after a label. The first line is their size."""
        lines = re.search(rf"^\s*{label} ;.*\n\s*\.byte (\d+), (\d+)\s*\n((?:\s*\.word .*\n)+)", types, re.M)
        rows = [
            [None if word == "$FFFF" else int(word[1:], 16) for word in re.findall(r"\$\w+", line)]
            for line in lines[3].splitlines()
        ]
        assert [len(rows)] + [len(row) for row in rows] == [int(lines[2])] + [int(lines[1])] * len(rows), label
        return rows

    def read_damage(kind, number):
        labels = [f"a{kind}DestroyedTileData"]
        if kind == "Village":
            # Four orders, and nine states in each. Their labels count the raids.
            labels = [f"aVillageDestroyedPattern{number % 4 + 1}State{raid}Tiles" for raid in range(1, 10)] + labels
        return [read_tiles(label) for label in labels]

    with open(source / "gfx/maps/acChapterMapPrologueLayout.csv", encoding="utf-8") as file:
        layout = [[int(cell, 16) % 1024 for cell in row] for row in csv.reader(file)]

    def read_banner(x, y):
        """The tiles that show who has a castle. A tile of its wall, one above and two to the left, tells its look."""
        look = {0x50: 1, 0x53: 2, 0x56: 3}[layout[y - 1][x - 2]]
        lines = re.search(rf"^\s*aCastle{look}BannerTileIndexes ;.*\n\s*((?:\s*\.word \$\w+\n){{4}})", types, re.M)[1]
        tiles = [int(word, 16) for word in re.findall(r"\$(\w+)", lines)]
        return {"x": x, "y": y} | dict(zip(("own", "enemy", "allied", "neutral"), tiles))

    # The comment on each line of the table says which castle it is for.
    courtyard = (source / "engine/castle/courtyard.asm").read_text(encoding="utf-8")
    song_numbers = dict(re.findall(r"^\s*(SONG_CASTLE_TOWN_\w+)\s*= \$(\w+)", (source / "include/Sound.h").read_text(encoding="utf-8"), re.M))
    town_songs = {
        castle: int(song_numbers[song], 16) for song, castle in re.findall(r"\.word (SONG_CASTLE_TOWN_\w+)\s*; (\w+)", courtyard)
    }

    locations = []
    pattern = r"\.structChapter(Castle|Village)LocationEntry (\w+),(?: (\w+),)? \[(\d+), (\d+)\](?:, ([^,\n]+),)?"
    for kind, name, title, x, y, facilities in re.findall(pattern, script):
        location = {"id": location_ids[name], "kind": kind.lower()}
        if title:
            location["japaneseName"] = castle_names[title.removesuffix("Name")]
        locations.append(location | {"x": int(x), "y": int(y), "gold": gold[kind]})
        # It starts one tile above and to the left.
        locations[-1]["damage"] = [
            {"x": int(x) - 1, "y": int(y) - 1, "tiles": tiles} for tiles in read_damage(kind, location["id"])
        ]
        if kind == "Castle":
            names = re.findall(r"CastleFacility(\w+)", facilities)
            locations[-1]["services"] = sorted(name[0].lower() + name[1:] for name in names)
            locations[-1]["banner"] = read_banner(int(x) + 1, int(y) + 2)
            locations[-1]["townSong"] = town_songs[title.removesuffix("Name")]
        if kind == "Village":
            locations[-1]["closed"] = {"x": int(x) - 1, "y": int(y) - 1, "tiles": read_tiles("aVillageClosedTiles")}

    def number(text):
        return int(text.replace("$", "0x"), 0)

    def read_group(name):
        units = []
        for _, character, x, y, leader, ai, slot, formation in read_rows(source / f"data/eventunit/ChapterPrologue/{name}.csv"):
            if character == "UNITEntryEnd":
                break
            unit = {
                "characterId": characters[character], "x": int(x), "y": int(y), "army": slots[slot],
                "isLeader": number(leader) % 2 == 1, "ai": number(ai),
            }
            if formation != "UNITFormationNone":
                unit["formation"] = number(formation)
            units.append(unit)
        return units

    placed = [
        {"characterId": characters[name], "x": int(x), "y": int(y), "army": 0, "isLeader": False}
        for name, x, y in re.findall(r"SET_UNIT_POSITION (\w+), \$FF, \[(\d+), (\d+)\]", opening)
    ]
    return {
        "mapWidth": 64,
        "mapHeight": 32,
        "armies": [armies[number] for number in range(count)],
        "locations": locations,
        "startingUnits": placed + read_group("UNITGroupDataPrologueStart"),
        "arrivingUnits": read_group("UNITGroupDataPrologueEvans"),
    }


def compare(where, actual, expected, mismatches):
    """Returns how many values were compared, and adds those that differ to the list."""
    if isinstance(expected, dict) and isinstance(actual, dict):
        keys = expected | actual
        return sum(compare(f"{where}.{key}", actual.get(key), expected.get(key), mismatches) for key in keys)
    if isinstance(expected, list) and isinstance(actual, list) and len(actual) == len(expected):
        return sum(compare(f"{where}[{i}]", one, other, mismatches) for i, (one, other) in enumerate(zip(actual, expected)))
    if actual != expected or type(actual) is not type(expected):
        mismatches.append(f"{where}: extracted {actual!r}, expected {expected!r}")
    return 1


def main():
    if len(sys.argv) not in (2, 3):
        sys.exit(__doc__)
    extracted = Path(sys.argv[2] if len(sys.argv) == 3 else "extracted")
    actual = json.loads((extracted / "chapters/prologue.json").read_text(encoding="utf-8"))
    # The disassembly has no English names. compare_english_names.py compares them.
    for named in actual["armies"] + actual["locations"]:
        named.pop("englishName", None)
    mismatches = []
    count = compare("prologue", actual, read_expected(Path(sys.argv[1])), mismatches)
    print(*mismatches, sep="\n", end="\n" if mismatches else "")
    print(f"{count} values compared, {len(mismatches)} mismatches.")
    sys.exit(1 if mismatches else 0)


if __name__ == "__main__":
    main()
