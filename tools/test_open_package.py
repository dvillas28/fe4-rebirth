#!/usr/bin/env python3
"""Checks that open_package.py refuses what is not the ROM screen.

Without arguments it uses drawn screens. With FE4_PACKAGE=<package.zip> it also breaks that package and opens it.
"""
import os
from pathlib import Path
import struct
import tempfile
import unittest
import zlib

from open_package import EXPECTED, check_screen, extract, open_game, read_png

PACKAGE = os.environ.get("FE4_PACKAGE")


def png(width, height, pixels):
    rows = b"".join(b"\0" + pixels[y * width * 3:(y + 1) * width * 3] for y in range(height))
    chunks = ((b"IHDR", struct.pack(">2I5B", width, height, 8, 2, 0, 0, 0)), (b"IDAT", zlib.compress(rows)), (b"IEND", b""))
    return b"\x89PNG\r\n\x1a\n" + b"".join(struct.pack(">I", len(data)) + kind + data + struct.pack(">I", zlib.crc32(kind + data))
                                           for kind, data in chunks)


class ScreenTests(unittest.TestCase):
    def setUp(self):
        self.width, self.height, self.pixels = read_png(EXPECTED.read_bytes())

    def erase(self, left, top, right, bottom):
        """The screen with that area painted with the color of its first pixel."""
        pixels = bytearray(self.pixels)
        color = pixels[(top * self.width + left) * 3:][:3]
        for y in range(top, bottom):
            pixels[(y * self.width + left) * 3:(y * self.width + right) * 3] = color * (right - left)
        return png(self.width, self.height, bytes(pixels))

    def test_same_screen(self):
        self.assertEqual(check_screen(EXPECTED.read_bytes()), 0)

    def test_smooth_edges_may_change(self):
        softer = bytes(min(255, value + 20) for value in self.pixels)
        self.assertEqual(check_screen(png(self.width, self.height, softer)), 0)

    def test_empty_windows(self):
        for color in (b"\0\0\0", b"\xff\xff\xff", self.pixels[:3]):
            with self.subTest(color=color), self.assertRaisesRegex(ValueError, "not the screen"):
                check_screen(png(self.width, self.height, color * (self.width * self.height)))

    def test_missing_parts(self):
        for name, area in {"title": (280, 170, 520, 202), "Browse": (915, 385, 992, 408), "0%": (620, 490, 660, 512)}.items():
            with self.subTest(name=name), self.assertRaisesRegex(ValueError, "not the screen"):
                check_screen(self.erase(*area))

    def test_other_size(self):
        with self.assertRaisesRegex(ValueError, "The window is"):
            check_screen(png(2, 2, b"\0" * 12))


@unittest.skipUnless(PACKAGE, "FE4_PACKAGE does not name a package.")
class PackageTests(unittest.TestCase):
    def setUp(self):
        temp = tempfile.TemporaryDirectory(ignore_cleanup_errors=True)
        self.addCleanup(temp.cleanup)
        self.game, self.profile = Path(temp.name, "game"), Path(temp.name, "profile")
        self.screenshot = Path(temp.name, "screenshot.png")
        extract(PACKAGE, self.game)

    def refuse(self, reason):
        with self.assertRaisesRegex(ValueError, reason) as caught:
            open_game(self.game, self.profile, self.screenshot)
        print("Refused:", caught.exception, flush=True)

    def remove(self, *names):
        found = [path for path in self.game.rglob("*") if path.name in names]
        self.assertTrue(found)
        for path in found:
            path.unlink()

    def test_without_the_game_code(self):
        self.remove("Fe4.Game.dll")
        self.refuse("")

    def test_without_its_own_dotnet(self):
        # With a .NET of the computer in its place, this would open.
        self.remove("libhostfxr.so", "hostfxr.dll", "libcoreclr.so", "coreclr.dll")
        self.refuse("")

    def test_data_that_cannot_be_opened(self):
        # The same window, with an error message in it.
        name = "0" * 32
        data = self.profile / "godot/app_userdata/FE4/data"
        (data / name).mkdir(parents=True)
        # Whatever the current version of the format is, in DataInstallation.cs.
        for version in range(1, 100):
            (data / f"current-v{version}").write_text(name)
        self.refuse("not the screen")


if __name__ == "__main__":
    unittest.main()
