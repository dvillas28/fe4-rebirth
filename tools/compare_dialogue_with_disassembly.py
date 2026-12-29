"""Compare all prologue scripts and portrait sheets. Run with the pinned disassembly and both ROMs."""

import json
import re
import sys
from pathlib import Path

from PIL import Image

from compare_english_names import LETTERS, Rom
from compare_events_with_disassembly import Source, read_expected, read_rows
from mesen.emulator import find_japanese_rom

ROOT = Path(__file__).resolve().parents[1]
ACTIONS = {
    "selectLeft": ("LEFT", b"\x06"), "selectRight": ("RIGHT", b"\x07"),
    "openBox": ("OPEN_BOX", b"\x00="), "closeBox": ("CLOSE_BOX", b"\x00>"),
    "unloadPortrait": ("UNLOAD_PORTRAIT", b"\x00@"), "newLine": ("NL", b"\x02"),
    "clear": ("CLEAR", b"\x03"), "scroll": ("SCROLL", b"\x04"),
    "scrollAll": ("SCROLL_ALL", b"\x00)"), "waitForInput": ("WAIT_PRESS", b"\x08"),
}
SPACES = {"spaceOnePixel": "⅛", "spaceFourPixels": "½"}
ALPHABET = LETTERS | {",": 0x45, "?": 0x46, "!": 0x47, "-": 0x49}


def japanese(cues, portraits):
    """Render the JSON in the notation of the disassembly's dialogue compiler."""
    parts = []
    for cue in cues:
        match cue["cue"]:
            case "text":
                parts.append(cue["text"])
            case "pause":
                parts.append("{DIALOGUE_PAUSE %d}" % cue["frames"])
            case "loadPortrait":
                parts.append("{DIALOGUE_LOAD_PORTRAIT %s}" % portraits[cue["id"] - 1][0])
            case "command":
                action = cue["action"]
                parts.append(SPACES.get(action) or "{DIALOGUE_%s}" % ACTIONS[action][0])
            case "known":  # Another comparison already knows how to write it.
                parts.append(cue["notation"])
            case _:
                raise ValueError(cue)
    return "".join(parts) + "{DIALOGUE_EOF}"


def english(cues, rom, offset):
    """Re-encode each cue and match it at the translated event target."""
    start = offset
    for cue in cues:
        match cue["cue"]:
            case "text":
                encoded = bytes(ALPHABET[c] for c in cue["text"])
            case "pause":
                encoded = bytes([0, 29, cue["frames"]])
            case "loadPortrait":
                encoded = b"\x00?" + cue["id"].to_bytes(2, "little")
            case "command":
                encoded = ACTIONS[cue["action"]][1]
            case "known":
                encoded = cue["bytes"]
            case _:
                raise ValueError(cue)
        if rom[offset] == 9:  # Select the Latin font.
            offset += 1
        # The names of the castles start with blanks that center them.
        while cue is cues[0] and 0xA6 <= rom[offset] <= 0xAD:
            offset += 1
        for byte in encoded:
            if rom[offset] != byte:
                sys.exit(f"English mismatch at {offset:#x} in script {start:#x}.")
            offset += 1
    if rom[offset] != 1:
        sys.exit(f"English script {start:#x} did not end at {offset:#x}.")
    return offset + 1 - start


def expected_portrait(folder, data, replaced=None):
    """The size and pixels of a portrait, given the name of its data in the disassembly. Replaced has a color of the palette and which one it is."""
    graphics = read_rows(folder / "data/portraits/PortraitGraphicPointers.csv")
    palettes = read_rows(folder / "data/portraits/PortraitPalettePointers.csv")
    colors = (folder / "data/portraits/PortraitPalettes.asm").read_text()
    index = next(i for i, row in enumerate(graphics) if row[0] == data)
    source = Image.open(folder / f"gfx/portraits/{graphics[index][1].removeprefix('g4bppc').removeprefix('Portrait')}.png")
    block = colors.split("\n" + palettes[index][1] + " ;")[1].split("\n\n")[0]
    rgb = [int(v) * 8 + int(v) // 4 for v in re.findall(r"\d+", " ".join(re.findall(r"bgr555\((.*?)\)", block)))]
    palette = [(0, 0, 0, 0)] + [(*rgb[i:i + 3], 255) for i in range(3, 48, 3)]
    if replaced:
        palette[replaced[0]] = replaced[1]
    return source.size, [palette[x] for x in source.getdata()]


def compare_portraits(folder, portraits, ids, sheets=ROOT / "extracted/portraits", replaced=None):
    for number in ids:
        name = portraits[number - 1][1]
        actual = Image.open(sheets / f"{number}.png")
        if (actual.size, list(actual.getdata())) != expected_portrait(folder, name, replaced):
            sys.exit(f"Portrait {number} differs from {name} or its palette.")


def main(folder):
    # Use the upstream Markdown parser to expand speaker shorthand, without building a ROM.
    sys.path.insert(0, str(folder / "tools"))
    import dialogue_md

    source = Source(folder)
    addresses = set(map(int, re.findall(r'"(?:dialogue|deathDialogue|text|greeting|reply)": (\d+)', json.dumps(read_expected(source)))))
    paths = {source.names[label]: path for label, path in re.findall(
        r'(dialogue\w+) .include "text/dialogue/compiled/(.*?).dialogue.txt"', source.text("build.asm"))
        if label in source.names}
    scripts = dialogue_md.scripts_of(str(folder / "text/dialogue"))
    portraits = read_rows(folder / "data/character/PortraitDataIDs.csv")
    original = find_japanese_rom()
    translated = Rom(ROOT / "fe4_english.smc").data
    data = json.loads((ROOT / "extracted/chapters/prologue-dialogue.json").read_text())["conversations"]
    if set(map(int, data)) != addresses:
        sys.exit("Dialogue IDs differ from the event scripts.")
    ids = set()
    count = size = 0
    for address in sorted(addresses):
        entry = data[str(address)]
        expected = dialogue_md.script_to_txt(scripts[paths[address]][2]).replace("\n", "")
        expected = re.sub(r"\{DIALOGUE_FONT_\d\}", "", expected)
        if japanese(entry["japanese"], portraits) != expected:
            sys.exit(f"Japanese mismatch in {paths[address]}.")
        # Search the whole original cartridge for references, independently of the extractor's list.
        targets = {int.from_bytes(translated[m.start():m.end()], "little")
                   for m in re.finditer(re.escape(address.to_bytes(3, "little")), original)}
        target, = [p for p in targets if 0x600000 <= p < 0x610000 or 0x504A00 <= p < 0x504C60
                   or 0x680000 <= p < 0x690000]
        size += english(entry["english"], translated, target)
        for cues in (entry["english"], entry["japanese"]):
            ids.update(c["id"] for c in cues if c["cue"] == "loadPortrait")
            count += len(cues)
    compare_portraits(folder, portraits, ids)
    print(f"{len(addresses)} bilingual scripts, {count} cues, {size} English bytes, "
          f"{len(ids)} portraits ({len(ids) * 80 * 64} pixels). No differences.")


if __name__ == "__main__":
    main(Path(sys.argv[1]).resolve())
