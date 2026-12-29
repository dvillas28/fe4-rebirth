#!/usr/bin/env python3
"""Checks that the game draws the history of Jugdral and the card of the prologue as the original does.

Usage: check_opening_view.py [folder for the pictures]

Opens the game's window for a minute. The game saves pictures of itself, in English and in Japanese, and each is compared, pixel by pixel, with
that frame put together from the extracted pictures and times. Exits with 1 if any differs.

It does not compare the game with the original. That a frame is put together like this is what tools/compare_opening_with_game.py proves
with Mesen, but the one here has two differences, as in the game: the clouds and the texture of the card start from the top of their
pictures, because in the original that depends on how long it has been on, and the texture has the wave that the ROM says, without what
the memory of the console adds to it in eight lines.

Needs Pillow, the data of both ROMs, and the game built with 'dotnet build'.
"""

import json
import subprocess
import sys
import tempfile
from pathlib import Path

try:
    from PIL import Image, ImageChops
except ImportError:
    sys.exit("Pillow is missing. Install it, for example with 'apt install python3-pil'.")

from compare_opening_with_game import BRIGHTEST, HEIGHT, MOST, MOVED, OPENING, WIDTH, Comparison, load, plain

ROOT = Path(__file__).resolve().parent.parent
# The original keeps the end still for this long before it gets dark, one level in each frame.
STILL = 13

# What the game has to capture. If it leaves something out, nothing would be proved about it.
LANGUAGES = ("english", "japanese")
WINDOW, OTHER_WINDOWS = (1280, 720), ((1680, 720), (640, 360), (1511, 647), (1024, 768))
HISTORY, CARD = range(0, 1901, 13), range(448)
OTHER_HISTORY, OTHER_CARD = (16, 500, 1800), (20, 60, 250)


