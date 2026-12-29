#!/usr/bin/env python3
"""Checks the game with Godot. Build it before with 'dotnet build'.

    tools/check_game.py                    # imports and opens the game, and runs every part of its checks
    tools/check_game.py <part> [part ...]  # imports it, and runs only those parts of game/Tests/CheckParts.cs
    tools/check_game.py --list             # which parts there are

Each part runs in a game of its own, with its own limit of time and its own folder of settings and saves.
"""

from concurrent.futures import ThreadPoolExecutor
import os
import re
import subprocess
import sys
import tempfile
import time

from heavy import ROOT, turn

CHECKS = ("--fixed-fps", "60", "res://Tests/InputCheck.tscn", "--")
# The longest part takes about 25 s. If one gets close to the limit, divide it in CheckParts.cs instead of raising this.
LIMIT = 120
# Each game takes about 0.5 GB, and a turn of heavy.py counts on 1 GB.
AT_ONCE = 2


class CheckError(Exception):
    pass


def play(*arguments, limit=LIMIT, keeps_folder=False):
    """Runs Godot and returns what it says. It exits with 0 even when a script fails, so its output decides."""
    with tempfile.TemporaryDirectory(prefix="fe4-check-") as folder:
        environment = dict(os.environ) if keeps_folder else {**os.environ, "XDG_DATA_HOME": folder}
        try:
            # What runs in a turn keeps it with the files it was given.
            result = subprocess.run(
                ["godot", "--headless", "--path", str(ROOT / "game"), *arguments], env=environment, close_fds=False,
                stdout=subprocess.PIPE, stderr=subprocess.STDOUT, timeout=limit, encoding="utf-8", errors="replace")
        except subprocess.TimeoutExpired as error:
            raise CheckError(f"{(error.stdout or b'').decode(errors='replace')}It did not end in {limit} s.") from None
        except OSError as error:
            raise CheckError(f"Godot could not run: {error.strerror}. Install it as docs/guide/development.md says.") from None
    output = result.stdout
    if result.returncode != 0:
        raise CheckError(f"{output}The game ended with code {result.returncode}.")
    if re.search(r"^(SCRIPT )?ERROR:", output, re.MULTILINE):
        raise CheckError(f"{output}The game reported errors.")
    if re.search(r"leaked at exit|still in use at exit", output):
        raise CheckError(f"{output}The game closed without freeing everything. Run it with --verbose to see what is left.")
    return output


def part_names():
    output = play(*CHECKS, "--list")
    listed = re.search(r"^Parts: (\S.*)$", output, re.MULTILINE)
    if not listed:
        raise CheckError(f"{output}The game did not say which parts there are.")
    return listed[1].split()


def run_part(name):
    """Runs a part. Returns what it says, how many checks it made and how long it took."""
    start = time.monotonic()
    output = play(*CHECKS, name)
    end = re.findall(rf"^{re.escape(name)}: (\d+) input checks, 0 failures\.$", output, re.MULTILINE)
    if len(end) != 1:
        raise CheckError(f"{output}The part {name} did not get to its end.")
    if int(end[0]) == 0:
        raise CheckError(f"{output}The part {name} checked nothing.")
    return output, int(end[0]), time.monotonic() - start


def run_parts(names):
    """Runs all of them even if one fails, and then says which did."""
    failed = []
    total = 0
    times = []
    with ThreadPoolExecutor(AT_ONCE) as pool:
        for name, part in [(name, pool.submit(run_part, name)) for name in names]:
            print(f"== Game: {name}", flush=True)
            try:
                output, checks, seconds = part.result()
            except KeyboardInterrupt:
                # Those that did not start would still run before the program ends.
                pool.shutdown(wait=False, cancel_futures=True)
                raise
            except CheckError as error:
                print(error, flush=True)
                failed.append(name)
                continue
            print(output, end="", flush=True)
            total += checks
            times.append((name, checks, seconds))
    print("== Game: summary")
    for name, checks, seconds in times:
        print(f"{name:<14}{checks:>6} checks{seconds:>6.0f} s of {LIMIT}")
    if failed:
        raise CheckError(f"Failed: {', '.join(failed)}. To run only that: tools/check_game.py {' '.join(failed)}")
    print(f"{total} input checks in {len(times)} parts, 0 failures.")


def main():
    names = sys.argv[1:]
    if names in (["-h"], ["--help"]):
        sys.exit(__doc__)
    try:
        with turn("tools/check_game.py"):
            # It prepares the project, so it uses the folders of the editor. Without it, a new worktree has no pictures.
            print(play("--import", limit=240, keeps_folder=True), end="", file=sys.stderr, flush=True)
            if not names:
                print(play("--quit-after", "5"), end="", flush=True)
            parts = part_names()
            if names == ["--list"]:
                print("\n".join(parts))
                return
            if unknown := [name for name in names if name not in parts]:
                raise CheckError(f"There is no part {', '.join(unknown)}. There are: {', '.join(parts)}.")
            run_parts(list(dict.fromkeys(names)) or parts)
    except CheckError as error:
        sys.exit(f"FAILED: {error}")


if __name__ == "__main__":
    main()
