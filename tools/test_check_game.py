#!/usr/bin/env python3
"""Checks that check_game.py refuses a part that fails, does not run, is cut short or checks nothing. A script takes the place of Godot."""
import contextlib
import io
import os
from pathlib import Path
import sys
import tempfile
import time
import unittest
from unittest import mock

import check_game

# It says where its data goes, so that the tests can see that no two parts share it.
GODOT = """#!{python}
import os, sys, time
name = sys.argv[-1]
if name == "--list":
    print({parts!r})
    sys.exit()
with open({log!r}, "a") as log:
    log.write(name + " " + os.environ.get("XDG_DATA_HOME", "unchanged") + "\\n")
end = f"{{name}}: 7 input checks, 0 failures."
if name == "bad":
    {bad}
print(end)
"""


class CheckGameTests(unittest.TestCase):
    def check(self, bad="pass", arguments=("good", "bad", "other"), parts="Parts: good bad other"):
        """Runs check_game.py. Returns its error, or None, what it printed, and the parts that ran with their folders."""
        with tempfile.TemporaryDirectory() as folder:
            log = Path(folder, "log")
            log.touch()
            godot = Path(folder, "godot")
            godot.write_text(GODOT.format(python=sys.executable, parts=parts, log=str(log), bad=bad), encoding="utf-8")
            godot.chmod(0o755)
            printed = io.StringIO()
            error = None
            path = f"{folder}{os.pathsep}{os.environ['PATH']}"
            # Within a turn, because nothing here is heavy.
            with mock.patch.dict(os.environ, {"PATH": path, "FE4_HEAVY_TURN": "1"}), mock.patch.object(
                    sys, "argv", ["check_game.py", *arguments]), contextlib.redirect_stdout(printed), contextlib.redirect_stderr(io.StringIO()):
                try:
                    check_game.main()
                except SystemExit as stop:
                    error = str(stop.code)
            return error, printed.getvalue(), [line.split(" ") for line in log.read_text(encoding="utf-8").splitlines()]

    def assert_refused(self, bad, reason):
        error, printed, ran = self.check(bad)
        self.assertEqual(error, "FAILED: Failed: bad. To run only that: tools/check_game.py bad")
        self.assertIn(reason, printed)
        # One that fails does not keep the others from running.
        self.assertEqual(sorted(name for name, _ in ran), ["--import", "bad", "good", "other"])

    def test_every_part_runs_apart(self):
        error, printed, ran = self.check()
        self.assertIsNone(error)
        self.assertIn("21 input checks in 3 parts, 0 failures.", printed)
        self.assertEqual(sorted(name for name, _ in ran), ["--import", "bad", "good", "other"])
        self.assertEqual(len({folder for _, folder in ran}), 4)

    def test_without_names_it_runs_all_those_of_the_game(self):
        error, _, ran = self.check(arguments=())
        self.assertIsNone(error)
        self.assertTrue({"good", "bad", "other"} <= {name for name, _ in ran})

    def test_only_the_named_part(self):
        error, printed, ran = self.check(arguments=("good",))
        self.assertIsNone(error)
        self.assertIn("7 input checks in 1 parts", printed)
        self.assertEqual([name for name, _ in ran], ["--import", "good"])

    def test_a_failure_says_which(self):
        self.assert_refused("print('FAILED: MapChecks.cs:3: x == y'); print('bad: 7 input checks, 1 failures.'); sys.exit(1)", "MapChecks.cs:3")

    def test_failures_with_exit_code_0(self):
        self.assert_refused("end = 'bad: 7 input checks, 1 failures.'", "did not get to its end")

    def test_cut_short(self):
        self.assert_refused("print('Halfway.'); sys.exit(0)", "did not get to its end")

    def test_another_part_runs_instead(self):
        self.assert_refused("end = 'good: 7 input checks, 0 failures.'", "did not get to its end")

    def test_checks_nothing(self):
        self.assert_refused("end = 'bad: 0 input checks, 0 failures.'", "checked nothing")

    def test_too_long(self):
        with mock.patch.object(check_game.play, "__kwdefaults__", {**check_game.play.__kwdefaults__, "limit": 1}):
            self.assert_refused("print('Halfway.', flush=True); time.sleep(20)", "Halfway.\nIt did not end in 1 s.")

    def test_errors_and_leaks(self):
        self.assert_refused("print('SCRIPT ERROR: it broke')", "reported errors")
        self.assert_refused("print('ERROR: it broke')", "reported errors")
        self.assert_refused("print('WARNING: 2 RIDs leaked at exit')", "without freeing everything")

    def test_no_parts(self):
        for parts in ("", "Parts: ", "ready"):
            with self.subTest(parts=parts):
                self.assertIn("did not say which parts", self.check(arguments=(), parts=parts)[0])

    def test_unknown_part(self):
        error, _, ran = self.check(arguments=("good", "mpa"))
        self.assertIn("There is no part mpa. There are: good, bad, other.", error)
        self.assertEqual([name for name, _ in ran], ["--import"])

    def test_interrupting_it_starts_no_other_part(self):
        started = []

        def run_part(name):
            started.append(name)
            time.sleep(0.2)
            raise KeyboardInterrupt

        with mock.patch.object(check_game, "run_part", run_part), contextlib.redirect_stdout(io.StringIO()):
            with self.assertRaises(KeyboardInterrupt):
                check_game.run_parts([str(number) for number in range(20)])
        self.assertLess(len(started), 10)


if __name__ == "__main__":
    unittest.main()
