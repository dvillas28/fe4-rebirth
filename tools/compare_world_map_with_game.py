#!/usr/bin/env python3
"""Compares the narration on the map of the continent with the original game in Mesen, frame by frame.

It plays the narration before the prologue to its end, and puts together each frame with the
extracted pictures, places and times: the map, its lines, the regions, the markers with their
shadows, the portraits, the box of the text and its arrow. Then it compares every pixel. Only
three things come from the capture: in which frame each command of the narration runs, where
the map is, which must move as the data say, and when the text waits for a button. While the
letters come, it only checks that they have their colors. Once the text waits, it puts together
the two lines with the extracted letters and compares every pixel of them.
With --english it does the same with the English ROM and its map.

Needs Pillow and Mesen. See docs/guide/comparisons.md.
"""

import argparse
import json
import struct
import sys
import tempfile
from pathlib import Path

from PIL import Image, ImageChops

from mesen import emulator

FOLDER = emulator.ROOT / "extracted/world-map"
LETTERS = emulator.ROOT / "extracted/letters"
WIDTH, HEIGHT, LINES, BRIGHTEST = 256, 224, 239, 15
# The first lines of the capture are above the screen.
FIRST_LINE = 7
EVERY_FRAME = ("--snes.disableFrameSkipping=true",)
REGIONS = ("verdane", "agustria", "silesse", "aed", "isaach", "munster", "thracia", "miletos", "grannvale", "unitedGrannvale", "unifiedThracia")
# When the text shows its arrow, in its status.
ARROW = 0xC000
WAITS, SEEN = 4, 4
BLACK = (0, 0, 0)
# The number that each tone of the extracted letters has in the original: what smooths the stroke, the stroke, and what surrounds it.
TONES = {128: 1, 255: 2, 0: 3}
# The brightness of the line under the map, where the bottom edge goes on.
STRAY_LEVEL = 2


def five_bits(picture):
    """The colors as the console has them, from 0 to 31, and where there is something."""
    picture = picture.convert("RGBA")
    return picture.convert("RGB").point(lambda value: value >> 3), picture.getchannel("A").point(lambda value: 255 if value else 0)


def color(text):
    return tuple(int(text[i:i + 2], 16) >> 3 for i in (1, 3, 5))


def approach(current, target, step, steps):
    """A channel in one step of a change of color: an equal share of what is left, without the fraction, as the original divides it."""
    if step == 0:
        return current
    if step == steps + 1:
        return target
    share = (abs(target - current) << 8) // (steps - step + 1)
    return (current * 256 + (share if target >= current else -share)) >> 8


class Shadow:
    """The colors of the light under a marker. The original has only one, and its steps go on when it changes to another marker."""

    def __init__(self, times):
        self.times, self.step = times, 0
        self.picture = self.mask = None
        self.target, self.colors = [], []

    def load(self, picture):
        """Puts it out. Without a picture, the one before goes on, but nobody sees it."""
        if picture:
            self.picture, self.mask = picture
            self.target = sorted({pixel for pixel, seen in zip(self.picture.getdata(), self.mask.getdata()) if seen})
        self.colors = [BLACK] * len(self.target)

    def move(self, counter, ticks, goal):
        if counter % self.times[ticks]:
            return
        steps = self.times["shadowSteps"]
        if self.step > steps + 1:
            self.step = 0
            return
        self.colors = [tuple(approach(now, to, self.step, steps) for now, to in zip(old, new)) for old, new in zip(self.colors, goal)]
        self.step += 1

    def draw(self):
        now = dict(zip(self.target, self.colors))
        result = Image.new("RGB", self.picture.size)
        result.putdata([now.get(pixel, BLACK) if seen else BLACK for pixel, seen in zip(self.picture.getdata(), self.mask.getdata())])
        return result


