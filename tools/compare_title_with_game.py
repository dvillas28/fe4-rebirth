#!/usr/bin/env python3
"""Compares the extracted title screen with the original game in Mesen, frame by frame.

It captures the title in the two ways in which it opens, after the intro and after
skipping it, and how it goes away. Then it puts together each frame with the
extracted pictures and times, and compares every pixel. With --english it does the
same with the English ROM and its letters.

Needs Pillow and Mesen. See docs/guide/comparisons.md.
"""

import argparse
import json
import struct
import sys
import tempfile
from pathlib import Path

from PIL import Image

from compare_windows_with_game import LINES, five_bits, load
from mesen import emulator

TITLE = emulator.ROOT / "extracted/title"
WIDTH, MOST, BRIGHTEST = 256, 31, 15
WHITE, BLACK = (MOST, MOST, MOST), (0, 0, 0)
PARTS = ("at-once", "intro", "music")
# What the list of cues sets shows two frames later. The fade in and the
# trade mark take two more, which the original spends loading.
DELAY, LOADING = 2, 2
# The first lines of the capture are above the screen.
FIRST_LINE = 7
EVERY_FRAME = ("--snes.disableFrameSkipping=true",)
# Where the list of parts of the song of the title starts, and where it goes back to, as the driver has it when it is there. The driver only has
# the first address for about a frame, so a capture can miss it.
SONG_PARTS, REPEATED_PART = "BC1", "BC18"
# The frames of the console per second, and the samples of its sound. The files say 32000.
FRAME_RATE, SOUND_RATE = 60.0988, 32040


def toward(pixel, target, steps):
    """A color that gets closer to another one by one in each channel."""
    return tuple(min(goal, channel + steps) if channel < goal else max(goal, channel - steps) for channel, goal in zip(pixel, target))


def add(pixel, light, sign=1):
    return tuple(min(MOST, max(0, channel + sign * more)) for channel, more in zip(pixel, light))


