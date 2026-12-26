"""Synthetic checks for desktop package inspection. No ROM or Godot required."""
import hashlib
import io
import struct
import subprocess
import unittest
import zipfile

from release import inspect_bytes, inspect_name, inspect_pack, verify


def pack(content):
    name = b"project.binary\0\0"
    header = struct.pack("<4s5I2Q", b"GDPC", 4, 4, 8, 0, 2, 40, 40 + len(content))
    index = struct.pack("<II", 1, len(name)) + name
    return header + content + index + struct.pack("<QQ16sI", 0, len(content), hashlib.md5(content).digest(), 0)


class InspectionTests(unittest.TestCase):
    def test_private_names(self):
        inspect_name(".godot/uid_cache.bin")
        for name in ("saves/slot1.json", "settings.cfg", "a.state", "rom.bin", "current-v3/map.json",
                     "rom.smc.bak", "settings.cfg.bak", "data-respaldo/map.json", "data-backup/map.json", "slot1.json",
                     "slot-1.json", "game/slot-1.json.bak", "data.bak/map.json", "extracted.bak/map.json",
                     "rom.smc.old", "rom.smc~", "GAME.SMC", "extracted/map.json", "folder\\extracted\\sprite.png"):
            with self.subTest(name=name), self.assertRaises(ValueError):
                inspect_name(name)

    def test_library_paths(self):
        for path in (r"c:\users\ana\x", "/media/ana/x", "/root/x", "/mnt/d/ana/x", "/home/ana/src", "/Users/ana/x"):
            for encoding in ("utf-8", "utf-16le", "utf-16be"):
                with self.subTest(path=path, encoding=encoding), self.assertRaises(ValueError):
                    inspect_bytes("game.dll", b"\0" + path.encode(encoding))

    def test_linux_requires_invariant_globalization(self):
        package = io.BytesIO()
        with zipfile.ZipFile(package, "w") as archive:
            archive.writestr("data_Fe4.Game_linuxbsd_x86_64/Fe4.Game.runtimeconfig.json",
                             b'{"runtimeOptions":{"configProperties":{}}}')
        with self.assertRaisesRegex(ValueError, "invariant globalization"):
            verify(package, "linux")

    def test_compressed_resource(self):
        # Split the path across frames so a scan of the compressed bytes cannot find it.
        frames = [subprocess.run(["zstd", "-c"], input=block, stdout=subprocess.PIPE, check=True).stdout
                  for block in (b"...../ho", b"me/ana")]
        resource = struct.pack("<4s5I", b"RSCC", 2, 8, 14, *map(len, frames)) + b"".join(frames) + b"RSCC"
        self.assertNotIn(b"/home/", resource)
        with self.assertRaisesRegex(ValueError, "Personal path"):
            inspect_pack(pack(resource))

    def test_pack(self):
        inspect_pack(pack(b"safe"))
        with self.assertRaisesRegex(ValueError, "Personal path"):
            inspect_pack(pack(b"/home/ana/src"))
        with self.assertRaisesRegex(ValueError, "Invalid PCK entry"):
            inspect_pack(pack(b"safe").replace(b"safe", b"edit"))


if __name__ == "__main__":
    unittest.main()
