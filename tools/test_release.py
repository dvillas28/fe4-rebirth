"""Synthetic checks for desktop package inspection. No ROM or Godot required."""
import hashlib
import struct
import unittest

from release import inspect_bytes, inspect_name, inspect_pack


def pack(content):
    name = b"project.binary\0\0"
    header = struct.pack("<4s5I2Q", b"GDPC", 4, 4, 8, 0, 2, 40, 40 + len(content))
    index = struct.pack("<II", 1, len(name)) + name
    return header + content + index + struct.pack("<QQ16sI", 0, len(content), hashlib.md5(content).digest(), 0)


class InspectionTests(unittest.TestCase):
    def test_private_names(self):
        inspect_name(".godot/uid_cache.bin")
        for name in ("saves/slot1.json", "settings.cfg", "a.state", "rom.bin", "current-v3/map.json",
                     "GAME.SMC", "extracted/map.json", "folder\\extracted\\sprite.png"):
            with self.subTest(name=name), self.assertRaises(ValueError):
                inspect_name(name)

    def test_library_paths(self):
        for path in (r"c:\users\ana\x", "/root/x", "/mnt/d/ana/x", "/home/ana/src", "/Users/ana/x"):
            for encoding in ("utf-8", "utf-16le", "utf-16be"):
                with self.subTest(path=path, encoding=encoding), self.assertRaises(ValueError):
                    inspect_bytes("game.dll", b"\0" + path.encode(encoding))

    def test_pack(self):
        inspect_pack(pack(b"safe"))
        with self.assertRaisesRegex(ValueError, "Personal path"):
            inspect_pack(pack(b"/home/ana/src"))
        with self.assertRaisesRegex(ValueError, "Invalid PCK entry"):
            inspect_pack(pack(b"safe").replace(b"safe", b"edit"))


if __name__ == "__main__":
    unittest.main()
