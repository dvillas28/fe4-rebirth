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
python3 tools/test_check_game.py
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
[[ -f extracted/windows/windows.json && -f extracted/icons/icons.json ]] || fail "no extracted windows and icons. Run the extractor again, as the README says."
[[ -f extracted/letters/letters.json ]] || fail "no extracted letters. Run the extractor again, as the README says."
[[ -f extracted/screens/screens.json ]] || fail "no extracted full screens. Run the extractor again, as the README says."
[[ -f extracted/title/title.json ]] || fail "no extracted title screen. Run the extractor again, as the README says."
[[ -f extracted/opening/opening.json ]] || fail "no extracted history and card of the chapter. Run the extractor again, as the README says."
[[ -f extracted/chapters/prologue-narration.json && -f extracted/world-map/world-map.json && -d extracted/world-map/portraits ]] || fail "no extracted narration of the prologue, or its map. Run the extractor again, as the README says."
[[ -f extracted/audio/world-map.wav && -f extracted/audio/narration-text.wav ]] || fail "no extracted song or sound of the narration. Run the extractor again, as the README says."
[[ -d extracted/unit-portraits ]] || fail "no extracted portraits of the units. Run the extractor again, as the README says."
[[ -f extracted/castle-seats.json ]] || fail "no extracted seats of the castle. Run the extractor again, as the README says."

tools/check_game.py || fail "the game."

echo "All checks passed."
