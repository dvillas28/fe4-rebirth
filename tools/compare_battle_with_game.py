"""Replay the first two prologue turns, comparing each player order with Mesen."""

import argparse
import subprocess
import sys
import tempfile
from pathlib import Path

import heavy
from mesen import emulator
from mesen.state import first_difference, read_state

ROOT = emulator.ROOT
ORDERS = ("end", "end")


def replay(folder, original):
    # Only the initial random state crosses from the original into the simulation.
    fields = ["position", *(f"rng-{i}" for i in range(55))]
    seed = folder / "seed.txt"
    seed.write_text(" ".join(str(original[0, "game", field]) for field in fields))
    output = folder / "core.txt"
    with heavy.turn("Core battle replay"):
        subprocess.run([
            "dotnet", "run", "--project", ROOT / "tools/BattleReplay", "--",
            ROOT / "extracted", seed, output, *ORDERS,
        ], check=True, cwd=ROOT, close_fds=False)
    return read_state(output.read_text().splitlines())


def check_diagnostic(original, actual):
    key = next(key for key in actual if key[0] == len(ORDERS) and key[2] == "hp")
    step, unit, field = key
    changed = actual.copy()
    changed[key] -= 1
    message = first_difference(original, changed)
    expected = f"Order {step}, unit {unit}, field {field}: expected {original[key]}, got {changed[key]}"
    if message != expected:
        sys.exit(f"Changing HP should report {expected!r}, got {message!r}. Check first_difference.")
    print(f"Deliberate change detected: {message}")


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("rom", type=Path, nargs="?")
    parser.add_argument("--check-diagnostic", action="store_true",
                        help="also change one HP value in a copy of the replay and verify the diagnostic")
    args = parser.parse_args()
    if not (ROOT / "extracted/chapters/prologue.json").is_file():
        sys.exit("Missing prologue data. Run the extractor as described in README.md.")
    with tempfile.TemporaryDirectory(prefix="fe4-battle-") as directory:
        folder = Path(directory)
        (folder / "orders.txt").write_text("\n".join(ORDERS) + "\n")
        emulator.run("capture_battle.lua", folder, emulator.find_japanese_rom(args.rom), seconds=420)
        original = read_state((folder / "original.txt").read_text().splitlines())
        actual = replay(folder, original)
        if difference := first_difference(original, actual):
            sys.exit(difference)
        if args.check_diagnostic:
            check_diagnostic(original, actual)
        for step in range(len(ORDERS) + 1):
            print(f"Order {step}: turn {original[step, 'game', 'turn']}, "
                  f"{sum(key[0] == step for key in original)} matching values.")


if __name__ == "__main__":
    main()
