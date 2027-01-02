---
name: extract-rom-data
description: Extract a new kind of data from the FE4 ROM and prove it is correct. Use when adding or changing anything in src/Fe4.Extractor, or when a ticket needs a table, graphic, text or script from the ROM.
---

# Extract ROM data

A wrong offset still yields plausible numbers, so extraction is done only when an independent comparison agrees.

## 1. Find the format

Clone the disassembly outside this repository, at the commit the comparisons were written for:

```sh
git clone https://github.com/oliverwstein/FireEmblem4Disassembly <folder>
git -C <folder> checkout 2bf7b75
```

- `build.asm`: the address of every table, as a comment (`; 83/8FC5` is `$838FC5`).
- `include/*.h`: the layout of each record and the meaning of each value.
- `docs/guide/` and `docs/reference/`: how the original uses the data.
- `data/`, `gfx/`, `events/`: the values, to compare against.

It has no licence. Learn the format from it and write your own code, names and comments.

## 2. Know the ROM

- Addresses are for the Japanese 1.0 ROM. `SupportedRoms` rejects any other.
- `Rom` reads by SNES address: `$C00000`-`$FFFFFF`, or the mirrors at `$8000` and up in banks `$80`-`$BF`. The English ROM's data past 4 MB is at `$400000` and up, both as an address and as an offset in the file.
- Values are little-endian.
- `Decompressor` unpacks compressed streams, `TileGraphics` reads 8x8 graphics and palettes, and `PngWriter` saves pictures.
- `OffsetTable` reads lists of offsets counted from the start of the list. Check where a new table counts from before using it.
- Characters are numbered from 1; classes and items from 0. `$FF` usually means none.
- Player units store player item IDs, which must be resolved to items. Enemies store item IDs directly.
- Japanese names are Shift-JIS. English names use the encoding in `Names.cs`; the names and descriptions in menus are pictures, which `MenuLabelReader` reads.

## 3. Write it

- If existing installations need new or corrected output, increment `FormatVersion` in `src/Fe4.Extraction/DataInstallation.cs`. Test that the exported game requests the ROMs again with the previous version installed.
- Records go in `src/Fe4.Core/Data`, and each extractor in its own class.
- Name what is understood. Keep what is not as a raw number, and say so in its comment.
- Throw `RomException` on any value outside the known set.
- A nullable property must not be `required`: nulls are left out of the JSON, and loading would fail.

## 4. Prove it

`tools/compare_english_names.py` compares English names, descriptions and the history of Jugdral with the English ROM, as the disassembly has none. Keep this comparison independent of the extractor.

1. Add tests against the ROM for a few known values, and for the save and load round trip.
2. Compare **every** value with the disassembly. `tools/compare_with_disassembly.py` does it for characters, classes, items and the descriptions of skills, `tools/compare_maps_with_disassembly.py` for maps and their graphics, `tools/compare_sprites_with_disassembly.py` for map sprites and the cursor, `tools/compare_chapters_with_disassembly.py` for armies, locations and units, `tools/compare_plans_with_disassembly.py` for what the armies want to do, `tools/compare_events_with_disassembly.py` for the events and their scenes, `tools/compare_dialogue_with_disassembly.py` for dialogue scripts and portraits, `tools/compare_narration_with_disassembly.py` for the narration over the world map and its portraits, `tools/compare_world_map_with_disassembly.py` for what is drawn under it, `tools/compare_unit_portraits_with_disassembly.py` for the portraits of the sheets, `tools/compare_backdrops_with_disassembly.py` for the pictures behind conversations, `tools/compare_windows_with_disassembly.py` for the windows and icons, `tools/compare_letters_with_disassembly.py` for the letters, `tools/compare_screens_with_disassembly.py` for the full screens, `tools/compare_title_with_disassembly.py` for the title, `tools/compare_opening_with_disassembly.py` for the history of Jugdral and the card of the chapter, `tools/compare_terrain_with_disassembly.py` for terrains, `tools/compare_holy_blood_with_disassembly.py` for holy blood, `tools/compare_combat_with_disassembly.py` for the tables of combat, `tools/compare_audio_with_disassembly.py` for prologue, menu, title and history PCM (independent input files, shared SPC renderer), and `tools/compare_castle_seats_with_disassembly.py` for the seats of the castle: extend them. They must not share code with the extractor.
3. For graphics, also compare the picture with the game in an emulator. For dialogue portraits run `python3 tools/compare_portraits_with_game.py`, for the pictures behind them, `python3 tools/compare_backdrops_with_game.py`, for the narration and its portraits, `python3 tools/compare_narration_with_game.py`, for what is drawn under it and the letters, `python3 tools/compare_world_map_with_game.py`, for those of the sheets, `python3 tools/compare_unit_portraits_with_game.py`, for the windows and icons, `python3 tools/compare_windows_with_game.py`, for the full screens, `python3 tools/compare_screens_with_game.py`, for the title, `python3 tools/compare_title_with_game.py`, for the window of the terrain, `python3 tools/compare_terrain_with_game.py`, and for the history of Jugdral and the card of the chapter, `python3 tools/compare_opening_with_game.py`.
4. Run `tools/check.sh`.

Report how many values were compared and every mismatch. A mismatch is explained, never dropped from the comparison.