class Title:
    """What the original shows in a frame, put together with the extracted data."""

    def __init__(self, is_english):
        self.data = json.loads((TITLE / "title.json").read_text(encoding="utf-8"))
        self.pictures = {name: load(TITLE, name) for name in self.data["pictures"]}
        self.letters = self.data["english" if is_english else "japanese"]
        self.entrance = self.data["entrance"]

    def cues(self, name, what):
        return [cue["at"] for cue in self.data[name] if cue["what"] == what]

    def draw(self, rows, part, change=None, x=0, y=0):
        """Draws a part, moved, with its colors changed."""
        for top, line in enumerate(self.pictures[part["picture"]], part["y"] + y):
            if 0 <= top < LINES:
                for left, pixel in enumerate(line, part["x"] + x):
                    if pixel is not None and 0 <= left < WIDTH:
                        rows[top][left] = change(pixel) if change else pixel

    def empty(self):
        return [[None] * WIDTH for _ in range(LINES)]

    def background(self, columns=WIDTH // 2):
        """Its halves come in from the sides until they meet, that many columns of each one."""
        picture = [[pixel or BLACK for pixel in line] for line in self.pictures[self.data["background"]["picture"]]]
        half = WIDTH // 2
        return [line[half - columns:half] + [None] * (WIDTH - 2 * columns) + line[half:half + columns] for line in picture]

    def shade(self, rows, step):
        """The shadow of the letters over what there is already."""
        for shadow in self.letters["shadows"]:
            level = shadow.get("level", step["level"])
            self.draw_over(rows, shadow, step["x"], step["y"], lambda pixel, _: add(pixel, (level,) * 3, -1))

    def draw_over(self, rows, part, x, y, change):
        for top, line in enumerate(self.pictures[part["picture"]], part["y"] + y):
            for left, pixel in enumerate(line, part["x"] + x):
                if pixel is not None and 0 <= top < LINES and 0 <= left < WIDTH and rows[top][left] is not None:
                    rows[top][left] = change(rows[top][left], pixel)

    def lighten(self, letters, frame):
        """The light goes over the letters, and its picture wraps around."""
        place = self.letters["lightPlaces"][frame]
        picture = self.pictures[self.letters["light"]]
        for y, row in enumerate(letters):
            line = picture[(y - place["y"]) % len(picture)]
            for x, pixel in enumerate(row):
                light = line[(x - place["x"]) % len(line)]
                if pixel is not None and light is not None:
                    row[x] = add(pixel, light)

    @staticmethod
    def join(*layers):
        rows = [list(row) for row in layers[0]]
        for layer in layers[1:]:
            for y, line in enumerate(layer):
                for x, pixel in enumerate(line):
                    if pixel is not None:
                        rows[y][x] = pixel
        return rows

    def strokes(self, rows, count=None):
        for stroke in reversed(self.data["strokes"][:count]):
            self.draw(rows, stroke)

    def all_letters(self):
        rows = self.empty()
        for part in ("name", "subtitle", "tradeMark", "copyright"):
            self.draw(rows, self.letters[part])
        return rows

    def finish(self, rows, brightness=BRIGHTEST):
        return [[tuple(channel * brightness // BRIGHTEST for channel in pixel or BLACK) for pixel in row] for row in rows]

    def effects(self, name, frame, behind, letters):
        """The light, and then the shadow in its place."""
        light, shadow = self.cues(name, "light")[0], self.cues(name, "shadow")[0]
        if light <= frame < shadow:
            self.lighten(letters, frame - light)
        if frame >= shadow:
            steps = self.data["shadowSteps"]
            self.shade(behind, steps[min(frame - shadow, len(steps) - 1)])

    def brightness(self, name, frame, wait=0):
        level = BRIGHTEST
        for what, levels in (("fadeIn", self.data["fadeIn"]), ("fadeOut", self.data["fadeOut"])):
            for start in self.cues(name, what):
                if frame >= start + wait:
                    level = levels[min(frame - start - wait, len(levels) - 1)]
                elif what == "fadeIn":
                    level = 0
        return level

    def at_once(self, frame):
        behind, letters, sword = self.background(), self.all_letters(), self.empty()
        self.strokes(behind)
        self.draw(sword, self.data["sword"])
        self.effects("atOnce", frame, behind, letters)
        return self.finish(self.join(behind, sword, letters), self.brightness("atOnce", frame, LOADING))

    def after_intro(self, frame):
        """Before the background covers all, only what is over the end of the intro."""
        def since(what):
            return frame - self.cues("afterIntro", what)[0]

        times = self.entrance
        columns = max(0, min(WIDTH // 2, (since("background") - 1) * times["backgroundStep"]))
        behind, sprites, letters = self.background(columns), self.empty(), self.empty()
        strokes = sum(frame >= start for start in self.cues("afterIntro", "stroke"))
        self.strokes(behind, strokes)
        self.sword(sprites, since("sword"), frame % 2 == 1, strokes == 0)

        whitened = since("flash") // times["flashTicks"] + 1
        fallen = max(0, min(times["fallHeight"], since("fall") // times["fallTicks"] + 1)) if since("fall") >= 0 else 0
        self.draw(letters, self.letters["name"], lambda pixel: toward(WHITE, pixel, whitened), y=fallen - times["fallHeight"])
        # The subtitle is in the same layer, so it still goes down with the name for a moment.
        if since("subtitle") >= 0:
            color = tuple(times["subtitleColor"][channel] for channel in ("red", "green", "blue"))
            steps = since("subtitle") // times["subtitleTicks"] + 1
            self.draw(letters, self.letters["subtitle"], lambda pixel: toward(color, pixel, steps), y=fallen - times["fallHeight"])
        if since("marks") >= 0:
            self.draw(letters, self.letters["copyright"])
        if since("marks") >= LOADING:
            self.draw(letters, self.letters["tradeMark"])
        self.effects("afterIntro", frame, behind, letters)
        rows = self.join(behind, sprites, letters)
        level = self.brightness("afterIntro", frame)
        return [[pixel and tuple(channel * level // BRIGHTEST for channel in pixel) for pixel in row] for row in rows]

    def sword(self, rows, frame, is_odd, has_trail):
        if frame < 0:
            return
        path, last = self.entrance["swordPath"], self.entrance["swordPath"][-1]

        def draw(part, late):
            place = path[max(0, min(len(path) - 1, frame - late))]
            self.draw(rows, part, x=place["x"] - last["x"], y=place["y"] - last["y"])

        if has_trail:
            near, even, odd = self.entrance["swordTrailDelays"]
            draw(self.entrance["swordTrail"], odd if is_odd else even)
            draw(self.entrance["swordTrail"], near)
        draw(self.data["sword"], 0)

    def exit(self, frame):
        """All but the background are added to it, with half of each channel, and go dark."""
        times = self.data["exit"]
        rows = self.background()
        sprites = self.empty()
        self.strokes(sprites)
        self.draw(sprites, self.data["sword"])

        def dim(layer, ticks):
            steps = frame // ticks + 1
            return [[pixel and tuple(max(0, (channel >> 1) - steps) for channel in pixel) for pixel in row] for row in layer]

        front = self.join(dim(sprites, times["spritesTicks"]), dim(self.all_letters(), times["lettersTicks"]))
        return self.finish([[add(pixel, more) if more else pixel for pixel, more in zip(row, line)] for row, line in zip(rows, front)])


def capture(folder, name):
    picture = Image.open(folder / f"{name}.ppm")
    return five_bits(picture.crop((0, FIRST_LINE, WIDTH, FIRST_LINE + LINES)))


class Comparison:
    def __init__(self, is_english):
        self.title = Title(is_english)
        # In these lines the English title has 36 tiles of sprites, and the console draws 34 at most. In the Japanese one, a letter hides it.
        self.dropped = {(128, 124)} if is_english else set()
        self.pixels = self.frames = self.skipped = 0

    def check(self, folder, name, rows):
        for y, (row, line) in enumerate(zip(rows, capture(folder, name), strict=True)):
            for x, pixel in enumerate(row):
                if pixel is None:
                    continue
                if (x, y) in self.dropped:
                    self.skipped += 1
                    continue
                self.pixels += 1
                if pixel != line[x]:
                    sys.exit(f"{name} differs at {x}, {y}: the game has {line[x]}, and the extracted data {pixel}.")
        self.frames += 1

    def at_once(self, folder):
        shots = frames_of(folder, "title")
        for frame in shots:
            if frame >= DELAY:
                self.check(folder, f"title-{frame:04}", self.title.at_once(frame - DELAY))
        last = max(shots)
        for frame in frames_of(folder, "exit"):
            # The first ones still show the title.
            self.check(folder, f"exit-{frame:04}", self.title.exit(frame - DELAY) if frame >= DELAY else self.title.at_once(last - DELAY + frame))

    def intro(self, folder):
        first = self.title.cues("afterIntro", "flash")[0]
        for frame in frames_of(folder, "intro"):
            if frame >= first + DELAY:
                self.check(folder, f"intro-{frame:04}", self.title.after_intro(frame - DELAY))

    def music(self, folder):
        """The song must go back to the same part after what its file repeats."""
        parts = [line.split() for line in (folder / "times.txt").read_text(encoding="utf-8").splitlines()]
        returns = [int(frame) for frame, part in parts if part == REPEATED_PART]
        began = next(int(frame) for frame, part in parts if part.startswith(SONG_PARTS))
        header = (emulator.ROOT / "extracted/audio/title.wav").read_bytes()[:112]
        start, end = struct.unpack_from("<II", header, 88)
        expected = (end + 1 - start) / SOUND_RATE * FRAME_RATE
        periods = [later - earlier for earlier, later in zip(returns, returns[1:])]
        if len(periods) < 2 or any(abs(period - expected) > 1 for period in periods):
            sys.exit(f"The song of the title repeats after {periods} frames in the game, and after {expected:.1f} in its file.")
        if (start / SOUND_RATE * FRAME_RATE) < returns[0] - began:
            sys.exit("The file of the song of the title repeats something from before the part that the game repeats.")
        print(f"  The song repeats after {periods} frames in the game, and after {expected:.1f} in its file.")


def frames_of(folder, kind):
    return sorted(int(path.stem.split("-")[1]) for path in folder.glob(f"{kind}-*.ppm"))


def main():
    parser = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    parser.add_argument("rom", nargs="?", type=Path)
    parser.add_argument("--english", action="store_true")
    parser.add_argument("--part", choices=PARTS, action="append", help="only this one; it can be given more than once")
    parser.add_argument("--keep", type=Path, help="a folder for the captures, outside the repository")
    options = parser.parse_args()
    if options.keep and options.keep.resolve().is_relative_to(emulator.ROOT):
        sys.exit("Keep the captures outside the repository: they are of the original game.")
    if options.english:
        path = options.rom or emulator.ROOT / "fe4_english.smc"
        rom = emulator.read_rom(path) if path.is_file() else sys.exit(f"There is no {path}. Give the path of the English ROM.")
    else:
        rom = emulator.find_japanese_rom(options.rom)

    comparison = Comparison(options.english)
    for part in options.part or PARTS:
        with tempfile.TemporaryDirectory(prefix="fe4-title-") as temporary:
            folder = options.keep / part if options.keep else Path(temporary)
            folder.mkdir(parents=True, exist_ok=True)
            (folder / "part").write_text(part, encoding="utf-8")
            print(f"{part}:", flush=True)
            emulator.run("capture_title.lua", folder, rom, EVERY_FRAME, starts_game=False)
            getattr(comparison, part.replace("-", "_"))(folder)
    print(f"{comparison.frames} frames and {comparison.pixels} pixels. No differences.")
    if comparison.skipped:
        print(f"Left out, in {comparison.skipped} frames: {sorted(comparison.dropped)}, which the console does not draw because the line has too many sprites.")


if __name__ == "__main__":
    main()
