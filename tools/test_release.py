"""Synthetic checks for desktop package inspection. No ROM or Godot required."""
import hashlib
import io
import json
from pathlib import Path
import struct
import subprocess
import tempfile
import unittest
import zipfile

from release import SYMBOL_READER, inspect_bytes, inspect_name, inspect_pack, remove_symbol_reader, verify


def pack(content):
    name = b"project.binary\0\0"
    header = struct.pack("<4s5I2Q", b"GDPC", 4, 4, 8, 0, 2, 40, 40 + len(content))
    index = struct.pack("<II", 1, len(name)) + name
    return header + content + index + struct.pack("<QQ16sI", 0, len(content), hashlib.md5(content).digest(), 0)


def windows_package(missing=None, **extra):
    folder = "data_Fe4.Game_windows_x86_64/"
    files = {name: b"x" for name in ("FE4.exe", *(folder + name for name in (
        "coreclr.dll", "hostfxr.dll", "fe4spc.dll", "Fe4.Game.dll", "Fe4.Core.dll", "Fe4.Extraction.dll",
        "GodotSharp.dll", "Fe4.Game.runtimeconfig.json", "Fe4.Game.deps.json")), *("licenses/" + name for name in (
            "GPL-3.0.txt", "NOTICE.txt", "LGPL-2.1.txt", "MinGW-w64.txt", "OFL.txt", "Audio.md", "Godot.txt",
            "LICENSE.TXT", "THIRD-PARTY-NOTICES.TXT", "DotNet-Windows.txt", "DotNet-Library-License.txt")))}
    files["FE4.pck"] = pack(b"safe")
    files.update({folder + name: data for name, data in extra.items()})
    files.pop(missing, None)
    package = io.BytesIO()
    with zipfile.ZipFile(package, "w") as archive:
        for name, data in files.items():
            archive.writestr(name, data)
    return package


class InspectionTests(unittest.TestCase):
    def test_private_names(self):
        inspect_name(".godot/uid_cache.bin")
        for name in ("saves/slot1.json", "settings.cfg", "a.state", "rom.bin", "current-v3/map.json",
                     "patch.ips", "patch.xdelta", "rom.smc.bak", "settings.cfg.bak", "data-respaldo/map.json", "data-backup/map.json", "slot1.json",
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

    def test_windows_requires_the_dotnet_notices(self):
        verify(windows_package(), "windows")
        for name in ("NOTICE.txt", "DotNet-Windows.txt", "DotNet-Library-License.txt"):
            with self.subTest(name=name), self.assertRaisesRegex(ValueError, f"Missing files .*{name}"):
                verify(windows_package("licenses/" + name), "windows")

    def test_linux_requires_the_notice(self):
        package = io.BytesIO()
        zipfile.ZipFile(package, "w").close()
        with self.assertRaisesRegex(ValueError, "Missing files .*NOTICE.txt"):
            verify(package, "linux")

    def test_windows_rejects_the_symbol_reader(self):
        for extra in ({SYMBOL_READER: b"x"}, {"Fe4.Game.deps.json": SYMBOL_READER.encode()}):
            with self.subTest(extra=extra), self.assertRaisesRegex(ValueError, "Unexpected Microsoft.DiaSymReader"):
                verify(windows_package(**extra), "windows")

    def test_library_of_another_platform(self):
        with self.assertRaisesRegex(ValueError, "libfe4spc.so is for another platform"):
            verify(windows_package(**{"libfe4spc.so": b"x"}), "windows")

    def test_remove_symbol_reader(self):
        with tempfile.TemporaryDirectory() as temp:
            folder = Path(temp)
            (folder / SYMBOL_READER).write_bytes(b"x")
            native = {SYMBOL_READER: {}, "coreclr.dll": {}}
            (folder / "Fe4.Game.deps.json").write_text(json.dumps(
                {"targets": {"net10.0": {"runtime": {"native": native}, "Fe4.Core": {}}}}))
            remove_symbol_reader(folder)
            self.assertFalse((folder / SYMBOL_READER).exists())
            deps = json.loads((folder / "Fe4.Game.deps.json").read_text())
            self.assertEqual(deps["targets"]["net10.0"], {"runtime": {"native": {"coreclr.dll": {}}}, "Fe4.Core": {}})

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
