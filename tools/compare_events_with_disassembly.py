#!/usr/bin/env python3
"""Compares the extracted events of the prologue with the FE4 disassembly.

Usage: compare_events_with_disassembly.py <disassembly folder> [extracted folder]

Compares every condition, every step of every script, the changes of the map, the
pairs that can talk and what the couples say at home. It reads the disassembly's own files, not the ROM, and
shares nothing with the extractor on purpose. Exits with 1 if anything differs.
"""

import csv
import json
import re
import sys
from pathlib import Path

from compare_with_disassembly import Disassembly, read_destined_lovers

ALWAYS = 0xFF
ANYTHING = -1
NOBODY = 0xFFFF
GUARD, FIGHT = 0x06, 0x0B

# They make the original wait, load graphics or draw again, and the extractor leaves them out.
LEFT_OUT = {
    "RUN_EVENT_CONDITION", "RUN_EVENT_CONDITION_AND_WAIT", "WAIT_UNIT_SPRITE_DECOMPRESSED",
    "RELOAD_MAP_SCREEN", "REGISTER_UNITGROUP_MAP_SPRITES", "REGISTER_CHARACTER_MAP_SPRITE", "SAVE_CHAPTER_TURNCOUNT",
}
# A command that becomes one step, and the fields that its arguments become.
SIMPLE = {
    "PLAY_SONG": ("playMusic", "song"),
    "PLAY_SFX_BYTE": ("playSound", "sound"),
    "PLAY_SFX_WORD": ("playSound", "sound"),
    "RESTORE_PHASE_MUSIC": ("resumeMusic",),
    "PAUSE": ("pause", "frames"),
    "YIELD": ("waitForScene",),
    "FADE_IN_BY_TIMER": ("fadeIn", "speed"),
    "FADE_OUT_BY_TIMER": ("fadeOut", "speed"),
    "SET_CAMERA_POSITION": ("placeCamera", "x", "y"),
    "MAP_SCROLL": ("scrollCamera", "x", "y", "speed"),
    "DIALOGUE": ("speak", "dialogue"),
    "CASTLE_NAME": ("showCastleName", "text", "color", "frames"),
    "WAIT_UNTIL_MAP_SPRITES_HALTING": ("waitForWalkers",),
    "CONTINUE_FORM_MAP_SPRITE_HALT": ("resumeWalkers",),
    "UNDEPLOY_UNIT": ("leave", "characterId"),
    "REMOVE_UNIT": ("leave", "characterId"),
    "SET_TALK_TARGET": ("wantToTalk", "characterId", "targetId"),
    "SET_UNIT_IN_CASTLE": ("goIntoCastle", "characterId", "castle"),
    "SET_LOCATION_TAKEOVER": ("giveCastle", "army", "castle"),
    "SET_PERMANENT_FLAG": ("rememberForever", "event"),
    "SET_FLAG": ("remember", "event"),
    "UPDATE_LOCATION_AND_MAP_CHANGE_EVENTS": ("changeMap",),
    "ADD_CASTLE_MONEY": ("payForCastles",),
}
# A condition, and the fields that its arguments become after the flag.
CONDITIONS = {
    "CHECK_SEIZING_CASTLE": ("castleSeized", "army", "castle"),
    "CHECK_ENTERING_HOME_CASTLE": ("homeCastleEntered", "characterId", "castle"),
    "CHECK_UNIT_DIED": ("characterLost", "characterId", "army"),
    "CHECK_UNIT_DIED_TO": ("characterFell", "characterId", "killerId"),
    "CHECK_TALK": ("charactersTalked", "characterId", "targetId"),
    "VISIT_VILLAGE": ("villageVisited", "characterId", "village"),
    "CHECK_UNITS_FIGHTING": ("charactersFought", "army", "characterId", "otherArmy", "otherCharacterId"),
}


def read_rows(path):
    with open(path, encoding="utf-8") as file:
        return list(csv.reader(file))[1:]


