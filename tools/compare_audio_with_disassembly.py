"""Compare extracted PCM with an independent load of the disassembly's audio files."""
import ctypes
from pathlib import Path
import struct
import sys
import wave


def compare(root, output):
    audio = root / "audio"
    state = bytearray(0x10200)
    state[:27] = b"SNES-SPC700 Sound File Data"
    struct.pack_into("<H", state, 37, 0x200)
    state[43] = 255
    for target in (0x200, 0x660, 0x1BC0, 0xC502, 0xFF80):
        data = (audio / "driver" / f"{target:04X}.bin").read_bytes()
        state[256 + target:256 + target + len(data)] = data

    blocks = bytearray()

    def upload(target, directory, *ids):
        suffix = "brr" if directory == "samples" else "bin"
        for number in ids:
            data = (audio / directory / f"{number:03X}.{suffix}").read_bytes()
            blocks.extend(struct.pack("<HH", target, len(data)) + data + bytes(len(data) % 2))
            target += len(data)

    # Startup, script 17 and indirect list 0x3C in audio/sound_data.asm.
    upload(0xFFF8, "chunks", 0x340)
    upload(0xFE6C, "instruments", 0x328)
    upload(0xFD48, "directories", 0x329)
    upload(0x3204, "samples", 0x32A)
    blocks.extend(bytes(4))
    upload(0xC500, "sequences", 0x65)
    upload(0xFE00, "instruments", 0x146)
    upload(0xFD00, "directories", 0x147)
    upload(0x7400, "samples", *range(0xD7, 0xDC))
    upload(0xFFF8, "chunks", 0x340)
    upload(0x2380, "chunks", 0xD4)
    upload(0xFEE4, "instruments", 0x32B)
    upload(0xFD98, "directories", 0x32C)
    upload(0x4BA7, "samples", 0x32D)

    blocks.extend(bytes(4))
    library = "fe4spc.dll" if sys.platform == "win32" else "libfe4spc.so"
    render = ctypes.CDLL(str(Path("native/spc", library).resolve())).render
    for name, command in (("map-cursor", 5), ("menu-cursor", 6), ("confirm", 8), ("cancel", 33), ("prologue", 203)):
        with wave.open(str(output / (name + ".wav")), "rb") as wav:
            pcm = wav.readframes(wav.getnframes())
        expected = ctypes.create_string_buffer(128000 * (64 if command == 203 else 3))
        result = render(bytes(state), len(state), bytes(blocks), len(blocks),
                        command, expected, len(expected) // 2)
        if result < 0 or not pcm or pcm != expected.raw[:len(pcm)]:
            raise ValueError(f"{name}: PCM differs or rendering failed ({result})")
        if command != 203 and any(expected.raw[len(pcm):]):
            raise ValueError(f"{name}: effect was truncated")
        print(f"{name}: {len(pcm) // 2} matching samples")


if __name__ == "__main__":
    compare(Path(sys.argv[1]), Path("extracted/audio"))
