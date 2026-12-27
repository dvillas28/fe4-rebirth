#!/usr/bin/env python3
"""Compares the extracted data with the tables of the FE4 disassembly.

Usage: compare_with_disassembly.py <disassembly folder> [extracted folder]

Shares nothing with the extractor on purpose, so that a mistake in one shows up
as a mismatch with the other. Exits with 1 if any value differs.
"""

import csv
import json
import re
import sys
from pathlib import Path

STATS = ["hp", "strength", "magic", "skill", "speed", "defense", "resistance", "luck"]
WEAPONS = ["Sword", "Lance", "Axe", "Bow", "Staff", "Fire", "Thunder", "Wind", "Light", "Dark"]
TARGETS = ["cavalry", "fliers", "dragons", "armor", "mages"]
KINDS = {"Static": "static", "Dynamic": "child", "Holy": "holy", "Enemy": "enemy"}
GENDERS = {"GenderMale": "male", "GenderFemale": "female", "Genderless": "none"}

# Names this project spells differently from the disassembly.
RENAMED = {
    "poW": "prisonerOfWar",
    "unused3": "unused",
    "odo": "od",
    "thord": "thrud",
    "helEffect": "hel",
    "greatShield": "pavise",
}


class Comparison:
    def __init__(self):
        self.count = 0
        self.mismatches = []

    def check(self, where, extracted, expected):
        self.count += 1
        if extracted != expected:
            self.mismatches.append(f"{where}: extracted {extracted!r}, expected {expected!r}")


class Disassembly:
    def __init__(self, folder):
        self.folder = folder
        self.constants = {}
        for header in ("Characters", "Classes", "Items"):
            for line in (folder / f"include/{header}.h").read_text(encoding="utf-8").splitlines():
                match = re.match(r"\s*(\w+)\s*=\s*(?:bits\()?(\$?)([0-9A-Fa-f]+)\)?", line)
                if match:
                    self.constants[match[1]] = int(match[3], 16 if match[2] else 10)

    def table(self, path):
        with open(self.folder / path, encoding="utf-8") as file:
            header, *rows = csv.reader(file)
        return header, [[cell.strip() for cell in row] for row in rows if any(cell.strip() for cell in row)]

    def names(self, file):
        text = (self.folder / f"text/menutext/{file}.asm").read_text(encoding="utf-8")
        return dict(re.findall(r'^\s*(\w+)\s+\.text\s+"(.*?)\\n"', text, re.M))

    def number(self, text):
        if text in self.constants:
            return self.constants[text]
        return int(text[1:], 16) if text.startswith("$") else int(text)


def ours(name):
    name = name[0].lower() + name[1:]
    return RENAMED.get(name, name)


def flags(cells, affix):
    """The names in cells such as 'UnitSkill2Critical | UnitSkill2Accost'."""
    names = [name.strip() for cell in cells for name in cell.split("|")]
    return sorted(ours(re.sub(affix, "", name)) for name in names if name and name != "None")


def column(stat):
    return "HP" if stat == "hp" else stat.capitalize()


def compare_classes(source, classes, result):
    header, rows = source.table("data/class/ClassData.csv")
    names = source.names("ClassNames")
    result.check("class count", len(classes), len(rows))
    for row, extracted in zip(rows, classes):
        name, fields = row[0], dict(zip(header[1:], row[1:]))
        for stat in STATS[:7]:
            result.check(f"{name} {stat}", extracted["baseStats"][stat], source.number(fields[column(stat)]))
            result.check(
                f"{name} {stat} growth", extracted["growths"][stat], source.number(fields[column(stat) + "Growth"]))
        for weapon in WEAPONS:
            rank = ours(fields[weapon + "Rank"].removeprefix("WeaponRank"))
            result.check(f"{name} {weapon} rank", extracted["weaponRanks"][ours(weapon)], rank)
        result.check(f"{name} promotion", extracted["promotionLevel"], source.number(fields["PromotionLevel"]))
        result.check(f"{name} movement", extracted["movement"], source.number(fields["Movement"]))
        result.check(
            f"{name} movement type", extracted["movementType"], ours(fields["MovementType"].removeprefix("MovementType")))
        result.check(f"{name} money", extracted["rawMoney"], source.number(fields["Money"]))
        result.check(f"{name} skills", sorted(extracted["skills"]), flags([fields["Skills"]], "ClassSkill"))
        if name in names:
            result.check(f"{name} name", extracted["japaneseName"], names[name])


def one_space(text):
    """The disassembly keeps the spaces that pad each line."""
    return re.sub("　+", "　", text).strip("　")