class Source:
    """The names of the disassembly, with their values."""

    def __init__(self, folder):
        self.folder = folder
        self.main = self.text("events/ChapterPrologue.asm")
        constants = "".join(
            self.text(f"include/{name}.h") for name in ("PermanentFlags", "Castle", "Battle", "events/Helpers"))
        self.names = {
            name: int(value.replace("$", "0x"), 0)
            for name, value in re.findall(r"^\s*(\w+)\s*:?=\s*(-?\$?[0-9A-Fa-f]+)\b", constants + self.main, re.M)
        }
        self.names |= {"true": 1, "false": 0}
        for number, row in enumerate(read_rows(folder / "data/chapter/ChapterPrologueLocationData.csv")):
            self.names[row[0]] = number
        for number, row in enumerate(read_rows(folder / "data/character/CharacterData.csv"), start=1):
            self.names["".join(row[:3])] = number
        items = {row[0] or row[1]: number for number, row in enumerate(read_rows(folder / "data/item/ItemData.csv"))}
        self.player_items = {}
        for number, row in enumerate(read_rows(folder / "data/item/PlayerItemTable.csv"), start=1):
            self.names[row[0]] = items[row[1]]
            self.player_items[row[0]] = number
        # The addresses of the texts are in the comments, and those of the names of the castles in a list.
        for label, address in re.findall(r"^\s*(dialogue\w+) .*; ([0-9A-F]{2}/?[0-9A-F]{4})\s*$", self.text("build.asm"), re.M):
            self.names[label] = int(address.replace("/", ""), 16)
        # What starts a section is where the section says. One comment is wrong: it repeats the address of the next text.
        for address, label in re.findall(r"^\s*\.logical \$([0-9A-F]{6})\n\s*(dialogue\w+) ", self.text("build.asm"), re.M):
            self.names[label] = int(address, 16)
        for label, address in read_rows(folder / "docs/names/VanillaAddresses.csv"):
            if label.startswith("dialogueCastleName"):
                self.names[label] = int(address.replace("/", ""), 16)
        self.places = {
            int_x_y: self.names[name] for name, int_x_y in (
                (name, (int(x), int(y))) for name, x, y in re.findall(
                    r"structChapterCastleLocationEntry (\w+), \w+, \[(\d+), (\d+)\]", self.main))
        }
        self.placed = len(re.findall(r"^\s*SET_UNIT_POSITION \w+, ChP_", self.main, re.M))

    def text(self, path):
        return (self.folder / path).read_text(encoding="utf-8")

    def value(self, text):
        text = text.strip()
        if text in self.names:
            return self.names[text]
        if "|" in text:
            return sum(self.value(part) for part in text.strip("()").split("|"))
        return int(text.replace("$", "0x"), 0)

    def group_place(self, text):
        """The place in its group, from 0. The rows of the group are numbered from 1 in their own names."""
        group, name = re.fullmatch(r"aUNITGroupData(\w+)\.(ID_\d+)", text).groups()
        rows = read_rows(self.folder / f"data/eventunit/ChapterPrologue/UNITGroupData{group}.csv")
        return [row[0] for row in rows].index(name)


def split_arguments(text):
    """The arguments, with those between brackets apart."""
    return [part.strip() for part in text.replace("[", "").replace("]", "").split(",")] if text.strip() else []


def read_lines(text):
    """Commands without comments, with the loops already written out."""
    lines, units, loop = [], [], None
    for line in (re.sub(r";.*", "", raw).strip() for raw in text.splitlines()):
        if match := re.match(r"_UnitList\s*(:=|\.\.=)\s*\[(\S+)\]", line):
            units = [match[2]] if match[1] == ":=" else [*units, match[2]]
        elif line == ".for _Unit in _UnitList":
            loop = []
        elif line == ".endfor":
            lines += [re.sub(r"\b_Unit\b", unit, one) for unit in units for one in loop]
            loop = None
        elif line:
            (lines if loop is None else loop).append(line)
    return lines


