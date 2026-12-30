#!/usr/bin/env python3
"""Checks that the game draws the history of Jugdral, the narration and the card of the prologue as the original does.

Usage: check_opening_view.py [folder for the pictures]

Opens the game's window for a few minutes. The game saves pictures of itself, in English and in Japanese, and each is compared, pixel by pixel, with
that frame put together from the extracted pictures and times. Exits with 1 if any differs.

It does not compare the game with the original. That a frame is put together like this is what tools/compare_opening_with_game.py proves
with Mesen, but the one here has two differences, as in the game: the clouds and the texture of the card start from the top of their
pictures, because in the original that depends on how long it has been on, and the texture has the wave that the ROM says, without what
the memory of the console adds to it in eight lines.

The narration depends on when the player goes on, so with each picture the game says what there is in it: where the map is, how far everything
has appeared, and the text. That is put together here again with the extracted pictures, with the map on both sides of the original's screen.
When each thing happens is not checked here, but in tests/Fe4.Game.Tests. The letters of the narration are the game's own, which cannot be put
together here, so each of those pictures comes twice, without them and with them: the first is compared pixel by pixel, and in the second, only
what is inside the box, away from its edges and from the arrow, can be different.

Needs Pillow, the data of both ROMs, and the game built with 'dotnet build'.
"""

import json
import math
import subprocess
import sys
import tempfile
from pathlib import Path

try:
    from PIL import Image, ImageChops
except ImportError:
    sys.exit("Pillow is missing. Install it, for example with 'apt install python3-pil'.")

import compare_world_map_with_game as world_map
from compare_opening_with_game import BRIGHTEST, HEIGHT, MOST, MOVED, OPENING, WIDTH, Comparison, load, plain

ROOT = Path(__file__).resolve().parent.parent
# The original keeps the end still for this long before it gets dark, one level in each frame.
STILL = 13

# What the game has to capture. If it leaves something out, nothing would be proved about it.
LANGUAGES = ("english", "japanese")
WINDOW, OTHER_WINDOWS = (1280, 720), ((1680, 720), (640, 360), (1511, 647), (1024, 768), (1366, 768), (1280, 350))
HISTORY, CARD = range(0, 1901, 13), range(448)
OTHER_HISTORY, OTHER_CARD = (16, 500, 1800), (20, 60, 250)
# How many pictures of the narration there have to be, at least, in each language and size, and what has to be seen in them.
NARRATION_PICTURES = {WINDOW: 60, **dict.fromkeys(OTHER_WINDOWS, 4)}
SEEN = ("region", "shadow", "markers", "portraits", "scrolled", "arrow")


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


def leveled(picture, change):
    return picture.point([change(value) for value in range(256)] * 3)