class Letters:
    """What the box says each time that it waits, put together with the extracted letters."""

    def __init__(self, language, colors):
        sheet = json.loads((LETTERS / "letters.json").read_text(encoding="utf-8"))[language]
        picture = Image.open(LETTERS / f"{sheet['picture']}.png").convert("RGBA")
        self.size, self.colors = 16, [None, *colors]
        self.letters = {}
        for i, letter in enumerate(sheet["letters"]):
            left, top = i % 32 * self.size, i // 32 * self.size
            pixels = picture.crop((left, top, left + self.size, top + self.size)).getdata()
            self.letters[letter] = [TONES[pixel[0]] if pixel[3] else 0 for pixel in pixels], sheet["widths"][i]
        self.closer = {before + pair["next"] for pair in sheet["closer"] for before in pair["before"]}
        self.texts = list(self.read(language))

    @staticmethod
    def read(language):
        steps = json.loads((emulator.ROOT / "extracted/chapters/prologue-narration.json").read_text(encoding="utf-8"))["steps"]
        spaces = {"spaceOnePixel": 1, "spaceFourPixels": 4}
        for step in steps:
            if step["step"] != "narrate":
                continue
            lines = [[]]
            for cue in step["text"][language]:
                action = cue.get("action")
                if cue["cue"] == "text":
                    lines[-1] += cue["text"]
                elif action in spaces:
                    lines[-1].append(spaces[action])
                elif action == "newLine":
                    lines = [*lines, []][-2:]
                elif action == "scroll":
                    lines = [[]]
                elif action == "waitForInput":
                    yield [list(line) for line in lines]

    def line(self, line):
        """The number of the color of each pixel, and where the next letter would go."""
        pixels, left = {}, 0
        for i, letter in enumerate(line):
            if isinstance(letter, int):
                left += letter
                continue
            numbers, width = self.letters[letter]
            for at, number in enumerate(numbers):
                place = left + at % self.size, at // self.size
                pixels[place] = pixels.get(place, 0) | number
            following = line[i + 1] if i + 1 < len(line) else None
            left += width - (isinstance(following, str) and letter + following in self.closer)
        return {place: number for place, number in pixels.items() if number}, left

    def compare(self, number, picture, background, text):
        """
        The original does not send the last column of a line if it is the first one of a tile, and it only has the edge of a letter. There
        the box has to be seen as if it had no text.
        """
        left, top, right, _ = text
        compared = 0
        for i, line in enumerate(self.texts.pop(0)):
            pixels, end = self.line(line)
            if out := [place for place in pixels if place[0] >= right - left]:
                sys.exit(f"Frame {number}: the line {i} goes out of the box, at {out[0]}.")
            pixels = {place: number for place, number in pixels.items() if not (place[0] == end and end % 8 == 0 and number == 3)}
            for y in range(self.size):
                # Also where there are no letters, so that none of their pixels can be missing from the extracted ones.
                for x in range(right - left):
                    place, color = (left + x, top + i * self.size + y), pixels.get((x, y), 0)
                    actual, expected = picture.getpixel(place), self.colors[color] if color else background.getpixel(place)
                    if actual != expected:
                        sys.exit(f"Frame {number}: the text has {actual} at ({x}, {y}) of the line {i} instead of {expected}.")
            compared += len(pixels)
        return compared