def read_moves(source, lines, label):
    moves = []
    for line in lines[lines.index(label) + 1:]:
        command, _, rest = line.partition(" ")
        if command == "MAP_END":
            return moves
        if command.startswith("_"):
            continue  # Another walk starts here, and this one goes on.
        name = command.removeprefix("MAP_")
        amount = source.value(rest) if rest else 0
        if name in ("PAUSE", "SET_SPEED", "HALT") or name.startswith("FACE_"):
            action = {"SET_SPEED": "CHANGE_SPEED", "HALT": "STOP"}.get(name, name)
        else:
            action, amount = name.removesuffix("_MULTIPLE"), amount if name.endswith("_MULTIPLE") else 1
        first, *others = action.lower().split("_")
        moves.append({"action": first + "".join(word.capitalize() for word in others), "amount": amount})
    raise ValueError(f"{label} does not end.")


def read_script(source, name):
    folder = "events/ChapterPrologue"
    return read_steps(source, read_lines(source.text(f"{folder}/{name}.asm")), 1, name.endswith("Opening"))


def read_steps(source, lines, start, is_opening):
    steps, position = [], start
    while True:
        command, _, rest = lines[position].partition(" ")
        words = split_arguments(rest)
        position += 1

        def numbers(first=0, last=None):
            return [source.value(word) for word in words[first:last]]

        def step(kind, **fields):
            steps.append({"step": kind} | fields)

        def label(word):
            return lines.index(word) + 1

        match command:
            case "END_EVENT":
                return steps
            case _ if command in LEFT_OUT or command.startswith("_"):
                pass
            case "JUMP":
                position = label(words[0])
            case "TEST_FLAG_IN_CHAPTER_SET":
                jump, target = lines[position].split()
                assert jump == "JUMP_TRUE"
                step(
                    "ifHappened", event=source.value(words[1]),
                    then=read_steps(source, lines, label(target), is_opening),
                    otherwise=read_steps(source, lines, position + 1, is_opening))
                return steps
            case _ if command in SIMPLE:
                kind, *fields = SIMPLE[command]
                step(kind, **dict(zip(fields, numbers(), strict=True)))
            case "macroMapDialogue":
                step("playSound", sound=0x7FF7)
                step("speak", dialogue=source.value(words[0]))
                step("waitForScene")
                step("playSound", sound=0xE8)
            case "DIALOGUE_WITH_BG":
                dialogue, picture, exit_, fade = numbers()
                step("speak", dialogue=dialogue, backdrop={"picture": picture, "exit": exit_, "fade": fade})
            case "SET_FLAG_IF_IN_CHAPTER":
                step("remember", event=source.value(words[1]))
            case "UNSET_FLAG_IF_IN_CHAPTER":
                step("forget", event=source.value(words[1]))
            case "LOAD_UNIT_BY_GROUP" | "LOAD_UNIT_BY_GROUP_SILENT":
                walk = dict(zip(("fromX", "fromY", "speed", "color"), numbers(2), strict=True)) if words[2:] else None
                place = source.group_place(words[1])
                step(
                    "showUnit" if is_opening else "arriveFromGroup",
                    unit=place + (source.placed if is_opening else 0), **({"walk": walk} if walk else {}))
            case "LOAD_UNIT_DIRECT" if is_opening:
                # The three that start next to the castle, in the order of the list of the chapter.
                placed = re.findall(r"^\s*SET_UNIT_POSITION (\w+), ChP_", source.main, re.M)
                from_x, from_y, _, _, speed, color = numbers(2)
                step(
                    "showUnit", unit=placed.index(words[0]),
                    walk={"fromX": from_x, "fromY": from_y, "speed": speed, "color": color})
            case "LOAD_UNIT_DIRECT":
                fields = ("characterId", "army", "fromX", "fromY", "x", "y", "speed", "color")
                leader, plan = numbers(8) or (0, 0)
                step(
                    "arrive", **dict(zip(fields, numbers(0, 8), strict=True)), isLeader=bool(leader),
                    **({"ai": plan} if plan else {}))
            case "DEPLOY_UNIT_GROUP":
                step("showOtherUnits" if is_opening else "arriveRestOfGroup")
            case "MOVE_TEMPORARY_BY_SCRIPT":
                fields = ("characterId", "fromX", "fromY", "speed", "color")
                step(
                    "walkAlong", **dict(zip(fields, numbers(0, 5), strict=True)),
                    moves=read_moves(source, lines, words[5]))
            case "SCRIPTED_MAP_SCROLL":
                step("scrollCameraAlong", moves=read_moves(source, lines, words[0]), speed=source.value(words[1]))
            case "MOVE_TEMPORARY_TO_COORDS" if words[1:3] == ["-1", "-1"] and words[8] == "true":
                character, x, y, speed = (source.value(words[index]) for index in (0, 3, 4, 5))
                step("walkAway", characterId=character, toX=x, toY=y, speed=speed, color=source.value(words[7]))
            case "FILL_EVENT_UNIT_SLOT":
                pointed = source.value(words[0])
            case "SET_CURSOR_TO_EVENT_UNIT_SLOT_1":
                step("pointAt", characterId=pointed)
            case "GIVE_UNIT_PID":
                character, item = numbers()
                step("giveItem", **({} if character == ANYTHING else {"characterId": character}), itemId=item,
                    number=source.player_items[words[1]])
            case "SET_SCRIPTED_ACTION" if source.value(words[3]) == GUARD and source.value(words[4]) == NOBODY:
                character, x, y = numbers(0, 3)
                # The gate of a castle is two tiles below its place.
                step("guardCastle", characterId=character, castle=source.places[x, y - 2])
            case "SET_SCRIPTED_ACTION" if source.value(words[3]) == FIGHT:
                character, x, y, _, target = numbers()
                assert lines[position] == ".word <>_ScriptedBattle"
                position += 1
                fight = lines[lines.index("_ScriptedBattle") + 1:]
                one, _, other, dialogue, last_words = (
                    source.value(word) for word in split_arguments(fight[0].removeprefix("SCRIPTED_BATTLE")))
                assert (one, other) == (target, character)
                assert source.value(fight[1].removeprefix(".byte ")) == 0x0F and fight[2] == "SB_END"
                step(
                    "stageFight", attackerId=character, targetId=target, x=x, y=y, dialogue=dialogue,
                    deathDialogue=last_words)
            case "RUN_ASM" if words == ["rlASMC_SetMidirHidden"]:
                step("leave", characterId=source.value(lines[label(words[0]):][3].removeprefix("lda #")))
            case "REMOVE_CHAPTER_STRUCT":
                step("endChapter")
            case _:
                raise ValueError(f"The comparison does not know this command: {command} {rest}")


