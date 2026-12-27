#!/usr/bin/env python3
"""Compares the narration over the world map before the prologue with the FE4 disassembly and the English ROM.

Usage: compare_narration_with_disassembly.py <disassembly folder> [extracted folder]

Compares every step, every cue of both languages and the pixels of the portraits. Needs both ROMs in the
repository's root. It shares nothing with the extractor on purpose. Exits with 1 if anything differs.
"""

import json
import math
import re
import sys
from pathlib import Path

from compare_dialogue_with_disassembly import ROOT, compare_portraits, english, japanese
from compare_english_names import Rom
from compare_events_with_disassembly import SIMPLE, Source, read_lines, read_rows, split_arguments
from mesen.emulator import find_japanese_rom

SCRIPT = "events/ChapterPrologue/EventPrologueWorldMap.asm"
STEPS = SIMPLE | {
    "WM_FADE_IN": ("fadeInWorldMap",),
    "WM_FADE_OUT": ("fadeOutWorldMap",),
    "WM_SCROLL": ("scrollWorldMap", "x", "y"),
    "WM_HIGHLIGHT": ("highlightRegion", "region"),
    "WM_DIALOGUE": ("narrate", "text"),
    "WM_CLEAR_DIALOGUE": ("clearNarration",),
}


def read_steps(source, regions):
    """The steps that the script must have, with the label of its text in each narration."""
    steps = []
    lines = read_lines(source.text(SCRIPT))
    if lines[0] != "aEventPrologueWorldMap" or lines[-1] != "END_EVENT":
        sys.exit(f"{SCRIPT} is not as expected. Use the pinned commit of the disassembly.")
    for line in lines[1:-1]:
        command, _, rest = line.partition(" ")
        kind, *fields = STEPS[command]
        words = split_arguments(rest)
        if len(words) != len(fields):
            sys.exit(f"{line} does not have {len(fields)} arguments.")
        step = {"step": kind}
        for field, word in zip(fields, words):
            if field == "text":
                step[field] = word
            else:
                value = math.prod(source.value(factor) for factor in word.split("*"))
                step[field] = regions[value] if field == "region" else value
        steps.append(step)
    return steps


class MapCues:
    """How the disassembly and the ROM write what the text does on the map."""

    def __init__(self, folder, portraits):
        self.portraits = portraits
        self.markers = [row[0] for row in read_rows(folder / "data/worldmap/WorldMapMarkerSprites.csv")]
        self.regions = [row[0] for row in read_rows(folder / "data/worldmap/WorldMapHighlights.csv")]

    def region_names(self):
        names = (region.removeprefix("WMH_") for region in self.regions)
        return [name[0].lower() + name[1:] for name in names]

    def known(self, cue):
        """The same cue with its notation and bytes, or as it is if it is not about the map."""
        x, y, slot = cue.get("x"), cue.get("y"), cue.get("slot")
        match cue["cue"]:
            case "showMarker":
                notation = f"WMM [{x}, {y}], WMM_Slot{slot}, {self.markers[cue['marker']]}"
                code = [0x80, x, y, slot * 2, cue["marker"] * 2]
            case "hideMarker":
                notation, code = f"CLEAR_WMM WMM_Slot{slot}", [0x81, slot * 2]
            case "loadMapPortrait":
                notation = f"WM_LOAD_PORTRAIT WM_PortraitSlot{slot}, {self.portraits[cue['id'] - 1][0]}"
                code = [0x82, slot * 2, *cue["id"].to_bytes(2, "little")]
            case "fadeInMapPortrait":
                notation, code = f"WM_FADE_IN_PORTRAIT WM_PortraitSlot{slot}, [{x}, {y}]", [0x83, slot * 2, x, y]
            case "fadeOutMapPortrait":
                notation, code = f"WM_FADE_OUT_PORTRAIT WM_PortraitSlot{slot}", [0x84, slot * 2]
            case "highlight":
                region = self.region_names().index(cue["region"])
                notation, code = f"WM_HIGHLIGHT {self.regions[region]}", [0x86, region]
            case "endHighlight":
                notation, code = "WM_CLEAR_HIGHLIGHT", [0x87]
            case _:
                return cue
        return {"cue": "known", "notation": "{DIALOGUE_%s}" % notation, "bytes": bytes([0, *code])}


