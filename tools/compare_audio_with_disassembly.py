"""Compare extracted PCM with an independent load of the disassembly's audio files."""
import ctypes
from pathlib import Path
import struct
from statistics import correlation
import sys
import wave
import tempfile


# Stereo frames at successive returns of SPC RAM pointer $24 to $C506
# ($C508 for the ending), observed one frame at a time. For death, exclude
# the longer first pass, which starts at frame 24004.
PATTERN_RETURNS = {
    "prologue": (113141, 1910713, 3708281, 5505801),
    "allied": (117538, 1107969, 2098231, 3088491),
    "victory": (315454, 1010133, 1704853, 2399493),
    "verdane": (126730, 1636708, 3146592, 4656603),
    "world-map": (4454, 2203560, 4402680, 6601838),
    "precombat": (48190, 638019, 1227843, 1817667),
    "talk": (8407, 734294, 1460246, 2186198),
    "death": (1422733, 2820813, 4218893, 5617037),
    "chapter-intro": (7383, 1685335, 3363351, 5041303),
    "abduction": (51710, 559007, 1066399, 1573743),
    "reinforcements": (158997, 749272, 1339548, 1929752),
    "arvis": (10031, 1209198, 2408302, 3607470),
    "town-grannvale": (1982, 1440067, 2878083, 4316179),
    "town-verdane": (1833, 700846, 1399918, 2098990),
    "ending": (250363, 1339264, 2428176, 3517056),
    # $24 returns to $BC18 for these two. The first song of the intro ends.
    "title-intro-end": (1962124, 3414028, 4865868, 6317772),
    "title": (969544, 2421452, 3873292, 5325196),
}


def check_music_period(name, start, frames):
    returns = PATTERN_RETURNS[name]
    intervals = [b - a for a, b in zip(returns, returns[1:])]
    if start < returns[0] or not min(intervals) <= frames <= max(intervals):
        raise ValueError(f"{name}: loop at {start} for {frames} frames disagrees with SPC returns {returns}")


def check_loop(path, pcm, rendered, music):
    # Follow the original driver past the WAV boundary and compare its
    # amplitude envelope with the loop, without assuming a period.
    header = path.read_bytes()[:112]
    start, end = struct.unpack_from("<II", header, 88)
    if header[36:40] != b"smpl" or end + 1 != len(pcm) // 4 or start >= end:
        raise ValueError(f"{path}: invalid loop")
    samples = memoryview(rendered).cast("h")
    frames = end + 1 - start
    if music:
        check_music_period(path.stem, start, frames)
    width = 1600 if music else 64
    if path.stem == "minimap-scroll":
        # The noise varies within each pulse. Compare its 16 ms envelope.
        width = 512
        if frames != 16896:
            raise ValueError(f"{path}: expected one 33-block scroll pulse")

    def envelope(first):
        return [sum(map(abs, samples[2*i:2*(i+width)]))
                for i in range(first, first + frames - width + 1, width)]

    match = correlation(envelope(start), envelope(end + 1))
    print(f"{path.stem}: loop correlation {match:.3f}")
    if match < 0.8:
        raise ValueError(f"{path}: loop does not follow the driver's envelope")