def read_consequence(source, command, words):
    """The steps of a command, and the flag that keeps it from doing them again."""
    flag = source.value(words[0]) if words else ALWAYS
    match command:
        case "EC_NOP_00":
            return [], ALWAYS
        case "EVENT":
            return read_script(source, words[1]), flag
        case "SET_FLAG":
            return [{"step": "remember", "event": flag}], ALWAYS
        case "SET_BATTLE_OR_DEATH_QUOTE":
            moment = ("start", "death")[source.value(words[2])]
            return [{"step": "speak", "dialogue": source.value(words[1]), "moment": moment}], flag
        case "SET_PRECOMBAT_DIALOGUE":
            dialogue, music = source.value(words[1]), source.value(words[2])
            return [{"step": "speak", "dialogue": dialogue, "moment": "before", "music": music}], flag
    raise ValueError(f"The comparison does not know this command: {command}")


def read_rules(source):
    listed = re.split(r"^\s*aChapterPrologueMapEvents ;.*$", source.main, flags=re.M)[1].split("END_CHAPTER_EVENTS")[0]
    rules, when, once, checks = [], None, None, []
    for line in read_lines(listed):
        command, _, rest = line.partition(" ")
        words = split_arguments(rest)
        if command.startswith("BREAK_"):
            continue
        if command in CONDITIONS:
            kind, *fields = CONDITIONS[command]
            values = zip(fields, (source.value(word) for word in words[1:]))
            when = {"what": kind} | {field: value for field, value in values if value != ANYTHING}
            once = source.value(words[0])
        elif command == "CHECK_TURN_PHASE_AI_ACTOR":
            values = zip(("turn", "army"), (source.value(word) for word in words))
            when = {"what": "phaseBegan"} | {field: value for field, value in values if value != ANYTHING}
        elif command in ("CHECK_FLAG_SET", "CHECK_FLAG_UNSET"):
            checks.append({"event": source.value(words[0]), "happened": command == "CHECK_FLAG_SET"})
        else:
            steps, flag = read_consequence(source, command, words)
            if when and when["what"] == "phaseBegan":
                once = flag
            elif flag != ALWAYS:
                steps = [{
                    "step": "ifHappened", "event": flag, "then": [],
                    "otherwise": [{"step": "remember", "event": flag}, *steps]}]
            rules.append(
                ({"when": when} if when else {}) | ({"once": once} if once not in (None, ALWAYS) else {})
                | {"if": checks, "then": steps})
            when, once, checks = None, None, []
    return rules