def with_light(picture, brightness):
    """In the 8 bits of a picture, which repeat the upper ones."""
    levels = [min(value, MOST) * brightness // BRIGHTEST for value in range(256)]
    return picture.point([level << 3 | level >> 2 for level in levels] * 3)


class Expected:
    def __init__(self):
        self.data = json.loads((OPENING / "opening.json").read_text(encoding="utf-8"))
        self.pictures = {}

    def picture(self, name):
        if name not in self.pictures:
            self.pictures[name] = load(name)
        return self.pictures[name]

    def history(self, language, tick, first, height):
        """The lines of the original's screen from the first one, which can be above it."""
        data = self.data["history"]
        length = data["scrollTicks"] * (data["scrollPixels"] + 1)
        moved = min(max(tick - data["startTicks"], 0), length)
        dark = tick - data["startTicks"] - length - data["holdTicks"] - STILL
        top, clouds = min(moved // data["scrollTicks"], data["scrollPixels"]) + first, moved // data["cloudTicks"]
        brightness = min(tick, BRIGHTEST)
        if dark >= 0:
            clouds, brightness = 0, max(0, BRIGHTEST - 1 - dark)
        screen = plain((0, 0, 0), (WIDTH, height))
        paper, paper_mask = self.picture(data["paper"]["name"])
        text, text_mask = self.picture(data[language]["picture"])
        tint, _ = self.picture(data["clouds"])
        behind = plain((0, 0, 0), (WIDTH, height))
        for y in range(-((clouds + first) % tint.height), height, tint.height):
            behind.paste(tint, (0, y))
        box = (0, top, WIDTH, top + height)
        screen.paste(paper.crop(box), (0, 0), paper_mask.crop(box))
        screen.paste(ImageChops.subtract(text.crop(box), behind), (0, 0), text_mask.crop(box))
        return with_light(screen, brightness)

    def card(self, language, tick):
        """The original's screen, and the color that goes around it."""
        data = self.data["card"]
        chapter = data["chapters"][0]
        levels = [*zip(data["fadeIn"]["brightness"], data["fadeIn"]["shade"]), *[(BRIGHTEST, 0)] * chapter["holdTicks"],
                  *zip(data["fadeOut"]["brightness"], data["fadeOut"]["shade"]), (0, MOST)]
        brightness, shade = levels[tick]
        name = chapter[language]
        letters, mask = self.picture(name["picture"])
        whole, whole_mask = plain((0, 0, 0)), Image.new("L", (WIDTH, HEIGHT))
        whole.paste(letters, (name["x"], name["y"]))
        whole_mask.paste(mask, (name["x"], name["y"]))
        waving = Comparison.waving(self.picture(data["texture"])[0], tick // data["textureTicks"], [line["wave"] for line in data["lines"]])
        color = plain(tuple(data["background"][channel] for channel in ("red", "green", "blue")))
        screen = color.copy()
        for y, line in enumerate(data["lines"]):
            left = max(0, abs(line["slide"]) - tick - MOVED) * (1 if line["slide"] > 0 else -1)
            Comparison.paste_line(screen, whole, whole_mask, waving, shade, y, left)
        return with_light(screen, brightness), with_light(color, brightness).getpixel((0, 0))


def wanted():
    """Every picture that there has to be: its language, its size, its part and its frame."""
    for language in LANGUAGES:
        for size, history, card in [(WINDOW, HISTORY, CARD), *((other, OTHER_HISTORY, OTHER_CARD) for other in OTHER_WINDOWS)]:
            yield from ((language, *size, part, tick) for part, ticks in (("history", history), ("card", card)) for tick in ticks)


def large(picture, scale):
    return picture.resize((picture.width * scale, picture.height * scale), Image.Resampling.NEAREST)


def check(folder):
    data = OPENING / "opening.json"
    if not data.is_file():
        sys.exit(f"There is no {data}. Run the extractor, as the README says.")
    if not json.loads(data.read_text(encoding="utf-8"))["history"].get("english"):
        sys.exit("The extracted data has nothing in English. Run the extractor again with both ROMs, as docs/guide/development.md says.")
    command = ["godot", "--disable-vsync", "--path", ROOT / "game", "res://Tests/CaptureOpening.tscn", "--", folder]
    run = subprocess.run(command, capture_output=True, text=True, timeout=240)
    if run.returncode != 0 or not (folder / "pictures.json").exists():
        sys.exit(f"The game could not save its pictures.\n{run.stdout}{run.stderr}")

    expected, failures = Expected(), 0
    shots = json.loads((folder / "pictures.json").read_text(encoding="utf-8"))
    captured = sorted((shot["language"], shot["width"], shot["height"], shot["part"], shot["tick"]) for shot in shots)
    if captured != sorted(wanted()):
        missing = sorted(set(wanted()) - set(captured))
        sys.exit(f"The game did not save the pictures that it should. Missing: {missing[:5]}. Look at game/Tests/CaptureOpening.cs.")
    for shot in shots:
        width, height, scale = shot["width"], shot["height"], shot["scale"]
        with Image.open(folder / shot["file"]) as picture:
            actual = picture.convert("RGB")
        across, down = width / scale, height / scale
        if shot["part"] == "history":
            # A higher window shows more above, and a lower one cuts both ends.
            lines = int(down)
            first = HEIGHT - lines if lines > HEIGHT else (HEIGHT - lines) // 2
            screen, around, top = expected.history(shot["language"], shot["tick"], first, lines), (0, 0, 0), 0
        else:
            screen, around = expected.card(shot["language"], shot["tick"])
            top = int((down - HEIGHT) // 2) * scale
        whole = plain(around, (width, height))
        whole.paste(large(screen, scale), (int((across - WIDTH) // 2) * scale, top))
        box = ImageChops.difference(actual, whole).getbbox()
        # On the right of the original's screen, the lines of the card that it cuts are seen here.
        if box and shot["part"] == "card" and shot["tick"] < 8:
            edge = (int((across - WIDTH) // 2) + WIDTH) * scale
            box = None if box[0] >= edge and box[2] <= edge + 8 * scale else box
        if box:
            failures += 1
            print(f"{shot['file']}, {shot['part']} in {shot['language']}, frame {shot['tick']}, {width}x{height}: it differs in {box}")
    sizes = {(shot["width"], shot["height"]) for shot in shots}
    print(f"{len(shots)} pictures compared, {len(sizes)} sizes, {failures} failures.")
    return 1 if failures else 0


def main():
    if len(sys.argv) > 2 or sys.argv[1:] in (["-h"], ["--help"]):
        sys.exit(__doc__)
    if len(sys.argv) == 2:
        folder = Path(sys.argv[1]).resolve()
        folder.mkdir(parents=True, exist_ok=True)
        sys.exit(check(folder))
    with tempfile.TemporaryDirectory(prefix="fe4-opening-view-") as folder:
        sys.exit(check(Path(folder)))


if __name__ == "__main__":
    main()
