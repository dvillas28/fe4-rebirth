"""Runs Lua scripts on the original game, in Mesen 2.1.1 without a window.

Mesen gets a settings folder of its own, which is deleted afterwards, so the
user's settings and saved games are neither read nor changed.
"""

import hashlib
import os
import shutil
import subprocess
import sys
import tempfile
import zipfile
from pathlib import Path

import heavy

ROOT = Path(__file__).resolve().parents[2]
SCRIPTS = Path(__file__).resolve().parent
JAPANESE_SHA1 = "90f0bdeaf0151899f96281258fcb30899fbd0d44"
HEADER = 512
# Mesen brings its own C++ library, which clashes with some systems' unless that one loads first.
SYSTEM_LIBRARY = Path("/lib/x86_64-linux-gnu/libstdc++.so.6")
# What start_game.lua leaves when a script ends well or fails.
FINISHED = "finished"
ERROR = "error.txt"


def find_mesen():
    """The MESEN variable, or else what the PATH has."""
    chosen = os.environ.get("MESEN")
    mesen = shutil.which(chosen) if chosen else shutil.which("Mesen") or shutil.which("mesen")
    if mesen:
        return mesen
    where = f"MESEN says {chosen}, which is not a program." if chosen else "Mesen is not in the PATH."
    sys.exit(f"{where} Install Mesen 2.1.1 as docs/guide/comparisons.md says, and set MESEN to the path of its program.")


def read_rom(path):
    """A ROM's bytes without the header, or None if the file has no ROM."""
    if path.suffix.lower() == ".zip":
        with zipfile.ZipFile(path) as file:
            names = [name for name in file.namelist() if Path(name).suffix.lower() in (".smc", ".sfc")]
            data = file.read(names[0]) if names else b""
    else:
        data = path.read_bytes()
    return data[len(data) % 1024 :] if len(data) % 1024 in (0, HEADER) else None


def find_japanese_rom(path=None):
    """The bytes of the given ROM, or of the one in the repository's root."""
    if path and not path.is_file():
        sys.exit(f"There is no file {path}. Give the path of the Japanese ROM.")
    files = [path] if path else sorted(file for kind in ("*.smc", "*.sfc", "*.zip") for file in ROOT.glob(kind))
    for file in files:
        rom = read_rom(file)
        if rom and hashlib.sha1(rom).hexdigest() == JAPANESE_SHA1:
            return rom
    if path:
        sys.exit(f"{path} is not the Japanese 1.0 ROM, the only one this works with. README.md has its SHA-1.")
    sys.exit(f"The Japanese ROM is missing. Put it or link it in {ROOT}, or give its path.")


def run(script, output, rom, options=(), seconds=150, starts_game=True):
    """Runs one of the scripts of this folder, which can save files in the output folder.

    The script starts a new game with start_game.lua, unless starts_game says otherwise, and calls finish() when it is done.
    """
    mesen = find_mesen()
    output = output.resolve()
    for name in (FINISHED, ERROR):
        (output / name).unlink(missing_ok=True)
    with tempfile.TemporaryDirectory(prefix="fe4-mesen-") as folder:
        folder = Path(folder)
        settings = folder / "config/Mesen2"
        settings.mkdir(parents=True)
        # Without this file, Mesen opens its welcome window and runs nothing.
        (settings / "settings.json").write_text("{}")
        (folder / "fe4.sfc").write_bytes(rom)
        # A single file, because Mesen does not tell a script where it is.
        parts = [f"local OUTPUT = [==[{output}/]==]\n"]
        parts += [(SCRIPTS / name).read_text(encoding="utf-8") for name in (("start_game.lua",) if starts_game else ()) + (script,)]
        (folder / "script.lua").write_text("\n".join(parts), encoding="utf-8")

        environment = {**os.environ}
        for kind in ("config", "cache", "data"):
            environment[f"XDG_{kind.upper()}_HOME"] = str(folder / kind)
        environment.pop("DISPLAY", None)
        environment.pop("WAYLAND_DISPLAY", None)
        if SYSTEM_LIBRARY.exists():
            environment["LD_PRELOAD"] = str(SYSTEM_LIBRARY)
        command = [
            mesen,
            "--testrunner",
            f"--timeout={seconds}",
            "--debug.scriptWindow.allowIoOsAccess=true",
            "--snes.port1.type=SnesController",
            *options,
            folder / "script.lua",
            folder / "fe4.sfc",
        ]
        try:
            with heavy.turn(f"Mesen with {script}"):
                result = subprocess.run(command, env=environment, capture_output=True, text=True, errors="replace", timeout=seconds + 30, close_fds=False)
        except subprocess.TimeoutExpired:
            sys.exit(f"Mesen did not close after {seconds + 30} seconds.")
        if (output / ERROR).exists():
            sys.exit(f"{script} failed: {(output / ERROR).read_text(encoding='utf-8', errors='replace')}")
        if result.returncode != 0 or not (output / FINISHED).exists():
            lines = [line for line in (result.stdout + result.stderr).splitlines() if "Uninitialized memory read" not in line]
            sys.exit(
                f"Mesen did not finish {script}, which it has {seconds} seconds for. Check that it is version 2.1.1. "
                f"It ended with code {result.returncode} and said:\n" + "\n".join(lines[-20:])
            )
