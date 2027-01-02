# Comparisons

These commands check the game and the extracted data against the original. Run them from the root of the repository, after the [setup](development.md#commands). The ones that open the emulator wait until no other heavy task is running, and do not start with less than 2 GB of available memory.

```sh
# Compare what the game draws with the extracted map (opens the window for a few seconds; needs Pillow)
python3 tools/check_map_view.py

# Compare what the game draws before the map of a new game with the same frames put together from the extracted data of both ROMs (opens the window for a few minutes; needs Pillow)
python3 tools/check_opening_view.py

# Play the whole prologue in the original and in Core, and compare them after each order (needs Mesen, takes about 15 minutes)
python3 tools/compare_battle_with_game.py --check-diagnostic [Japanese ROM]

# Compare the map, the portraits of the conversations and of the sheets, the backdrops of the conversations, the narration, the windows, the full screens, the title, and the history of Jugdral and the card of the chapter with the original game (they need Mesen and Pillow)
python3 tools/compare_map_with_game.py [Japanese ROM]
python3 tools/compare_portraits_with_game.py
python3 tools/compare_unit_portraits_with_game.py
python3 tools/compare_backdrops_with_game.py
python3 tools/compare_narration_with_game.py
python3 tools/compare_world_map_with_game.py [--english]
python3 tools/compare_windows_with_game.py [--english]
python3 tools/compare_screens_with_game.py [--english]
python3 tools/compare_title_with_game.py [--english]
python3 tools/compare_opening_with_game.py [--english]
# The names, values and colors of the window of the terrain, and when the original hides it
python3 tools/compare_terrain_with_game.py [--english]

# Compare the English names (also of terrains and castles), descriptions and history of Jugdral with the labels and texts of the English ROM
python3 tools/compare_english_names.py <English ROM>

# Compare the extracted data with the disassembly (maps, sprites, portraits, backdrops, windows, screens, the title and the opening need Pillow)
python3 tools/compare_audio_with_disassembly.py <disassembly folder>
python3 tools/compare_with_disassembly.py <disassembly folder>
python3 tools/compare_maps_with_disassembly.py <disassembly folder>
python3 tools/compare_sprites_with_disassembly.py <disassembly folder>
python3 tools/compare_chapters_with_disassembly.py <disassembly folder>
python3 tools/compare_plans_with_disassembly.py <disassembly folder>
python3 tools/compare_events_with_disassembly.py <disassembly folder>
# Dialogue, narration and their portraits need Pillow, and fe4_english.smc in the root
python3 tools/compare_dialogue_with_disassembly.py <disassembly folder>
python3 tools/compare_narration_with_disassembly.py <disassembly folder>
# So does the map under the narration
python3 tools/compare_world_map_with_disassembly.py <disassembly folder>
python3 tools/compare_unit_portraits_with_disassembly.py <disassembly folder>
python3 tools/compare_backdrops_with_disassembly.py <disassembly folder>
python3 tools/compare_windows_with_disassembly.py <disassembly folder>
# The letters also need fe4_english.smc in the root
python3 tools/compare_letters_with_disassembly.py <disassembly folder>
python3 tools/compare_screens_with_disassembly.py <disassembly folder>
python3 tools/compare_title_with_disassembly.py <disassembly folder>
python3 tools/compare_opening_with_disassembly.py <disassembly folder>
python3 tools/compare_terrain_with_disassembly.py <disassembly folder>
python3 tools/compare_holy_blood_with_disassembly.py <disassembly folder>
python3 tools/compare_combat_with_disassembly.py <disassembly folder>
python3 tools/compare_castle_seats_with_disassembly.py <disassembly folder>
```

## Compare with the original game

Some comparisons open the Japanese ROM in the Mesen 2.1.1 emulator, without a window. They have only been tested on Linux x86-64.

1. Download `Mesen_2.1.1_Linux_x64.zip` from [its page](https://github.com/SourMesen/Mesen2/releases/tag/2.1.1) and extract it.
2. Say where it is with `export MESEN=/path/to/Mesen`, or leave it in the `PATH`.

The ROM is taken from the root of the repository unless you give another one. Mesen uses a temporary configuration folder, so it does not change yours. The captures are temporary too.

The comparison of the battle plays the whole prologue, from a new game to the capture of Evans, with the same orders on both sides. It takes about 15 minutes, almost all of it in Mesen, which goes through the menus with the pad and never writes to the memory of the game. It compares the beginning and the state after each order. After *End turn*, that is when the player has the control again, once the other armies and the events are done, so an enemy phase counts as one step.

Core only receives the initial table of random numbers and its index. Both sides record the turn, the army, whether the battle is won, the owner of each castle, all the random numbers and, for each unit, its position or the castle it is in, army, HP, experience, equipped weapon, and items with their uses in order. The player's units and the characters with their own stats also have level, stats and gold. A unit that only one side has is a difference, so losses and arrivals are compared too. For units whose data is fixed in the ROM, the record uses two constants, because they have no experience and their items do not wear out: the 0 for experience and the −1 for uses count as compared values, although they are not read from memory. Each unit is identified by its character and the first tile where it was seen, to tell repeated enemies apart.

The last record is taken when the original ends the chapter, after its last scene. That scene sends the player's units home. Core reports it only as something to show, and the comparison takes the castle from there.

The first difference ends the command with an error. If everything matches, `--check-diagnostic` changes an HP left by an attack in a copy of the last record of Core and checks the message. The records are deleted at the end.

The route is in `ORDERS`, in `tools/compare_battle_with_game.py`. Except for `end` and `store`, each order has an action, the tile of the unit, its destination and, if it needs them, the place of the item in the inventory (from 0) and the tile of the target. After an attack or a staff, `wait` ends the action, with a second move if the unit has one; a last `1` says that *Wait* is the second row of the menu. `store` has the number of the character and the place of the item. The route includes moving, attacking with several weapons, attacking a castle from its gate, healing with a staff, visiting a village, entering the home castle, leaving an item in the depot, talking, taking castles and ending the turn. It does not include guarding or visiting a castle, buying, selling, repairing, taking something from the depot or giving gold. Only the values listed above are compared. Among others, these are left out: what the depot holds, the wins of each unit or weapon, ailments, the movement left, who has already acted, the villages already visited and the gold left in them, the events that already happened and the map tiles that change. The payment for the castles at the end is 0 in this route, because Evans took Jungby back.

With `--equip` it plays a short route instead, `EQUIP_ORDERS`, which changes weapons without attacking. `equip` moves the unit, equips the weapon in that place of the inventory and undoes the move, so the record shows that the weapon stays. `guard` does it in the menu that opens before guarding the castle, and `sortie` takes out who guards it. This route does not reach the end of the chapter.

To add another kind of order, check it in `tools/mesen/orders.py`, translate it to buttons and recognize when it ends in `tools/mesen/capture_battle.lua`, and build the matching order in `tools/BattleReplay/Program.cs`.

The comparison of the windows opens them without letters or sprites, builds the same ones with the extracted pictures, colors and shades, and compares every pixel. It changes three values in the memory of the game: the experience of the unit, so that it goes up a level, the uses of its weapon, so that it breaks, and the option that shows a fight on the map. With `--part` it opens only some of them, and with `--keep` it leaves the captures in a folder, which must be outside the repository.

The comparison of the full screens works the same way, with the same two options. It opens the sheet, the lists of the map menu, the castle, the town with its four shops, the class change, saving and the end of the game, puts together their layers and shades, and compares the whole screen. In the parts that end in `-marks` it shows the sprites and compares the ornaments. It changes three things in the memory of the game: so that Sigurd can still act after he goes into the castle, to show the cursor that chooses who gets something there, and to open the end of the game. With `--english` it leaves out what the translation draws again, and the parts with ornaments, because the translation moves some of them.

The comparison of the portraits of the sheets opens those of ten units of the first turn. For the rest of the units of the prologue, which are far or come later, it changes in the memory of the game whose portrait the sheet of Sigurd loads.

The comparison of the title records it frame by frame, in the two ways in which it opens and while it goes away, and puts together each frame with the extracted parts and times. Before the background covers the screen, it only compares what is over the last scene of the intro. The part `music` keeps the title open for two minutes, by setting its counter of frames back, to measure when the song repeats. It has `--part` and `--keep` too, and `--english` for the letters of the translation.

The comparison of the opening starts a new game twice. In the part `history`, it presses Start before the paper moves and then every other button, one by one, which must not change anything. It checks how long each step takes and compares one of each seven frames, and all of the first and the last ones. In the part `card`, Start skips what comes before, and every button is pressed while the card of the chapter shows, one by one and several at once, because it must not notice: it compares all of its frames. The original adds the wave of the texture of the card to what its memory had, so the comparison reads it from there and says in which lines it is not what the ROM says. It has `--part`, `--keep` and `--english` too.

The comparison of the map of the continent plays the whole narration before the prologue, puts together each frame with the extracted parts and times, and compares it, which takes about three minutes. While the letters come, it only checks that they have their colors. Once the text waits, it puts together its two lines with the extracted letters and compares every pixel of them. With `--keep` it leaves the capture in a folder, and uses it again if it is already there. `--english` does it with the map and the texts of the translation. `compare_world_map_with_disassembly.py` also checks that there are no other pictures, so if `extracted/world-map` still has `letters.png` and `letters-english.png` from an old extraction, delete them first.

For another comparison, add a Lua script in `tools/mesen/` and run it with `run`, from `tools/mesen/emulator.py`. `start_game.lua` already starts a game and reaches the first turn of the prologue; it also explains what the script can use. With `starts_game=False` the script runs from the start of the original, without it.