def compare_items(source, items, result):
    header, rows = source.table("data/item/ItemData.csv")
    names = source.names("ItemNames")
    texts = source.names("ItemDescriptions")
    descriptions = {
        row[0].removesuffix("Description"): one_space(texts[re.search(r"\.(\w+)", row[1])[1]])
        for row in source.table("data/item/ItemDescriptionOffsets.csv")[1]}
    item_ids = {row[0] or row[1]: index for index, row in enumerate(rows)}
    broken_rows = {row[0]: dict(zip(("Holy", "A", "B", "C"), (item_ids[item] for item in row[1:])))
                   for row in source.table("data/item/BrokenWeaponData.csv")[1]}
    # Each type points to a row, and two of them share one.
    broken_items = {
        "WeaponType" + row[0].removeprefix("BrokenWeapon"):
            broken_rows[re.search(r"\.(\w+)BrokenWeaponDataEntry", row[1])[1]]
        for row in source.table("data/item/BrokenWeaponOffsets.csv")[1]}
    result.check("item count", len(items), len(rows))
    for row, extracted in zip(rows, items):
        name, fields = row[0] or row[1], dict(zip(header[2:], row[2:]))
        durability = source.number(fields["Durability"])
        bonus = fields["StatBonuses"]
        result.check(
            f"{name} type", extracted["equipmentType"], ours(fields["EquipmentType"].removeprefix("EquipType")))
        result.check(f"{name} durability", extracted.get("durability"), None if durability == 0xFF else durability)
        result.check(f"{name} cost", extracted["cost"], source.number(fields["Cost"]))
        result.check(f"{name} rank", extracted["rank"], ours(fields["WeaponRank"].removeprefix("WeaponRank")))
        result.check(f"{name} bonus", extracted["statBonusId"], 0 if bonus == "None" else source.number(bonus))
        result.check(f"{name} skills", sorted(extracted["skills"]), flags([fields["Skills"]], "ItemSkill"))
        label = fields["Name"].removesuffix("Name")
        if label in names:
            result.check(f"{name} name", extracted["japaneseName"], names[label])
        result.check(f"{name} description", extracted.get("japaneseDescription"), descriptions[label] or None)
        if not fields["WeaponType"]:
            result.check(f"{name} does not break", "brokenItemId" in extracted, False)
            result.check(f"{name} is no weapon", "weapon" in extracted, False)
            continue

        weapon = extracted["weapon"]
        rank = fields["WeaponRank"].removeprefix("WeaponRank")
        result.check(
            f"{name} broken", extracted["brokenItemId"], broken_items[fields["WeaponType"]][rank])
        result.check(f"{name} weapon type", weapon["type"], ours(fields["WeaponType"].removeprefix("WeaponType")))
        for field in ("Might", "Accuracy", "Weight", "MinRange", "MaxRange"):
            result.check(f"{name} {field}", weapon[ours(field)], source.number(fields[field]))
        result.check(f"{name} trait", weapon["trait"], ours(fields["Traits"].removeprefix("WeaponTrait")))
        expected = 0
        if fields["Effectiveness"] != "None":
            for target in fields["Effectiveness"].split("|"):
                expected |= source.number(target.strip())
        result.check(
            f"{name} effectiveness", sum(1 << TARGETS.index(target) for target in weapon["effectiveAgainst"]), expected)


def compare_skill_descriptions(source, data, result):
    pointers = (source.folder / "engine/menus/status_screen/names.asm").read_text(encoding="utf-8")
    table = pointers.split("      aSkillDescriptionPointers ;", 1)[1].split(".endsection", 1)[0]
    names = re.findall(r"^\s*\.long (?:0|aSkillDescription(\w+))$", table, re.M)
    strings = dict(re.findall(
        r'^strSkillDescription(\w+) = "(.*?)\\n"',
        (source.folder / "text/menutext/strings/StatusScreen.asm").read_text(encoding="utf-8"), re.M))
    expected = {ours(name): one_space(strings[name]) for name in names if name}
    extracted = {row["skill"]: row["japanese"] for row in data["skills"]}
    result.check("described skills", list(extracted), list(expected))
    result.check("every description has a skill", len(expected), len(strings))
    for skill, text in expected.items():
        result.check(f"{skill} description", extracted.get(skill), text)


def read_destined_lovers(source, names):
    """Who loves whom from the start, in both directions. The table marks it with -2."""
    men, rows = source.table("data/character/Gen1LoveBases.csv")
    pairs = [(row[0], man) for row in rows for man, love in zip(men[1:], row[1:]) if love == "-2"]
    return {names.index(one) + 1: names.index(other) + 1 for pair in pairs for one, other in (pair, pair[::-1])}