def read_expected(source):
    changes = []
    for flag, x, y, label in re.findall(
            r"structChapterMapChangeEntry ChapterPrologue, (\w+), \[(\d+), (\d+)\], (\w+)", source.main):
        size, words = re.search(rf"^\s*{label} ;.*\n((?:\s*\.byte .*\n)+)\s*((?:\.word .*\s*)+)", source.main, re.M).groups()
        width, height = map(int, re.findall(r"\d+", size))
        tiles = [source.value(word) for word in re.findall(r"\$\w+", words)]
        assert len(tiles) == width * height
        rows = [tiles[row * width:(row + 1) * width] for row in range(height)]
        changes.append({"event": source.value(flag), "change": {"x": int(x), "y": int(y), "tiles": rows}})
    talks = [
        {"event": source.value(flag), "characterId": source.value(one), "targetId": source.value(other)}
        for flag, one, other in re.findall(r"structChapterTalkEventEntry ChapterPrologue, (\w+), (\w+), (\w+)", source.main)
    ]
    # What the chapter remembers for the rest of the game goes before its opening.
    start = re.split(r"^\s*aChapterPrologueOpeningEvent ;.*$", source.main, flags=re.M)[1].split("END_CHAPTER_EVENTS")[0]
    opening = [
        {"step": "rememberForever", "event": source.value(flag)} for flag in re.findall(r"SET_PERMANENT_FLAG (\w+)", start)]
    opening += read_script(source, re.search(r"EVENT FlagAlways, (\w+)", start)[1])
    rules = read_rules(source)
    return {
        "opening": opening, "rules": rules, "mapChanges": changes, "talks": talks,
        "homeLines": read_home_lines(source, rules)}


def read_home_lines(source, rules):
    """What those who are meant for each other say at home, if both are the player's in the chapter."""
    def joining(steps):
        for step in steps:
            if step["step"] == "arrive" and step["army"] == 0:
                yield step["characterId"]
            yield from joining(step.get("then", []) + step.get("otherwise", []))

    present = {source.value(name) for name in re.findall(r"^\s*SET_UNIT_POSITION (\w+), ChP_", source.main, re.M)}
    present |= {character for rule in rules for character in joining(rule["then"])}
    names = ["".join(row[:3]) for row in read_rows(source.folder / "data/character/CharacterData.csv")]
    tables = [
        read_rows(source.folder / path) for path in (
            "data/dialogue/LoverHomeCastleArrivalLines.csv", "data/dialogue/LoverHomeCastleReplyLines.csv",
            "data/character/LoverHomeCastleFlags.csv")]
    lines = []
    for one, other in sorted(read_destined_lovers(Disassembly(source.folder), names).items()):
        if {one, other} <= present:
            rows = [table[one - 1] for table in tables]
            assert all(row[0] == names[one - 1] for row in rows)
            greeting, reply, flag = (source.value(row[1]) for row in rows)
            lines.append(
                {"characterId": one, "greeting": greeting, "reply": reply} | ({} if flag == NOBODY else {"event": flag}))
    return lines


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
    actual = json.loads((extracted / "chapters/prologue-events.json").read_text(encoding="utf-8"))
    mismatches = []
    count = compare("events", actual, read_expected(Source(Path(sys.argv[1]))), mismatches)
    print(*mismatches, sep="\n", end="\n" if mismatches else "")
    print(f"{count} values compared, {len(mismatches)} mismatches.")
    sys.exit(1 if mismatches else 0)


if __name__ == "__main__":
    main()
