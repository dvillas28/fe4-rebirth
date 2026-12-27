"""Replay the whole prologue, or a short route that changes weapons, comparing each player decision with Mesen."""

import argparse
import subprocess
import sys
import tempfile
from pathlib import Path

from mesen import emulator
from mesen.orders import validate_orders
from mesen.state import first_difference, read_state, verify_answer, verify_checkpoints, verify_victory

ROOT = emulator.ROOT
ORDERS = (
    "enter 59 12 60 12",
    "wait 61 12 61 13",
    "attack 60 13 51 13 0 51 14",
    "wait 51 13 51 13",
    "end",
    "store 2 0",
    "end",
    "heal 61 14 52 13 1 51 13",
    "wait 52 13 52 13 1",
    "attack 51 13 52 16 0 52 17",
    "wait 52 16 52 16",
    "end",
    "attack 52 16 49 8 0 49 7",
    "wait 49 8 49 8",
    "end",
    "visit 49 8 49 7",
    "end",
    "wait 49 7 46 15",
    "end",
    "attack 46 15 38 19 0 37 19",
    "wait 38 19 38 19",
    "end",
    "attack 38 19 35 25 0 34 25",
    "wait 35 25 35 25",
    "end",
    "assault 35 25 33 25 0 33 23",
    "wait 33 25 33 25",
    "end",
    "seize 33 25 33 25",
    "end",
    "wait 33 25 28 19",
    "end",
    "talk 28 19 26 9 26 8",
    "end",
    "wait 26 9 32 3",
    "end",
    "wait 32 3 35 3",
    "end",
    "attack 35 3 26 4 0 26 5",
    "wait 26 4 26 5",
    "end",
    "attack 26 5 24 6 0 25 6",
    "wait 24 6 23 9",
    "end",
    "wait 23 9 15 11",
    "end",
    "attack 15 11 14 16 0 14 15",
    "wait 14 16 16 17",
    "end",
    "attack 16 17 14 15 2 15 15",
    "wait 14 15 13 15",
    "end",
    "assault 13 15 5 15 2 5 13",
    "wait 5 15 5 15",
    "end",
    "seize 5 15 5 15",
)
# Each "equip" undoes the move afterwards. Sigurd is the only one who starts with two weapons. The first turn ends with him next
# to the enemies and the lance equipped, though he attacked with the sword.
EQUIP_ORDERS = (
    "equip 60 13 57 13 1",
    "attack 60 13 51 13 0 51 14",
    "equip 51 13 52 13 1",
    "wait 51 13 52 13",
    "end",
    "equip 52 13 60 12 0",
    "sortie 60 10 60 14",
    "guard 52 13 60 12 1",
    "end",
    "equip 60 10 60 10 0",
    "end",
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


def check_diagnostic(original, actual, orders):
    # An HP that the first attack changed, not one that was already there.
    step = next(i for i, order in enumerate(orders, 1) if order.startswith("attack"))
    key = next(key for key in actual if key[0] == step and key[2] == "hp"
               and actual[key] != actual.get((step - 1, *key[1:])))
    _, unit, field = key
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
                        help="also change an HP left by an attack in a copy of the replay and verify the diagnostic")
    parser.add_argument("--equip", action="store_true", help="play the short route that changes weapons instead")
    args = parser.parse_args()
    orders = EQUIP_ORDERS if args.equip else ORDERS
    validate_orders(orders)
    if not (ROOT / "extracted/chapters/prologue.json").is_file():
        sys.exit("Missing prologue data. Run the extractor as described in README.md.")
    with tempfile.TemporaryDirectory(prefix="fe4-battle-") as directory:
        folder = Path(directory)
        (folder / "orders.txt").write_text("\n".join(orders) + "\n")
        emulator.run("capture_battle.lua", folder, emulator.find_japanese_rom(args.rom), seconds=3600)
        original = read_state((folder / "original.txt").read_text().splitlines())
        actual = replay(folder, original)
        if difference := first_difference(original, actual):
            sys.exit(difference)
        changes = verify_checkpoints(original, orders)
        if args.equip:
            verify_answer(original, orders)
        else:
            verify_victory(original, len(orders))
        if not changes and not args.equip:
            sys.exit("No random table regeneration observed. Extend the route.")
        print(f"{len(actual)} matching values, {changes} checkpoints with a changed random table.")
        if args.check_diagnostic:
            check_diagnostic(original, actual, orders)
        for step in range(len(orders) + 1):
            print(f"Order {step}: turn {original[step, 'game', 'turn']}, "
                  f"{sum(key[0] == step for key in original)} matching values.")


if __name__ == "__main__":
    main()