class NarrationView:
    """Puts together the narration, from what the game says that there is in it."""

    def __init__(self):
        self.narrations = {language: world_map.Narration(language == "english") for language in LANGUAGES}

    def draw(self, shot, width):
        """As many columns as are asked for, with the original's screen in the middle."""
        narration = self.narrations[shot["language"]]
        data, margin, brightness = narration.data, (width - WIDTH) // 2, shot["brightness"]
        view, box = data["view"], data["box"]
        rows = self.map(shot, narration, width, margin)
        for picture, mask, left, top in self.sprites(shot, narration):
            rows.paste(picture, (margin + left, top), mask)
        screen, end = plain((0, 0, 0), (width, HEIGHT)), view["top"] + view["height"]
        edges = dict(enumerate(view["topEdge"], view["top"])) | dict(enumerate(view["bottomEdge"], end - len(view["bottomEdge"])))
        for line in range(view["top"], end):
            level = min(brightness, edges.get(line, BRIGHTEST))
            screen.paste(leveled(rows.crop((0, line, width, line + 1)), lambda value: value * level // BRIGHTEST), (0, line))
        screen.paste(leveled(self.panel(shot, narration), lambda value: value * brightness // BRIGHTEST), (margin + box["x"], box["y"]))
        return leveled(screen, lambda value: (min(value, MOST) << 3 | min(value, MOST) >> 2))

    @staticmethod
    def map(shot, narration, width, margin):
        data, (x, y) = narration.data, shot["camera"]
        light = plain((0, 0, 0), (width, HEIGHT))
        if shot["region"]:
            name = shot["region"][0].lower() + shot["region"][1:]
            light.paste((shot["level"], 0, 0), (margin, 0), narration.regions[name][1])
        elif shot["shadow"]:
            picture, mask = narration.pictures[shot["shadow"]["Picture"]]
            light.paste(leveled(picture, lambda value: shot["levels"][min(value, MOST)]), (margin + shot["shadow"]["X"], shot["shadow"]["Y"]), mask)
        taken = light.copy()
        lines, lines_mask = narration.pictures[data["lines"]]
        for left in range(-((x - margin) % lines.width), width, lines.width):
            for top in range(-(y % lines.height), HEIGHT, lines.height):
                taken.paste(lines, (left, top), lines_mask)
        # Beyond the map there is only its plain paper, which its corner has.
        whole, there = plain(narration.map.getpixel((0, 0)), (width, HEIGHT)), Image.new("L", (width, HEIGHT), 255)
        whole.paste(narration.map, (margin - x, -y))
        there.paste(narration.map_mask, (margin - x, -y))
        light.paste(ImageChops.subtract(whole, taken), (0, 0), there)
        return light

    @staticmethod
    def sprites(shot, narration):
        for marker in shot["markers"]:
            for piece in reversed(narration.markers[marker["Marker"]]["pieces"][:marker["Seen"]]):
                picture, mask = narration.pictures[piece["picture"]]
                size = picture.height
                left = shot["color"] * size if picture.width > size else 0
                picture, mask = (layer.crop((left, 0, left + size, size)).rotate(180 if piece["flipped"] else 0) for layer in (picture, mask))
                yield picture, mask, marker["X"] + piece["x"], marker["Y"] + piece["y"]
        for portrait in shot["portraits"]:
            with Image.open(world_map.FOLDER / f"portraits/{portrait['Id']}.png") as file:
                picture, mask = (layer.crop((0, 0, 48, 64)) for layer in world_map.five_bits(file))
            yield leveled(picture, lambda value: max(value, portrait["Floor"])), mask, portrait["X"], portrait["Y"]

    def place_of_text(self, shot):
        """Where there can be letters, in the original's screen: as far from the right edge of the box as from the left one, and before the arrow."""
        narration = self.narrations[shot["language"]]
        box = narration.data["box"]
        left, top = box["textX"], box["textY"]
        right = 2 * box["x"] + narration.pictures[box["picture"]][0].width - left
        # What surrounds the letters takes one pixel more at each side.
        lines = (left - 1, top, right + 1, top + 2 * box["lineHeight"])
        return lines, (box["next"]["x"], box["next"]["y"], right + 1, lines[3])

    @staticmethod
    def panel(shot, narration):
        box = narration.data["box"]
        picture, mask = narration.pictures[box["picture"]]
        panel = plain((0, 0, 0), picture.size)
        panel.paste(picture, (0, 0), mask)
        panel.paste((0, 0, 0), (0, 0, picture.width, box["hiddenRows"]))
        if shot["arrow"]:
            arrow, arrow_mask = narration.pictures[box["next"][shot["arrow"]]]
            panel.paste(arrow, (box["next"]["x"] - box["x"], box["next"]["y"] - box["y"]), arrow_mask)
        return panel


def check_letters(folder, shot, without, narration, corner):
    """What is wrong with the letters of a picture of the narration, or None."""
    with Image.open(folder / shot["text"]) as picture:
        change = ImageChops.difference(picture.convert("RGB"), without)
    lines, arrow = ([corner[i % 2] + value * shot["scale"] for i, value in enumerate(place)] for place in narration.place_of_text(shot))
    # While they go up, a line can be hidden, or have only its lowest pixels left.
    is_seen = shot["brightness"] > 0 and not shot["scrolled"] and any(line.strip() for line in shot["lines"])
    box = change.getbbox()
    if box is None:
        return "it has no letters" if is_seen else None
    if not any(line.strip() for line in shot["lines"]):
        return "it has letters, and nothing to say"
    if box[0] < lines[0] or box[1] < lines[1] or box[2] > lines[2] or box[3] > lines[3]:
        return f"the letters take {box}, and their place is {tuple(lines)}"
    if shot["arrow"] and change.crop(arrow).getbbox():
        return "the letters reach the arrow"
    return None


def check_narration(shots):
    """Too few pictures, or all of the same, would prove nothing."""
    for language in LANGUAGES:
        for size, least in NARRATION_PICTURES.items():
            there = [shot for shot in shots if (shot["language"], shot["width"], shot["height"]) == (language, *size)]
            if len(there) < least:
                sys.exit(f"There are only {len(there)} pictures of the narration in {language} in {size}. Look at game/Tests/CaptureOpening.cs.")
            if size == WINDOW and (missing := [name for name in SEEN if not any(shot[name] for shot in there)]):
                sys.exit(f"The pictures of the narration in {language} never have {', '.join(missing)}. Look at game/Tests/CaptureOpening.cs.")


def wanted():
    """Every picture that there has to be, but for those of the narration: its language, its size, its part and its frame."""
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
    run = subprocess.run(command, capture_output=True, text=True, timeout=480)
    if run.returncode != 0 or not (folder / "pictures.json").exists():
        sys.exit(f"The game could not save its pictures.\n{run.stdout}{run.stderr}")

    expected, narration, failures = Expected(), NarrationView(), 0
    shots = json.loads((folder / "pictures.json").read_text(encoding="utf-8"))
    captured = sorted((shot["language"], shot["width"], shot["height"], shot["part"], shot["tick"]) for shot in shots if shot["part"] != "narration")
    if captured != sorted(wanted()):
        missing = sorted(set(wanted()) - set(captured))
        sys.exit(f"The game did not save the pictures that it should. Missing: {missing[:5]}. Look at game/Tests/CaptureOpening.cs.")
    check_narration([shot for shot in shots if shot["part"] == "narration"])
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
        elif shot["part"] == "narration":
            if across < WIDTH or down < HEIGHT:
                sys.exit(f"The narration does not fit in {width}x{height} with pixels of {scale}.")
            # It goes from side to side, where the window can end in the middle of a pixel.
            screen, around, top = narration.draw(shot, WIDTH + 2 * math.ceil((across - WIDTH) / 2) + 2), (0, 0, 0), int((down - HEIGHT) // 2) * scale
        else:
            screen, around = expected.card(shot["language"], shot["tick"])
            top = int((down - HEIGHT) // 2) * scale
        whole = plain(around, (width, height))
        whole.paste(large(screen, scale), ((int((across - WIDTH) // 2) - (screen.width - WIDTH) // 2) * scale, top))
        box = ImageChops.difference(actual, whole).getbbox()
        problem = f"it differs in {box}" if box else None
        if not problem and shot["part"] == "narration":
            problem = check_letters(folder, shot, actual, narration, (int((across - WIDTH) // 2) * scale, top))
        if problem:
            failures += 1
            print(f"{shot['file']}, {shot['part']} in {shot['language']}, frame {shot['tick']}, {width}x{height}: {problem}")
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
