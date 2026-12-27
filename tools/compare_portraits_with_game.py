"""Compare the faces and animated mouths of the first two speakers with Mesen."""

import tempfile
from pathlib import Path

from PIL import Image

from mesen import emulator


def compare(frame, number, left):
    sheet = Image.open(emulator.ROOT / f"extracted/portraits/{number}.png")
    x = 32 if left else 160
    screen = Image.open(frame).convert("RGB").crop((x, 96, x + 48, 160))
    # The mouth phase varies between runs. Require an exact match to a whole frame.
    if sheet.size != (80, 64):
        raise SystemExit(f"Wrong sheet dimensions for portrait {number}.")
    for mouth in (0, 32, 48):
        face = sheet.crop((0, 0, 48, 64))
        if mouth:
            face.paste(sheet.crop((48, mouth, 80, mouth + 16)), (0, 32))
        if left:
            face = face.transpose(Image.Transpose.FLIP_LEFT_RIGHT)
        opaque = [(a[:3], b) for a, b in zip(face.getdata(), screen.getdata()) if a[3]]
        differences = sum(a != b for a, b in opaque)
        if opaque and not differences:
            print(f"{frame.name}: portrait {number}, mouth row {mouth}.")
            return len(opaque)
    raise SystemExit(f"{frame.name}: no matching frame for portrait {number}.")


def main():
    with tempfile.TemporaryDirectory() as folder:
        folder = Path(folder)
        emulator.run("capture_portraits.lua", folder, emulator.find_japanese_rom())
        total = 0
        for frame in (2250, 2400, 2550):
            image = folder / f"{frame}.png"
            total += compare(image, 7, True) + compare(image, 23, False)
        print(f"Two portraits in three frames, {total} opaque pixels. No differences.")


if __name__ == "__main__":
    main()