def compare_characters(source, characters, result):
    header, rows = source.table("data/character/CharacterData.csv")
    names = source.names("CharacterNames")
    class_ids = {row[0]: index for index, row in enumerate(source.table("data/class/ClassData.csv")[1])}
    item_ids = {row[0] or row[1]: index for index, row in enumerate(source.table("data/item/ItemData.csv")[1])}
    player_items = {row[0]: item_ids[row[1]] for row in source.table("data/item/PlayerItemTable.csv")[1]}
    drops = {row[0]: index for index, row in enumerate(source.table("data/item/PlayerItemTable.csv")[1], start=1)}
    result.check("character count", len(characters), len(rows))
    lovers = read_destined_lovers(source, [row[0] or row[1] or row[2] for row in rows])
    for row, extracted in zip(rows, characters):
        name, fields = row[0] or row[1] or row[2], dict(zip(header[3:], row[3:]))
        kind = fields["Type"].removeprefix("UnitType")
        items = player_items if kind in ("Static", "Dynamic") else item_ids
        equipment = [fields[slot] for slot in ("Equipment1", "Equipment2")]
        result.check(f"{name} kind", extracted["kind"], KINDS[kind])
        result.check(f"{name} ID", extracted["id"], source.number(fields["CharacterID"]))
        result.check(f"{name} class", extracted["classId"], class_ids[fields["Class"]])
        result.check(f"{name} destined lover", extracted.get("destinedLoverId"), lovers.get(extracted["id"]))
        result.check(f"{name} level", extracted["level"], source.number(fields["Level"]))
        result.check(f"{name} gender", extracted["gender"], GENDERS[fields["Gender"]])
        result.check(f"{name} items", extracted["itemIds"], [items[item] for item in equipment if item != "NoItem"])
        numbers = [drops[item] for item in equipment if item != "NoItem"] if items is player_items else None
        result.check(f"{name} item numbers", extracted.get("itemNumbers"), numbers)
        label = fields["CharacterName"].removesuffix("Name")
        if label in names:
            result.check(f"{name} name", extracted["japaneseName"], names[label])
        if kind != "Dynamic":
            result.check(f"{name} stars", extracted["leadershipStars"], source.number(fields["LeadershipStars"]))
        if kind == "Enemy":
            result.check(f"{name} drop", extracted.get("dropItemId"), player_items.get(fields["Drops"]))
            result.check(f"{name} drop number", extracted.get("dropId"), drops.get(fields["Drops"]))
        if kind in ("Static", "Holy"):
            result.check(f"{name} unique item", extracted.get("dropItemId"), player_items.get(fields["UniqueEquipment"]))
            result.check(f"{name} unique item number", extracted.get("dropId"), drops.get(fields["UniqueEquipment"]))
            compare_full_character(source, name, fields, extracted, result)


def compare_full_character(source, name, fields, extracted, result):
    for stat in STATS:
        result.check(f"{name} {stat}", extracted["personalStats"][stat], source.number(fields[column(stat)]))
        result.check(
            f"{name} {stat} growth",
            extracted["personalGrowths"][stat],
            source.number(fields[column(stat) + "Growth"]))
    skills = flags([fields["Skills1"], fields["Skills2"], fields["Skills3"]], r"UnitSkill\d")
    result.check(f"{name} skills", sorted(extracted["skills"]), skills)
    blood = flags([fields["HolyBlood1"], fields["HolyBlood2"]], "Blood$")
    result.check(
        f"{name} blood",
        sorted((one["isMajor"], one["bloodline"]) for one in extracted["holyBlood"]),
        sorted((one.startswith("major"), ours(one[5:])) for one in blood))
    result.check(f"{name} money", extracted["rawMoney"], source.number(fields["Money"]))
    result.check(f"{name} generation", extracted["generationId"], source.number(fields["GenerationID"]))
    result.check(f"{name} father", extracted["fatherId"], source.number(fields["FatherID"]))


def main():
    if len(sys.argv) not in (2, 3):
        sys.exit(__doc__)
    source = Disassembly(Path(sys.argv[1]))
    extracted = Path(sys.argv[2] if len(sys.argv) == 3 else "extracted")
    result = Comparison()
    for name, compare in (("classes", compare_classes), ("items", compare_items), ("characters", compare_characters),
                          ("skills", compare_skill_descriptions)):
        compare(source, json.loads((extracted / f"{name}.json").read_text(encoding="utf-8")), result)

    print(*result.mismatches, sep="\n", end="\n" if result.mismatches else "")
    print(f"{result.count} values compared, {len(result.mismatches)} mismatches.")
    sys.exit(1 if result.mismatches else 0)


if __name__ == "__main__":
    main()