class Narration:
    """What the original shows in each frame, put together with the extracted data."""

    def __init__(self, is_english):
        self.data = json.loads((FOLDER / "world-map.json").read_text(encoding="utf-8"))
        self.pictures = {name: five_bits(Image.open(FOLDER / f"{name}.png")) for name in self.data["pictures"]}
        self.map, self.map_mask = self.pictures[self.data["englishMap" if is_english else "map"]]
        lines, mask = self.pictures[self.data["lines"]]
        # Enough to cut a screen from any place of what repeats.
        size = (WIDTH + lines.width, HEIGHT + 2 * lines.height)
        self.lines, self.lines_mask = Image.new("RGB", size), Image.new("L", size)
        for y in range(0, size[1], lines.height):
            for x in range(0, size[0], lines.width):
                self.lines.paste(lines, (x, y))
                self.lines_mask.paste(mask, (x, y))
        self.lines_size = lines.size
        self.regions = {region["region"]: self.pictures[region["picture"]] for region in self.data["regions"]}
        self.markers = {marker["marker"]: marker for marker in self.data["markers"]}
        self.lit = None  # A region, or the place of the shadow of a marker.
        self.region_step = self.region_way = 0
        self.shadow = Shadow(self.data["markerTimes"])
        self.slots, self.counts, self.loaded, self.portraits = {}, {}, {}, {}
        # What the original has ready for its next frame, and what the screen shows.
        self.ready, self.taken = [], None
        self.shown = self.light(), []
        self.is_waiting = False

    def run(self, steps):
        """Does what the original did before a frame, in order."""
        for step in filter(None, steps.split(";")):
            name, *values = step.split()
            getattr(self, f"run_{name}", lambda *_: None)(*map(int, values))

    def run_showMarker(self, x, y, slot, number):
        self.slots[slot] = {"marker": self.markers[number // 2], "x": x, "y": y}
        place = self.slots[slot]["marker"].get("shadow")
        self.shadow.load(place and self.pictures[place["picture"]])
        self.lit = place

    def run_hideMarker(self, slot):
        self.slots.pop(slot, None)
        self.counts.pop(slot, None)

    def run_loadMapPortrait(self, slot, low, high):
        self.loaded[slot] = five_bits(Image.open(FOLDER / f"portraits/{low | high << 8}.png"))

    def run_fadeInMapPortrait(self, slot, x, y):
        self.portraits[slot] = {"picture": self.loaded[slot], "x": x, "y": y, "floor": 0, "seen": True, "in": [*self.data["portraitFade"]["floors"]]}

    def run_fadeOutMapPortrait(self, slot):
        self.portraits[slot]["out"] = self.data["portraitFade"]["floors"][::-1]

    def run_highlight(self, region):
        self.lit, self.region_step, self.region_way = REGIONS[region], 0, 1

    def run_endHighlight(self):
        self.region_step, self.region_way = len(self.data["light"]["levels"]) - 1, -1

    def run_clearNarration(self):
        self.lit = None

    # What changes by itself. The original first shows a step, and then goes on to the next one.
    def run_region(self, counter):
        light = self.data["light"]
        self.level = light["levels"][self.region_step]
        if counter % light["ticks"] == 0:
            step = self.region_step + self.region_way
            if 0 <= step < len(light["levels"]):
                self.region_step = step
            elif self.region_way < 0 and isinstance(self.lit, str):
                self.lit = None

    def run_shadowIn(self, counter):
        self.shadow.move(counter, "shadowInTicks", self.shadow.target)

    def run_shadowOut(self, counter):
        self.shadow.move(counter, "shadowOutTicks", [BLACK] * len(self.shadow.target))

    def run_portraitIn(self, counter, slot):
        portrait = self.portraits[slot]
        self.fade_portrait(portrait, portrait["in"], counter, "inTicks", 0)

    def run_portraitOut(self, counter, slot):
        """It starts from the colors that there are, even if the portrait is still appearing."""
        portrait = self.portraits[slot]
        if self.fade_portrait(portrait, portrait["out"], counter, "outTicks", portrait["floor"]):
            portrait["seen"] = False

    def fade_portrait(self, portrait, steps, counter, ticks, least):
        """Returns whether it was the last step. The steps are those that are left."""
        portrait["floor"] = max(least, steps[0])
        if counter % self.data["portraitFade"][ticks] == 0:
            steps.pop(0)
        return not steps

    def run_sprites(self, counter):
        """The console gets what was ready, and the original prepares the next sprites. Those of the markers move on here."""
        # The colors of the portraits are newer than their places.
        self.shown = self.light(), [
            (picture.point(lambda value, floor=portrait[0]["floor"]: max(value, floor)) if portrait else picture, mask, x, y)
            for picture, mask, x, y, *portrait in self.ready
        ]
        times = self.data["markerTimes"]
        self.ready = []
        for slot, marker in sorted(self.slots.items()):
            count = self.counts.get(slot, 0)
            for piece in reversed(marker["marker"]["pieces"][:count]):
                picture, mask = self.pictures[piece["picture"]]
                size = picture.height
                if picture.width > size:
                    at = counter // times["colorTicks"] % times["colors"] * size
                    picture, mask = (layer.crop((at, 0, at + size, size)) for layer in (picture, mask))
                if piece["flipped"]:
                    picture, mask = picture.rotate(180), mask.rotate(180)
                self.ready.append((picture, mask, marker["x"] + piece["x"], marker["y"] + piece["y"]))
            if counter % times["pieceTicks"] == 0 and count < len(marker["marker"]["pieces"]):
                self.counts[slot] = count + 1
        # In front of the markers. In each kind, the last slot goes in front of the others.
        for _, portrait in sorted(self.portraits.items()):
            picture, mask = (layer.crop((0, 0, 48, 64)) for layer in portrait["picture"])
            if portrait["seen"]:
                self.ready.append((picture, mask, portrait["x"], portrait["y"], portrait))
        if self.is_waiting:
            # The text says which arrow it is in the frame before.
            arrow = self.data["box"]["next"]
            name = "dark" if (counter - 1) % arrow["ticks"] < arrow["darkTicks"] else "bright"
            self.ready.append((*self.pictures[arrow[name]], arrow["x"], arrow["y"]))

    def draw(self, camera, brightness):
        view = self.data["view"]
        x, y = camera
        there = (x, y, x + WIDTH, y + HEIGHT)
        light, sprites = self.shown
        taken = light.copy()
        left, up = x % self.lines_size[0], y % self.lines_size[1]
        where = (left, up, left + WIDTH, up + HEIGHT)
        taken.paste(self.lines.crop(where), (0, 0), self.lines_mask.crop(where))
        # Where the map is empty, what lights up is seen as it is.
        rows = light.copy()
        rows.paste(ImageChops.subtract(self.map.crop(there), taken), (0, 0), self.map_mask.crop(there))
        for picture, mask, left, up in sprites:
            rows.paste(picture, (left, up), mask)
        shown = Image.new("RGB", (WIDTH, HEIGHT))
        end = view["top"] + view["height"]
        area = (view["left"], view["top"], view["left"] + view["width"], end)
        shown.paste(rows.crop(area), area)
        levels = {view["top"] + i: level for i, level in enumerate(view["topEdge"])}
        levels |= {end - len(view["bottomEdge"]) + i: level for i, level in enumerate(view["bottomEdge"])}
        for line, level in levels.items():
            self.dim(shown, (0, line, WIDTH, line + 1), min(level, brightness))
        self.dim(shown, (0, view["top"] + len(view["topEdge"]), WIDTH, end - len(view["bottomEdge"])), brightness)
        self.box(shown, brightness)
        # The original stops the map one line before it changes the layer of the light, so its own colors show there.
        stray = (view["left"], end, view["left"] + view["width"], end + 1)
        shown.paste(light.crop(stray), stray)
        self.dim(shown, stray, min(STRAY_LEVEL, brightness))
        return shown

    @staticmethod
    def dim(picture, area, level):
        if level < BRIGHTEST:
            picture.paste(picture.crop(area).point(lambda value: value * level // BRIGHTEST), area)

    def light(self):
        """What is taken from the map, without the lines."""
        taken = Image.new("RGB", (WIDTH, HEIGHT))
        if isinstance(self.lit, str):
            taken.paste((self.level, 0, 0), (0, 0), self.regions[self.lit][1])
        elif self.lit:
            taken.paste(self.shadow.draw(), (self.lit["x"], self.lit["y"]), self.shadow.mask)
        return taken

    def box(self, shown, brightness):
        box = self.data["box"]
        picture, mask = self.pictures[box["picture"]]
        area = (box["x"], box["y"], box["x"] + picture.width, box["y"] + picture.height)
        shown.paste(picture, area, mask)
        # The original changes layers there, and shows nothing.
        shown.paste(BLACK, (box["x"], box["y"], area[2], box["y"] + box["hiddenRows"]))
        for picture, mask, left, up in self.shown[1]:
            if up >= box["y"]:
                shown.paste(picture, (left, up), mask)
        self.dim(shown, area, brightness)


def read_frames(folder):
    """The state and the whole picture of each frame. The capture only has the lines that changed."""
    lines = [bytes(WIDTH * 2)] * LINES
    data = (folder / "lines.bin").open("rb")
    head = data.read(4)
    for line in (folder / "frames.txt").read_text().splitlines():
        parts = line.split("|")
        number = int(parts[0])
        while len(head) == 4 and struct.unpack("<HH", head)[0] == number:
            lines[struct.unpack("<HH", head)[1]] = data.read(WIDTH * 2)
            head = data.read(4)
        picture = Image.frombytes("RGB", (WIDTH, HEIGHT), b"".join(lines[FIRST_LINE:FIRST_LINE + HEIGHT]), "raw", "BGR;15")
        blue, green, red = picture.split()
        yield parts, Image.merge("RGB", (red, green, blue)).point(lambda value: value >> 3)


class Comparison:
    def __init__(self, is_english):
        self.narration = Narration(is_english)
        box = self.narration.data["box"]
        view = self.narration.data["view"]
        # Where the letters go. The frame of the box starts after it.
        self.text = (box["textX"], box["textY"], view["left"] + view["width"] - box["textX"] + view["left"], box["textY"] + 2 * box["lineHeight"])
        colors = [color(box["text"][name]) for name in ("soft", "stroke", "outline")]
        self.letters, self.says = set(colors), Letters("english" if is_english else "japanese", colors)
        self.said = self.waited = 0
        self.frames = self.pixels = self.letter_pixels = self.trips = 0
        self.left_from = None

    def check(self, number, expected, actual, brightness):
        difference = ImageChops.difference(expected, actual)
        if difference.getbbox():
            text = actual.crop(self.text)
            changed = difference.crop(self.text)
            letters = {tuple(channel * brightness // BRIGHTEST for channel in letter) for letter in self.letters}
            others = [pixel for pixel, change in zip(text.getdata(), changed.getdata()) if change != BLACK and pixel not in letters]
            self.letter_pixels += sum(change != BLACK for change in changed.getdata())
            difference.paste(BLACK, self.text)
            if others or difference.getbbox():
                where = difference.getbbox() or self.text
                sys.exit(f"Frame {number} differs from the game in the area {where}, or its letters have other colors: {sorted(set(others))[:5]}.")
        self.frames += 1
        self.pixels += WIDTH * HEIGHT

    def compare(self, folder):
        """The console shows a frame with what was ready before it, but it takes the brightness as late as it can."""
        before, target, since = None, None, 0
        levels, is_open, is_ending = [], False, False
        for (number, level, place, status, steps), picture in read_frames(folder):
            number, level, status = int(number), int(level), int(status)
            place = tuple(int(part) for part in place.split())
            for step in steps.split(";"):
                if step.startswith("scrollWorldMap"):
                    if levels:
                        self.check_arrival(number, before[0], target)
                    x, x_high, y, y_high = (int(part) for part in step.split()[1:])
                    target, since = (x | x_high << 8, y | y_high << 8), number
                    self.left_from = before[0] if before else place
                is_ending |= step == "fadeOutWorldMap"
            # Until the map appears, the screen before it goes dark.
            is_open |= before is not None and level == 0 and place == target
            if is_ending and level > BRIGHTEST:
                self.check_arrival(number, before[0], target)
                break
            self.narration.is_waiting = before is not None and before[1] & ARROW != 0
            self.narration.run(steps)
            counters = [int(step.split()[1]) for step in steps.split(";") if step.startswith("sprites")]
            counter = counters[-1] if counters else before[2] if before else 0
            if is_open:
                old_place = before[0]
                expected = self.narration.draw(old_place, level)
                self.check(number, expected, picture, level)
                # The last letter takes a moment to be seen.
                self.waited = self.waited + 1 if before[1] & WAITS else 0
                if self.waited == SEEN:
                    self.said += self.says.compare(number, picture, expected, self.text)
                if levels:
                    self.check_place(number, old_place, place, target, since)
                if not levels or levels[-1][0] != level:
                    levels.append((level, number, counter))
            before = place, status, counter
        else:
            sys.exit("The capture ends before the narration does.")
        if self.says.texts:
            sys.exit(f"The narration does not wait {len(self.says.texts)} of the times that it should.")
        self.check_fades(levels)

    @staticmethod
    def check_arrival(number, place, target):
        if place != target:
            sys.exit(f"The map is still at {place} in frame {number}, and it had to get to {target}.")

    def check_place(self, number, old, new, target, since):
        step = self.narration.data["view"]["scrollStep"]
        # Both sides move at once, until each one gets there.
        closer = tuple(was + max(-step, min(step, to - was)) for was, to in zip(old, target))
        if new not in (old, closer):
            sys.exit(f"The map goes from {old} to {new} in frame {number}, on its way to {target}.")
        if new == target and old != target:
            # The original waits one frame after the first step. It takes longer if it is loading something.
            distance = max(abs(to - was) for was, to in zip(self.left_from, target)) // step
            if not distance <= number - since + 1 <= distance + 2:
                sys.exit(f"The map takes {number - since + 1} frames to go from {self.left_from} to {target}.")
            self.trips += 1

    def check_fades(self, levels):
        view = self.narration.data["view"]
        expected = [*range(BRIGHTEST + 1), *range(BRIGHTEST - 1, -1, -1)]
        if [level for level, *_ in levels] != expected:
            sys.exit(f"The brightness goes through {[level for level, *_ in levels]}.")
        opening, ending = levels[1:BRIGHTEST + 1], levels[BRIGHTEST + 1:]
        times = {(later[1] - sooner[1]) for sooner, later in zip(ending, ending[1:])}
        periods = {(later[2] - sooner[2]) for sooner, later in zip(opening, opening[1:])}
        if times != {view["fadeOutTicks"]} or periods != {view["fadeInTicks"]}:
            sys.exit(f"The game takes {periods} frames to get one level brighter, and {times} to get one level darker.")


def main():
    parser = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    parser.add_argument("rom", nargs="?", type=Path)
    parser.add_argument("--english", action="store_true")
    parser.add_argument("--keep", type=Path, help="a folder for the capture, outside the repository. If it already has one, it is used again")
    options = parser.parse_args()
    if options.keep and options.keep.resolve().is_relative_to(emulator.ROOT):
        sys.exit("Keep the capture outside the repository: it is of the original game.")
    if options.english:
        path = options.rom or emulator.ROOT / "fe4_english.smc"
        rom = emulator.read_rom(path) if path.is_file() else sys.exit(f"There is no {path}. Give the path of the English ROM.")
    else:
        rom = emulator.find_japanese_rom(options.rom)

    comparison = Comparison(options.english)
    with tempfile.TemporaryDirectory(prefix="fe4-world-map-") as temporary:
        folder = options.keep or Path(temporary)
        folder.mkdir(parents=True, exist_ok=True)
        if not (folder / emulator.FINISHED).exists():
            emulator.run("capture_world_map.lua", folder, rom, EVERY_FRAME, seconds=600)
        comparison.compare(folder)
    print(f"{comparison.frames} frames and {comparison.pixels} pixels, {comparison.letter_pixels} of them of letters, and {comparison.said} compared with the extracted ones. The map moves {comparison.trips} times. No other differences.")


if __name__ == "__main__":
    main()