def find_script(original, targets):
    """Where the texts are referred to, found by searching the whole cartridge for the command and its address."""
    places = []
    for target in targets:
        command = b"\x58" + target.to_bytes(3, "little")
        if original.count(command) != 1:
            sys.exit(f"${target:06X} is not narrated exactly once in the Japanese ROM.")
        places.append(original.index(command) + 1)
    return places


def main(folder, extracted):
    sys.path.insert(0, str(folder / "tools"))
    import dialogue_md

    source = Source(folder)
    source.names |= {name: int(value, 16) for name, value in re.findall(
        r"^\s*(SONG_\w+)\s*=\s*\$([0-9A-F]+)", source.text("include/Sound.h"), re.M)}
    portraits = read_rows(folder / "data/character/PortraitDataIDs.csv")
    cues = MapCues(folder, portraits)
    actual = json.loads((extracted / "chapters/prologue-narration.json").read_text(encoding="utf-8"))["steps"]
    expected = read_steps(source, cues.region_names())
    if len(actual) != len(expected):
        sys.exit(f"The narration has {len(actual)} steps instead of {len(expected)}.")
    texts = []
    for number, (step, right) in enumerate(zip(actual, expected), start=1):
        if right["step"] == "narrate" and step["step"] == "narrate" and step.keys() == right.keys():
            texts.append((right["text"], step["text"]))
        elif step != right:
            sys.exit(f"Step {number} is {step} instead of {right}.")

    paths = dict(re.findall(r'(dialogue\w+) .include "text/dialogue/compiled/(.*?).dialogue.txt"', source.text("build.asm")))
    scripts = dialogue_md.scripts_of(str(folder / "text/dialogue"))
    original, translated = find_japanese_rom(), Rom(ROOT / "fe4_english.smc").data
    places = find_script(original, [source.names[label] for label, _ in texts])

    # The rest of the script is the same in both ROMs, so the translation has the same steps.
    pointers = {place + i for place in places for i in range(3)}
    start = original.index(bytes([0x0E, expected[0]["song"], 0xFD, 0x3A]), places[0] - 32)
    end = original.index(b"\xff\xff", places[-1])
    if any(original[i] != translated[i] for i in range(start, end + 2) if i not in pointers):
        sys.exit("The English ROM changes the script.")

    count = size = 0
    ids = set()
    for (label, text), place in zip(texts, places):
        right = dialogue_md.script_to_txt(scripts[paths[label]][2]).replace("\n", "")
        right = re.sub(r"\{DIALOGUE_FONT_\d\}", "", right)
        found = japanese([cues.known(cue) for cue in text["japanese"]], portraits)
        if found != right:
            at = next((i for i, (a, b) in enumerate(zip(found, right)) if a != b), min(len(found), len(right)))
            sys.exit(f"Japanese mismatch in {label}, at character {at}: {found[at:at + 40]!r} instead of {right[at:at + 40]!r}.")
        target = int.from_bytes(translated[place:place + 3], "little")
        size += english([cues.known(cue) for cue in text["english"]], translated, target)
        for language in text.values():
            count += len(language)
            ids |= {cue["id"] for cue in language if cue["cue"] == "loadMapPortrait"}
    # The map changes a color of every portrait. The original writes it when its index has gone back over the whole
    # palette and one color more, so it is not the last one.
    color, position = re.findall(r"lda #\$([0-9A-F]{4})\n\s*sta aPortraitSlotsPaletteBuffer \+ size\(Palette\) \+\$([0-9A-F]{2}),x",
                                 source.text("engine/worldmap/portraits.asm"))[0]
    parts = [int(color, 16) >> shift & 31 for shift in (0, 5, 10)]
    changed = (int(position, 16) // 2 - 1, (*(p * 8 + p // 4 for p in parts), 255))
    compare_portraits(folder, portraits, ids, extracted / "world-map/portraits", changed)
    print(f"{len(actual)} steps, {len(texts)} bilingual texts, {count} cues, {size} English bytes, "
          f"{len(ids)} portraits ({len(ids) * 80 * 64} pixels). No differences.")


if __name__ == "__main__":
    if len(sys.argv) not in (2, 3):
        sys.exit(__doc__)
    main(Path(sys.argv[1]).resolve(), Path(sys.argv[2]).resolve() if len(sys.argv) == 3 else ROOT / "extracted")
