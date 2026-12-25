#!/usr/bin/env python3
"""Runs a command that needs a lot of memory, one at a time in all the worktrees.

    tools/heavy.py <command> [argument ...]

While another one runs, it waits for its turn. A turn lasts until the command and all
that it started end, even if this script is killed first. With too little memory it
runs nothing.
tools/check.sh and tools/mesen/emulator.py already take their turn by themselves.
"""

import contextlib
import fcntl
import os
import signal
import subprocess
import sys
from pathlib import Path

ROOT = Path(__file__).resolve().parents[1]
# What runs inside a turn has this variable, so it does not wait for itself.
INSIDE = "FE4_HEAVY_TURN"
# tools/check.sh takes about 1 GB at its peak, and Mesen less. The rest is so that nothing else runs out.
NEEDED_MB = 2048


def lock_file():
    """A file that all the worktrees of the repository share."""
    command = ["git", "-C", ROOT, "rev-parse", "--path-format=absolute", "--git-common-dir"]
    return Path(subprocess.run(command, check=True, capture_output=True, text=True).stdout.strip()) / "fe4-heavy.lock"


def available_mb():
    """The memory that programs can still take, or None if the system does not say."""
    try:
        lines = Path("/proc/meminfo").read_text(encoding="ascii").splitlines()
    except OSError:
        return None
    return next((int(line.split()[1]) // 1024 for line in lines if line.startswith("MemAvailable:")), None)


@contextlib.contextmanager
def turn(what):
    """Waits until no other heavy command runs, and keeps the others waiting meanwhile.

    What runs inside must start with close_fds=False: the system frees the lock when every program that has it ends.
    """
    if INSIDE in os.environ:
        yield
        return
    path = lock_file()
    try:
        lock = path.open("a+", encoding="utf-8")
    except OSError as error:
        sys.exit(f"The lock {path} could not be opened: {error.strerror}. Run this where that folder can be written, as outside a sandbox.")
    with lock:
        try:
            fcntl.flock(lock, fcntl.LOCK_EX | fcntl.LOCK_NB)
        except BlockingIOError:
            lock.seek(0)
            print(
                f"Waiting for another heavy command to end: {lock.read().strip() or 'it did not say which'}.\n"
                f"If that process is gone, 'fuser -v {path}' lists what it left running.",
                file=sys.stderr,
                flush=True,
            )
            fcntl.flock(lock, fcntl.LOCK_EX)
        lock.truncate(0)
        lock.write(f"{what}, in {ROOT}, process {os.getpid()}\n")
        lock.flush()

        memory = available_mb()
        if memory is not None and memory < NEEDED_MB:
            sys.exit(f"Only {memory} MB of memory are available, and this needs {NEEDED_MB}. Close other programs and run it again.")
        os.set_inheritable(lock.fileno(), True)
        os.environ[INSIDE] = "1"
        try:
            yield
        finally:
            del os.environ[INSIDE]


def main():
    if len(sys.argv) < 2 or sys.argv[1] in ("-h", "--help"):
        sys.exit(__doc__)
    command = sys.argv[1:]
    # .NET leaves servers running to build faster the next time. They would keep the turn, and about 1 GB, for minutes.
    with turn(" ".join(command)):
        servers = {"MSBUILDDISABLENODEREUSE": "1", "UseSharedCompilation": "false"}
        try:
            process = subprocess.Popen(command, env={**os.environ, **servers}, close_fds=False)
        except OSError as error:
            sys.exit(f"{command[0]} could not run: {error.strerror}.")
        # The command decides what to do with these.
        for number in (signal.SIGINT, signal.SIGTERM, signal.SIGHUP):
            signal.signal(number, lambda received, _: received == signal.SIGINT or process.send_signal(received))
        code = process.wait()
    sys.exit(128 - code if code < 0 else code)


if __name__ == "__main__":
    main()
