#!/usr/bin/env python3
"""Compares the history of Jugdral and the card of the chapter with the original game in Mesen.

It starts a new game twice. In the first one, Start is pressed before the paper moves,
and then all the other buttons, one by one, which must not change anything: it checks how long each part takes, and compares one of each seven
frames, and all of the first and the last ones, until the screen is black. In the second one, Start skips the
history and the narration, and every button is pressed during the card, which
must not notice: it compares all of its frames. Each frame is put together with
the extracted pictures and times. With --english it does the same with the English ROM.

Needs Pillow and Mesen. See docs/guide/comparisons.md.
"""

import argparse
import json
import sys
import tempfile
from collections import namedtuple
from pathlib import Path

from PIL import Image, ImageChops

from mesen import emulator

OPENING = emulator.ROOT / "extracted/opening"
WIDTH, HEIGHT, MOST, BRIGHTEST = 256, 224, 31, 15
PARTS = ("history", "card")
OFF = 0x80
# The first lines of the capture are above the screen.
FIRST_LINE = 7
EVERY_FRAME = ("--snes.disableFrameSkipping=true",)
# What a frame sets shows in the next one.
DELAY = 1
# In the first frame of the card, the letters have already moved this far: the console reads their place while it draws.
MOVED = 2
# The steps of the original, by their number.
SETUP, FIRST_ROW, SCROLL, HOLD, NEW_GAME, NARRATION = 0x1C, 0x1F, 0x20, 0x21, 0x22, 0x2A
CARD_IN, CARD_HOLD, CARD_OUT = 0x25, 0x26, 0x27
# One of each so many frames of the history is captured.
EACH = 7
# How long the original takes until the paper moves, and then from when it starts the new game, which depends on what it loads. The last ones can take one
# more or less, by the parity of the frame.
OPENS = 24
LOADING = {"the narration": 11, "black": 29, "the map appears": 103}
# The original adds the wave of the card to what its memory had. In these lines the ROM has the texture this far to the left, and the game, this
# other.
LEFTOVERS = {93: (0, 4), 94: (6, 38), 96: (19, 52), 99: (35, 39), 103: (57, 61), 110: (68, 101), 112: (61, 93), 115: (41, 45)}
# Where the paper is in its layer when it starts.
PAPER_TOP = 0x20
Frame = namedtuple("Frame", "number step brightness clouds paper text song across")


def five_bits(picture):
    """The console has 5 bits for each channel, and the pictures repeat the upper ones."""
    return picture.point([value >> 3 for value in range(256)] * 3)


def load(name):
    """The colors, and where there is something."""
    picture = Image.open(OPENING / f"{name}.png").convert("RGBA")
    return five_bits(picture.convert("RGB")), picture.getchannel("A").point(lambda alpha: 255 if alpha else 0)


def plain(color, size=(WIDTH, HEIGHT)):
    return Image.new("RGB", size, color)


def wrapped(picture, top):
    """The screen over a picture that repeats downwards."""
    top %= picture.height
    screen = plain((0, 0, 0))
    for y in range(-top, HEIGHT, picture.height):
        screen.paste(picture, (0, y))
    return screen


