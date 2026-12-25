#!/usr/bin/env python3
"""Compares the extracted plans of the prologue's armies with the FE4 disassembly.

Usage: compare_plans_with_disassembly.py <disassembly folder> [extracted folder]

Compares every step of the plan of each group. It reads the disassembly's own
files, not the ROM, and shares nothing with the extractor on purpose. Exits with
1 if anything differs.
"""

import csv
import json
import re
import sys
from pathlib import Path

TALK = 12


def read_rows(path):
    with open(path, encoding="utf-8") as file:
        return list(csv.reader(file))[1:]


def number(text):
    return int(text.replace("$", "0x"), 0)


def section(text, label):
    """What follows a label, up to the next one of the same kind."""
    after = re.split(rf"^\s*{label} ;.*$", text, flags=re.M)[1]
    return re.split(r"^\s*a\w+ ;", after, flags=re.M)[0]


def read_plan(lines, names):
    """The steps up to the end of the plan. A jump goes to the next line with only a plus sign."""
    steps = []
    for position, line in enumerate(lines):
        command, _, rest = line.partition(" ")
        arguments = [argument.strip() for argument in rest.split(",")] if rest else []
        match command:
            case "+":
                raise ValueError("A plan goes on after where another jumps to.")
            case "AI_END":
                return steps
            case "AI_SET_MODE":
                steps.append({"step": "setMode", "mode": number(arguments[0])})
            case "AI_ATTACK_CASTLE":
                steps.append({"step": "attackCastle", "castle": names[arguments[0]], "mode": number(arguments[1])})
            case "AI_DEFEND_CASTLE":
                steps.append({"step": "defendCastle", "castle": names[arguments[0]], "mode": number(arguments[1])})
            case "AI_TARGET_ALL_FOES":
                steps.append({"step": "attackFoes"})
            case "AI_TARGET_REMAINING_VILLAGES":
                steps.append({"step": "raidVillages"})
            case "AI_CHARGE_IF_ENGAGEABLE_ELSE_HOLD":
                steps.append({"step": "attackOrHold"})
            case "AI_INTERACT_WITH_UNIT" if number(arguments[1]) == TALK:
                steps.append({"step": "talkTo", "characterId": names[arguments[0]]})
            case "AI_JUMP_IF_TURN_REACHED" if arguments[1] == "+":
                then = read_plan(after_jump(lines, position), names)
                steps.append({"step": "ifTurnReached", "turn": number(arguments[0]), "then": then})
            case "AI_JUMP_IF_CHAPTER_EVENT_FLAG_SET" if arguments[0] == "ChapterPrologue" and arguments[2] == "+":
                then = read_plan(after_jump(lines, position), names)
                steps.append({"step": "ifEventHappened", "event": names[arguments[1]], "then": then})
            case _:
                raise ValueError(f"The comparison does not know this step: {line}")
    raise ValueError("A plan does not end.")


def after_jump(lines, position):
    return lines[lines.index("+", position) + 1:]


def read_expected(source):
    script = (source / "events/ChapterPrologue.asm").read_text(encoding="utf-8")
    slots = {name: int(value) for name, value in re.findall(r"(FS_\w+)\s*:=\s*(\d+)", script)}
    names = {name: int(value) for name, value in re.findall(r"(FlagPrologue_\w+)\s*:=\s*(\d+)", script)}
    names |= {
        row[0]: number for number, row in enumerate(read_rows(source / "data/chapter/ChapterPrologueLocationData.csv"))
    }
    names |= {
        "".join(row[:3]): number
        for number, row in enumerate(read_rows(source / "data/character/CharacterData.csv"), start=1)
    }
    groups = dict(read_rows(source / "data/chapter/FactionGroupPointers.csv"))

    armies = {}
    for slot, group in re.findall(r"LOAD_FACTION_GROUP (\w+),\s*(\w+)", script):
        text = section(script, groups[group])
        listed = re.search(r"^\s*_GroupAI ;(.*?)\.word \$FFFF", text, re.S | re.M)
        plans = re.findall(r"\.long (\w+)", listed[1]) if listed else []
        armies[slots[slot]] = {
            str(place): read_plan([line.strip() for line in section(script, plan).splitlines() if line.strip()], names)
            for place, plan in enumerate(plans, start=1)
        }
    return {"armies": [armies[army] for army in range(len(armies))]}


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
    actual = json.loads((extracted / "chapters/prologue-plans.json").read_text(encoding="utf-8"))
    mismatches = []
    count = compare("plans", actual, read_expected(Path(sys.argv[1])), mismatches)
    print(*mismatches, sep="\n", end="\n" if mismatches else "")
    print(f"{count} values compared, {len(mismatches)} mismatches.")
    sys.exit(1 if mismatches else 0)


if __name__ == "__main__":
    main()
