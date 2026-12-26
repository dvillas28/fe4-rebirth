"""Compare what the narration does on the map, and its portraits, with the original in Mesen."""

import json
import tempfile
from pathlib import Path

from PIL import Image

from mesen import emulator

REGIONS = ("verdane", "agustria", "silesse", "aed", "isaach", "munster", "thracia", "miletos", "grannvale",
           "unitedGrannvale", "unifiedThracia")
# These have no routine of their own in the capture. compare_narration_with_disassembly.py covers them.
OTHERS = {"playMusic", "playSound", "pause", "waitForScene", "placeCamera", "text", "command"}
SHADED_LINES = 9


def words(*values):
    return [byte for value in values for byte in value.to_bytes(2, "little")]


def command(step):
    """The command as the capture writes it."""
    kind = step.get("step") or step["cue"]
    match kind:
        case "scrollWorldMap":
            operands = words(step["x"], step["y"])
        case "showMarker":
            operands = [step["x"], step["y"], step["slot"] * 2, step["marker"] * 2]
        case "loadMapPortrait":
            operands = [step["slot"] * 2, *words(step["id"])]
        case "fadeInMapPortrait":
            operands = [step["slot"] * 2, step["x"], step["y"]]
        case "hideMarker" | "fadeOutMapPortrait":
            operands = [step["slot"] * 2]
        case "highlight" | "highlightRegion":
            kind, operands = "highlight", [REGIONS.index(step["region"])]
        case "fadeInWorldMap" | "fadeOutWorldMap" | "clearNarration" | "endHighlight":
            operands = []
        case _:
            raise SystemExit(f"This comparison does not know {kind}. Add it here and to capture_narration.lua.")
    return " ".join([kind, *map(str, operands)])


def compare_portrait(picture, sheet, x, y):
    # The original darkens the edge of the whole screen, and two portraits reach it.
    top = max(0, SHADED_LINES - y)
    face = sheet.crop((0, top, 48, 64))
    screen = Image.open(picture).convert("RGB").crop((x, y + top, x + 48, y + 64))
    opaque = [(a[:3], b) for a, b in zip(face.getdata(), screen.getdata()) if a[3]]
    differences = sum(a != b for a, b in opaque)
    if not opaque or differences:
        raise SystemExit(f"{picture.name}: {differences} of {len(opaque)} pixels differ at {x}, {y}.")
    return len(opaque)


def main():
    path = emulator.ROOT / "extracted/chapters/prologue-narration.json"
    steps = json.loads(path.read_text(encoding="utf-8"))["steps"]
    expected, faces, loaded = [], [], {}
    for step in steps:
        if step["step"] == "narrate":
            expected.append("narrate")
        for part in step["text"]["japanese"] if step["step"] == "narrate" else [step]:
            if (part.get("step") or part["cue"]) in OTHERS:
                continue
            expected.append(command(part))
            if part.get("cue") == "loadMapPortrait":
                loaded[part["slot"]] = part["id"]
            elif part.get("cue") == "fadeInMapPortrait":
                faces.append((loaded[part["slot"]], part["x"], part["y"]))

    with tempfile.TemporaryDirectory() as folder:
        folder = Path(folder)
        emulator.run("capture_narration.lua", folder, emulator.find_japanese_rom())
        actual = (folder / "commands.txt").read_text().splitlines()
        # Where a text is differs between ROMs, so the extracted file does not say it.
        actual = ["narrate" if line.startswith("narrate ") else line for line in actual]
        for number, (original, extracted) in enumerate(zip(actual, expected), start=1):
            if original != extracted:
                raise SystemExit(f"Command {number} is {original!r} in the game and {extracted!r} in the extracted file.")
        if len(actual) != len(expected):
            raise SystemExit(f"The game runs {len(actual)} commands and the extracted file has {len(expected)}.")
        total = 0
        for number, (portrait, x, y) in enumerate(faces, start=1):
            sheet = Image.open(emulator.ROOT / f"extracted/world-map/portraits/{portrait}.png")
            total += compare_portrait(folder / f"portrait{number}.png", sheet, x, y)
        print(f"{len(actual)} commands and {len(faces)} portraits on the screen, {total} opaque pixels. No differences.")


if __name__ == "__main__":
    main()
