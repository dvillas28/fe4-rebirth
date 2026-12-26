#!/usr/bin/env bash
# Runs every check a change must pass. Needs both ROMs in the repository's root.
set -euo pipefail
cd "$(dirname "$0")/.."

# Two at once can fill the memory, so it waits for its turn.
[[ -n ${FE4_HEAVY_TURN:-} ]] || exec tools/heavy.py tools/check.sh

fail() {
  echo "FAILED: $1" >&2
  exit 1
}

echo "== Format"
dotnet format FE4.slnx --verify-no-changes || fail "run 'dotnet format FE4.slnx'."

echo "== Build"
dotnet build FE4.slnx

echo "== Tests"
python3 tools/test_state.py
results=$(dotnet test 2>&1) || { echo "$results"; fail "tests."; }
echo "$results" | tail -n 6
grep -qE '^ +skipped: 0$' <<<"$results" \
  || fail "some tests were skipped. Put or link both ROMs in the repository's root."

echo "== Game"
[[ -f extracted/maps/prologue/map.json ]] || fail "no extracted data. Run the extractor, as the README says."
[[ -f extracted/skills.json ]] || fail "no extracted descriptions of the skills. Run the extractor again, as the README says."
[[ -f extracted/map-sprites/map-sprites.json ]] || fail "no extracted map sprites. Run the extractor again, as the README says."
[[ -f extracted/chapters/prologue.json ]] || fail "no extracted chapter. Run the extractor again, as the README says."
[[ -f extracted/chapters/prologue-plans.json ]] || fail "no extracted plans of the armies. Run the extractor again, as the README says."
[[ -f extracted/chapters/prologue-events.json ]] || fail "no extracted events. Run the extractor again, as the README says."
[[ -f extracted/chapters/prologue-dialogue.json ]] || fail "no extracted conversations. Run the extractor again, as the README says."
[[ -f extracted/backdrops/backdrops.json ]] || fail "no extracted backdrops. Run the extractor again, as the README says."
[[ -f extracted/castle-seats.json ]] || fail "no extracted seats of the castle. Run the extractor again, as the README says."

# Godot exits with 0 even when a script fails, so its output decides.
run_game() {
  local output
  output=$(timeout 240 godot --headless --path game "$@" 2>&1) || { echo "$output"; fail "the game did not run."; }
  echo "$output"
  ! grep -qE '^(SCRIPT )?ERROR:' <<<"$output" || fail "the game reported errors."
  ! grep -qE 'leaked at exit|still in use at exit' <<<"$output" \
    || fail "the game closed without freeing everything. Run it with --verbose to see what is left."
}

run_game --import
run_game --quit-after 5
# It plays for many turns, so it does not wait for the clock.
run_game --fixed-fps 60 res://Tests/InputCheck.tscn

echo "All checks passed."