class Comparison:
    def __init__(self, is_english):
        self.data = json.loads((OPENING / "opening.json").read_text(encoding="utf-8"))
        self.language = "english" if is_english else "japanese"
        self.frames = self.pixels = 0

    def check(self, folder, part, number, expected):
        with Image.open(folder / f"{part}-{number:05}.ppm") as picture:
            actual = five_bits(picture.convert("RGB").crop((0, FIRST_LINE, WIDTH, FIRST_LINE + HEIGHT)))
        box = ImageChops.difference(actual, expected).getbbox()
        if box:
            place = next(
                (x, y) for y in range(box[1], box[3]) for x in range(box[0], box[2]) if actual.getpixel((x, y)) != expected.getpixel((x, y)))
            sys.exit(f"{part}, frame {number} differs in {box}. At {place}, the game has {actual.getpixel(place)}, and the extracted data {expected.getpixel(place)}.")
        self.frames += 1
        self.pixels += WIDTH * HEIGHT

    @staticmethod
    def equal(what, actual, expected):
        if actual != expected:
            sys.exit(f"{what}: the game has {actual}, and the extracted data {expected}.")

    def history(self, folder):
        data = self.data["history"]
        frames = read_times(folder)
        steps = {step: [frame for frame in frames if frame.step == step] for step in (SETUP, FIRST_ROW, SCROLL, HOLD)}
        scroll, hold = steps[SCROLL], steps[HOLD]
        self.equal("How long the paper waits", len(steps[FIRST_ROW]), data["startTicks"])
        self.equal("How long the end stays", len(hold), data["holdTicks"])
        self.equal("The song", next(frame.song for frame in frames if frame.step > SETUP and frame.song), data["song"])
        self.equal("How long it takes until the paper moves", scroll[0].number - steps[SETUP][0].number, OPENS)
        # It looks at the parity of the frame, so the first pixel can take one less.
        first = next(i for i, frame in enumerate(scroll) if frame.paper > PAPER_TOP)
        ticks = data["scrollTicks"]
        if not 1 <= first <= ticks:
            sys.exit(f"The paper starts to go up after {first} frames.")

        def offset(i):
            return 0 if i < first else min((i - first) // ticks + 1, data["scrollPixels"])

        clouds = scroll[0].clouds
        for i, frame in enumerate(scroll):
            self.equal(f"Where the paper is in frame {i}", (frame.paper - PAPER_TOP, frame.text - PAPER_TOP), (offset(i), offset(i)))
            self.equal(f"Where the clouds are in frame {i}", (frame.clouds - clouds, frame.across), (i // data["cloudTicks"], scroll[0].across))
        # When it would show the last line, it finds the end instead.
        self.equal("How many frames the paper moves for", len(scroll), first + ticks * data["scrollPixels"])
        self.equal("Where the paper stays", {(frame.paper - PAPER_TOP, frame.text - PAPER_TOP) for frame in hold}, {(data["scrollPixels"],) * 2})
        self.equal("Where the clouds stay", {(frame.clouds, frame.across) for frame in hold}, {(clouds + len(scroll) // data["cloudTicks"], scroll[0].across)})

        paper, paper_mask = load(data["paper"]["name"])
        text, text_mask = load(data[self.language]["picture"])
        tint, tint_mask = load(data["clouds"])
        tint = Image.composite(tint, plain((0, 0, 0), tint.size), tint_mask)
        placed = {frame.number: frame for frame in frames}
        numbers = numbers_of(folder, "history")
        black = next(frame.number for frame in frames if frame.step == NARRATION and frame.brightness & OFF)
        self.covers("history", numbers, scroll[0].number + DELAY, black, EACH)
        for number in numbers:
            frame = placed[number - DELAY]
            if frame.step < SCROLL:
                # The menu goes away.
                continue
            top = frame.paper - PAPER_TOP
            box = (0, top, WIDTH, top + HEIGHT)
            screen = plain((0, 0, 0))
            screen.paste(paper.crop(box), (0, 0), paper_mask.crop(box))
            letters = ImageChops.subtract(text.crop(box), wrapped(ImageChops.offset(tint, -frame.across, 0), frame.clouds))
            screen.paste(letters, (0, 0), text_mask.crop(box))
            # The narration makes it darker, until it turns the screen off.
            brightness = 0 if frame.brightness & OFF else frame.brightness
            self.check(folder, "history", number, screen.point([value * brightness // BRIGHTEST for value in range(256)] * 3))
        self.story(frames)

    @staticmethod
    def covers(part, numbers, first, last, each=1):
        """Nothing is left without a capture for longer than it should."""
        inside = [number for number in numbers if first <= number <= last]
        if not inside or inside[0] - first >= each or last - inside[-1] >= each or any(later - number > each for number, later in zip(inside, inside[1:])):
            sys.exit(f"The captures of {part} do not cover the frames from {first} to {last}.")

    def story(self, frames):
        """How long each thing takes, for the spec."""
        begin = next(frame.number for frame in frames if frame.step == SETUP)
        marks = [(name, next(frame.number for frame in frames if frame.number > begin and test(frame)) - begin) for name, test in (
            ("the paper moves", lambda frame: frame.step == SCROLL), ("the end", lambda frame: frame.step == HOLD),
            ("the new game", lambda frame: frame.step == NEW_GAME), ("the narration", lambda frame: frame.step == NARRATION),
            ("black", lambda frame: frame.brightness & OFF), ("the map appears", lambda frame: frame.step == -1 and frame.brightness == 1))]
        start = dict(marks)["the new game"]
        for name, at in marks:
            if name in LOADING and abs(at - start - LOADING[name]) > 1:
                sys.exit(f"The game takes {at - start} frames until {name}, instead of {LOADING[name]}.")
        print("  Frames since a new game is chosen: " + ", ".join(f"{name} {at}" for name, at in marks))

    def card(self, folder):
        data, frames = self.data["card"], read_times(folder)
        chapter = next(chapter for chapter in data["chapters"] if chapter["chapter"] == 0)
        appear, stay, leave = ([frame for frame in frames if frame.step == step] for step in (CARD_IN, CARD_HOLD, CARD_OUT))
        self.equal("How long the card stays", len(stay), chapter["holdTicks"])
        self.equal("The song", next(frame.song for frame in appear if frame.song), chapter["song"])
        # The first frame of this step is that of the previous one, which only prepares it.
        appear = appear[1:]
        self.equal("How long the card takes to appear and to go away", (len(appear), len(leave)), (len(data["fadeIn"]["brightness"]), len(data["fadeOut"]["brightness"]) + 1))

        name = chapter[self.language]
        letters, mask = load(name["picture"])
        texture, _ = load(data["texture"])
        whole, whole_mask = plain((0, 0, 0)), Image.new("L", (WIDTH, HEIGHT))
        whole.paste(letters, (name["x"], name["y"]))
        whole_mask.paste(mask, (name["x"], name["y"]))
        waves = self.waves(folder)
        self.equal("How often the texture goes up", {later.paper - frame.paper for frame, later in zip(stay, stay[data["textureTicks"]:])}, {1})
        self.equal("How often the texture goes up", {later.paper - frame.paper for frame, later in zip(stay, stay[1:])}, {0, 1})
        background = plain(tuple(data["background"][channel] for channel in ("red", "green", "blue")))

        levels = [*zip(data["fadeIn"]["brightness"], data["fadeIn"]["shade"]), *[(BRIGHTEST, 0)] * chapter["holdTicks"],
                  *zip(data["fadeOut"]["brightness"], data["fadeOut"]["shade"])]
        start = appear[0].number
        tops = {frame.number: frame.paper for frame in frames}
        numbers = numbers_of(folder, "card")
        # Also the first one that is black again.
        self.covers("card", numbers, start + DELAY, start + DELAY + len(levels))
        for number in numbers:
            i = number - start - DELAY
            brightness, shade = levels[i] if 0 <= i < len(levels) else (0, MOST)
            waving = self.waving(texture, tops[number - DELAY], waves)
            lit = ImageChops.add(ImageChops.subtract(whole, plain((shade,) * 3)), waving)
            lit = lit.point([min(MOST, value) for value in range(256)] * 3)
            screen = background.copy()
            for y, line in enumerate(data["lines"]):
                slide = line["slide"]
                left = max(0, abs(slide) - i - MOVED) * (1 if slide > 0 else -1)
                self.paste_line(screen, whole, whole_mask, waving, shade, y, left) if left else screen.paste(
                    lit.crop((0, y, WIDTH, y + 1)), (0, y), whole_mask.crop((0, y, WIDTH, y + 1)))
            self.check(folder, "card", number, screen.point([value * brightness // BRIGHTEST for value in range(256)] * 3))

    @staticmethod
    def waving(texture, top, waves):
        """The texture as it is on the screen: it goes up, and each line is moved to its side."""
        screen = wrapped(texture, top)
        for y, wave in enumerate(waves):
            if wave:
                screen.paste(ImageChops.offset(screen.crop((0, y, WIDTH, y + 1)), -wave, 0), (0, y))
        return screen

    @staticmethod
    def paste_line(screen, letters, mask, behind, shade, y, left):
        """A line of the letters out of its place. The texture stays in its own."""
        line, line_mask = plain((0, 0, 0), (WIDTH, 1)), Image.new("L", (WIDTH, 1))
        line.paste(letters.crop((0, y, WIDTH, y + 1)), (left, 0))
        line_mask.paste(mask.crop((0, y, WIDTH, y + 1)), (left, 0))
        line = ImageChops.add(ImageChops.subtract(line, plain((shade,) * 3, (WIDTH, 1))), behind.crop((0, y, WIDTH, y + 1)))
        screen.paste(line.point([min(MOST, value) for value in range(256)] * 3), (0, y), line_mask)

    def waves(self, folder):
        """How far to the left the console shows each line of the texture.

        The original adds what the ROM says to what its memory had, so some lines are in another place.
        """
        told = [tuple(map(int, line.split())) for line in (folder / "wave.txt").read_text(encoding="utf-8").splitlines()]
        actual = [offset % WIDTH for count, offset in told for _ in range(count)]
        actual += [actual[-1]] * (HEIGHT - len(actual))
        expected = [line["wave"] for line in self.data["card"]["lines"]]
        changed = {y: (other, one) for y, (one, other) in enumerate(zip(actual, expected, strict=True)) if one != other}
        self.equal("The lines with something else in the memory", changed, LEFTOVERS)
        print(f"  What the memory had moves the texture in {len(changed)} lines: {', '.join(f'{y} ({one} to {other})' for y, (one, other) in changed.items())}")
        return actual


def read_times(folder):
    return [Frame(*map(int, line.split())) for line in (folder / "times.txt").read_text(encoding="utf-8").splitlines()]


def numbers_of(folder, kind):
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
        with tempfile.TemporaryDirectory(prefix="fe4-opening-") as temporary:
            folder = options.keep / part if options.keep else Path(temporary)
            folder.mkdir(parents=True, exist_ok=True)
            (folder / "part").write_text(part, encoding="utf-8")
            print(f"{part}:", flush=True)
            emulator.run("capture_opening.lua", folder, rom, EVERY_FRAME, starts_game=False)
            getattr(comparison, part)(folder)
    print(f"{comparison.frames} frames and {comparison.pixels} pixels. No differences.")


if __name__ == "__main__":
    main()
