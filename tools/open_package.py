#!/usr/bin/env python3
"""Opens the package of this system as a new player would, and checks that it asks for the ROMs.

    python3 tools/open_package.py <package.zip> <screenshot.png>

The game records its own first frames, and the last one must be tools/rom_screen.png. So an empty window,
an error or a program that only stays open does not pass. It needs a screen, but no ROMs, Godot or .NET.
If the ROM screen changes on purpose, look at the new screenshot and replace tools/rom_screen.png with it.
"""
import os
from pathlib import Path
import shutil
import struct
import subprocess
import sys
import tempfile
import zipfile
import zlib

EXPECTED = Path(__file__).with_name("rom_screen.png")
FRAMES = 30
SECONDS = 60
# Each graphics driver blends the edges of the letters in its own way. A missing or an extra word changes many more.
SAME_COLOR = 48
DIFFERENT_PIXELS = 40


def read_png(data):
    """Width, height and RGB bytes of a PNG of 8 bits per channel, the kind that Godot writes."""
    if data[:8] != b"\x89PNG\r\n\x1a\n":
        raise ValueError("The screenshot is not a PNG. Open the package again.")
    pos, compressed, header = 8, b"", b""
    while pos < len(data):
        size, kind = struct.unpack_from(">I4s", data, pos)
        chunk = data[pos + 8:pos + 8 + size]
        header = chunk if kind == b"IHDR" else header
        compressed += chunk if kind == b"IDAT" else b""
        pos += size + 12
    width, height, depth, color, _, _, interlaced = struct.unpack(">2I5B", header)
    if depth != 8 or color not in (2, 6) or interlaced:
        raise ValueError("Unsupported PNG. Use RGB or RGBA with 8 bits per channel, without interlacing.")
    step = 3 if color == 2 else 4
    stride = width * step
    raw = zlib.decompress(compressed)
    above, pixels = bytearray(stride), bytearray()
    for row in range(height):
        start = row * (stride + 1)
        method, line = raw[start], bytearray(raw[start + 1:start + 1 + stride])
        if method == 2:
            line = bytearray((a + b) & 255 for a, b in zip(line, above))
        elif method:
            for i in range(stride):
                left = line[i - step] if i >= step else 0
                up, corner = above[i], above[i - step] if i >= step else 0
                if method == 1:
                    guess = left
                elif method == 3:
                    guess = (left + up) // 2
                else:
                    near = left + up - corner
                    guess = min((left, up, corner), key=lambda value: abs(near - value))
                line[i] = (line[i] + guess) & 255
        above = line
        if step == 4:
            rgb = bytearray(width * 3)
            for channel in range(3):
                rgb[channel::3] = line[channel::4]
            line = rgb
        pixels += line
    return width, height, bytes(pixels)


def check_screen(screenshot):
    """Raises an error unless the PNG is the screen that asks for the ROMs."""
    width, height, pixels = read_png(screenshot)
    expected_width, expected_height, expected = read_png(EXPECTED.read_bytes())
    if (width, height) != (expected_width, expected_height):
        raise ValueError(f"The window is {width}x{height}, not {expected_width}x{expected_height}.")
    different = {i // 3 for i, (a, b) in enumerate(zip(pixels, expected)) if abs(a - b) > SAME_COLOR}
    if len(different) > DIFFERENT_PIXELS:
        raise ValueError(f"This is not the screen that asks for the ROMs: {len(different)} pixels are different.")
    return len(different)


def extract(package, folder):
    with zipfile.ZipFile(package) as archive:
        for entry in archive.infolist():
            path = Path(archive.extract(entry, folder))
            mode = entry.external_attr >> 16
            if mode and os.name == "posix":
                path.chmod(mode & 0o777)


def open_game(folder, profile, screenshot):
    """Opens an extracted package with that profile, and returns how many pixels are different."""
    frames = profile / "frames"
    frames.mkdir(parents=True)
    log = profile / "log.txt"
    # Without these, the game would look for the .NET or the profile of this computer.
    environment = {key: value for key, value in os.environ.items() if not key.upper().startswith(("DOTNET", "CORECLR", "XDG_DATA"))}
    environment.update(XDG_DATA_HOME=str(profile), XDG_CONFIG_HOME=str(profile), XDG_CACHE_HOME=str(profile),
                       APPDATA=str(profile), LOCALAPPDATA=str(profile))
    binary = folder / ("FE4.exe" if os.name == "nt" else "FE4.x86_64")
    try:
        with log.open("wb") as output:
            code = subprocess.run([binary, "--write-movie", frames / "f.png", "--quit-after", str(FRAMES)], cwd=folder,
                                  env=environment, stdin=subprocess.DEVNULL, stdout=output, stderr=subprocess.STDOUT,
                                  timeout=SECONDS).returncode
    except subprocess.TimeoutExpired:
        raise ValueError(f"The game was still open after {SECONDS} seconds, without recording {FRAMES} frames.") from None
    finally:
        # The folders are temporary, and nobody needs to see where they are.
        text = log.read_text(encoding="utf-8", errors="replace")
        for path, name in ((profile, "<profile>"), (folder, "<game>")):
            text = text.replace(str(path), name).replace(path.as_posix(), name)
        print(text, flush=True)
        recorded = sorted(frames.glob("*.png"))
        if recorded:
            shutil.copyfile(recorded[-1], screenshot)
    if code:
        raise ValueError(f"The game ended with code {code}.")
    if len(recorded) < FRAMES - 1:
        raise ValueError(f"The game recorded {len(recorded)} frames, not {FRAMES}.")
    return check_screen(recorded[-1].read_bytes())


def main():
    if len(sys.argv) != 3:
        sys.exit(__doc__)
    package, screenshot = map(Path, sys.argv[1:])
    with tempfile.TemporaryDirectory(ignore_cleanup_errors=True) as temp:
        extract(package, Path(temp, "game"))
        try:
            different = open_game(Path(temp, "game"), Path(temp, "profile"), screenshot)
        except (OSError, ValueError) as error:
            sys.exit(f"FAILED: {package.name}: {error}\nDo not publish it. Look at {screenshot} and at the messages above.")
    print(f"{package.name} asks for the ROMs. {different} pixels are different from {EXPECTED.name}.")


if __name__ == "__main__":
    main()