def compare(root, output, reference=None):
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
    startup = bytes(blocks)
    library = "fe4spc.dll" if sys.platform == "win32" else "libfe4spc.so"
    render = ctypes.CDLL(str(Path("native/spc", library).resolve())).render_with_registers
    # Script lists in audio/sound_data.asm. The event scripts omit chunk 340.
    songs = [
        ("prologue", 0x65, 0x146, range(0xD7, 0xDC)),
        ("verdane", 0x72, 0x160, [0xDC, 0xF0, 0xD8, 0x117, 0x118]),
        ("allied", 0x7C, 0x174, [0xDC, 0xED, 0xE9, 0xEA, 0xF1]),
        ("victory", 0x71, 0x15E, [0xF9, 0xF0, 0x100, 0xDA, 0xE7, 0xE2, 0xE4]),
        ("world-map", 0xB4, 0x1F0, [0xDC, 0x12E, 0xDE, 0x13C, 0x13E]),
        ("precombat", 0xC9, 0x218, [0xDC, 0xF9, 0x12E, 0xDE, 0xDA]),
        ("talk", 0xC5, 0x210, [0xF9, 0xDD, 0x100, 0xDA, 0x142]),
        ("death", 0xC7, 0x214, [0x13F, 0x103]),
        ("chapter-intro", 0xC8, 0x216, [0xF9, 0xDC, 0x12E, 0x100, 0xE7, 0x104]),
        ("abduction", 0x7E, 0x178, [0xDC, 0xDD, 0xD8, 0xDA, 0xE4, 0xE5]),
        ("reinforcements", 0x9A, 0x1BA, [0xF9, 0xEF, 0x100, 0x137, 0x117, 0x104, 0xE4]),
        ("arvis", 0xCC, 0x21A, [0x103, 0x108, 0xDC, 0xDA]),
        ("town-grannvale", 0xCA, 0x19C, [0x126, 0xEF, 0x127]),
        ("town-verdane", 0x8F, 0x19A, [0x126, 0x10E, 0xF0, 0xF6, 0xE1]),
        ("game-over", 0xAC, 0x1E0, [0x106, 0xF9, 0x101]),
        ("ending", 0xCE, 0x21E, [0xF9, 0xDC, 0x12E, 0xE0, 0xDE, 0xEA, 0xE3]),
    ]
    effects = {
        "text": 1,
        "map-cursor": 5, "menu-cursor": 6, "confirm": 8, "cancel": 33,
        "menu-switch": 0x07, "menu-open": 0x09, "accept": 0x0A, "save-write": 0x0E,
        "status-down": 0x11, "status-up": 0x12, "invalid": 0x22,
        "minimap-open": 0x19, "minimap-scroll": 0x1B, "minimap-close": 0x1D,
        "title-fade": 0x1E, "title-flash": 0x84,
        "unit-previous": 0x10026, "unit-next": 0x10027, "transaction": 0x10070,
        "walk": 0x1001, "march": 0x1002, "ride": 0x1003, "gallop": 0x1004, "flight": 0x1005,
        "hit": 0x1091, "ranged": 0x1093, "fatal": 0x1094, "no-damage": 0x1095, "dodge": 0x1097,
        "critical": 0x104E, "skill": 0x103D, "cry-1": 0x1021, "cry-2": 0x1022, "cry-3": 0x1023,
        "raid": 0x1048, "destroyed": 0x1049, "fire-launch": 0x1051, "fire-impact": 0x104B,
        "village-fire": 0x104C, "heal": 0x1071, "recover": 0x1073, "valflame-orb": 0x104D, "valflame-impact": 0x1064,
        "level-up": 0x91, "obtained": 0x92, "loss": 0x93, "village-gold": 0x94, "castle-taken": 0x95,
        "lovers": 0x1029, "sortie": 0x1001A,
        "siblings": 0x102D, "crit-arrival": 0x102C, "stat-gain": 35,
        "edain-event": 0x1006A, "evans-event": 0x1006B,
        "exp-start": 11, "exp-tick": 13,
    }

    def check(name, command, loop, script=None):
        with wave.open(str(output / (name + ".wav")), "rb") as wav:
            pcm = wav.readframes(wav.getnframes())
        expected = ctypes.create_string_buffer(max(128000 * 3, len(pcm) * 2 if loop else len(pcm) + 256000))
        registers = ctypes.create_string_buffer(128)
        result = render(bytes(state), len(state), bytes(blocks), len(blocks),
                        command, expected, len(expected) // 2, registers)
        if result < 0 or not any(pcm) or pcm != expected.raw[:len(pcm)]:
            raise ValueError(f"{name}: PCM differs or rendering failed ({result})")
        if reference is not None and script is not None:
            addresses = [12, 28, 44, 60, 13, 77, 125, 109, 108, *range(15, 128, 16)]
            for address, original in zip(addresses, reference[script], strict=True):
                actual = registers.raw[address]
                if actual != original:
                    raise ValueError(f"{name}: DSP ${address:02X} = ${actual:02X}, Mesen ${original:02X}")
            print(f"{name}: {len(addresses)} matching DSP registers")
        if loop:
            check_loop(output / (name + ".wav"), pcm, expected.raw, script is not None)
        elif command == 11:
            if len(pcm) < 128000 * 2:
                raise ValueError("Experience counter needs at least two seconds before its stop command")
        elif command in (0x1E, 201, 0x10005, 0x10013) or name in ("title-intro", "jugdral-history") or 0x91 <= command <= 0x95:
            if max(map(abs, memoryview(expected.raw)[len(pcm):].cast("h"))) > 1:
                raise ValueError(f"{name}: signal above the echo floor after the WAV")
        elif any(expected.raw[len(pcm):]):
            raise ValueError(f"{name}: effect was truncated")
        print(f"{name}: {len(pcm) // 2} matching samples")

    scripts = (0x11, 0x21, 0x1D, 0x20, 0x5E, 0x43, 0x68, 0x6A, 0x6B, 0x6C, 0x73, 0x74, 0x6D, 0x88, 0x72, 0x76)
    for script, (name, sequence, instruments, samples) in zip(scripts, songs, strict=True):
        blocks = bytearray(startup)
        upload(0xC500, "sequences", sequence)
        upload(0xFE00, "instruments", instruments)
        upload(0xFD00, "directories", instruments + 1)
        upload(0x7400, "samples", *samples)
        phase = name in ("prologue", "verdane", "allied", "victory")
        if phase:
            upload(0xFFF8, "chunks", 0x340)
        upload(0x2380, "chunks", 0xD4)
        upload(0xFEE4, "instruments", 0x32B)
        upload(0xFD98, "directories", 0x32C)
        upload(0x4BA7, "samples", 0x32D)
        blocks.extend(bytes(4))
        check(name, 203 if phase or name.startswith("town-") else 201 if script == 0x72 else 200, script != 0x72, script)
        if name == "world-map":
            check("narration-text", 2, False)
        if name == "prologue":
            for effect, command in effects.items():
                check(effect, command, command == 0x1B or 0x1001 <= command <= 0x1005)

    # Script 4, whose song ends. Its list omits what the others end with.
    blocks = bytearray(startup)
    upload(0xC500, "sequences", 0x8D)
    upload(0xFE00, "instruments", 0x196)
    upload(0xFD00, "directories", 0x197)
    upload(0x7400, "samples", 0x108, 0xDC)
    blocks.extend(bytes(4))
    check("jugdral-history", 0xC8, False, 4)

    # Scripts 1 to 3, which have the sequences at $C500 and $BC00. The driver starts these songs by itself when chunk 337 or 33A reaches $FFF8:
    # that is the number of the song, and its address is at $FF7E and twice that number. The command $C5 starts the fifth one.
    title = [0x12D, 0xDC, 0xE3, 0x12E, 0x12F, 0xDA, 0xDB]
    for script, name, sequence, address, instruments, samples, first in (
        (1, "title-intro", 0x94, 0xC500, 0x1AC, [0xDC, 0x12B, 0x108, 0x11A, 0x103, 0x12C], None),
        (2, "title-intro-end", 0x95, 0xBC00, 0x1AE, title, 0x33B),
        (3, "title", 0x95, 0xBC00, 0x1AE, title, 0x33C),
    ):
        blocks = bytearray(startup)
        upload(address, "sequences", sequence)
        upload(0xFE00, "instruments", instruments)
        upload(0xFD00, "directories", instruments + 1)
        upload(0x5000, "samples", *samples)
        if first:
            upload(0x2380, "chunks", 0xD6)
            upload(0xFEE4, "instruments", 0x32E)
            upload(0xFD98, "directories", 0x32F)
            upload(0x4BA7, "samples", 0x330)
            upload(0xFF88, "chunks", first)
        blocks.extend(bytes(4))
        check(name, 0xC5, first is not None, script)
        if script == 2:
            check("title-weapons", 0x10005, False)
            check("title-name", 0x10013, False)


if __name__ == "__main__":
    reference = None
    if "--mesen" in sys.argv:
        from mesen import emulator
        with tempfile.TemporaryDirectory() as folder:
            emulator.run("capture_audio.lua", Path(folder), emulator.find_japanese_rom())
            rows = (Path(folder) / "audio.txt").read_text().splitlines()
            reference = {int(row[:2], 16): bytes.fromhex(row[3:]) for row in rows}
    compare(Path(sys.argv[1]), Path("extracted/audio"), reference)
