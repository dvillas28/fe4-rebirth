"""Replay prologue orders, comparing each player decision with Mesen."""

import argparse
import subprocess
import sys
import tempfile
from pathlib import Path

from mesen import emulator
from mesen.orders import validate_orders
from mesen.state import first_difference, read_state

ROOT = emulator.ROOT
ORDERS = (
    "wait 61 12 61 13",
    "attack 60 13 51 13 0 51 14",
    "wait 51 13 51 13",
    "end",
    "end",
    "heal 61 14 52 13 1 51 13",
    "wait 52 13 52 13 1",
    "attack 51 13 52 16 0 52 17",
    "wait 52 16 52 16",
    "end",
    "attack 52 16 50 19 0 49 19",
    "wait 50 19 50 19",
)


def replay(folder, original):
    # Only the initial random state crosses from the original into the simulation.
    fields = ["position", *(f"rng-{i}" for i in range(55))]
    seed = folder / "seed.txt"
    seed.write_text(" ".join(str(original[0, "game", field]) for field in fields))
    output = folder / "core.txt"
    subprocess.run([
        sys.executable, ROOT / "tools/heavy.py",
        "dotnet", "run", "--project", ROOT / "tools/BattleReplay", "--",
        ROOT / "extracted", seed, output, folder / "orders.txt",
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
    validate_orders(ORDERS)
    if not (ROOT / "extracted/chapters/prologue.json").is_file():
        sys.exit("Missing prologue data. Run the extractor as described in README.md.")
    with tempfile.TemporaryDirectory(prefix="fe4-battle-") as directory:
        folder = Path(directory)
        (folder / "orders.txt").write_text("\n".join(ORDERS) + "\n")
        emulator.run("capture_battle.lua", folder, emulator.find_japanese_rom(args.rom), seconds=1200)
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
