<p align="center">
  <img src="docs/assets/fe4-rebirth.png" alt="FE4 Rebirth in gold over a blue banner with a sword" width="200" height="200">
</p>

# FE4 Rebirth

A remake of *Fire Emblem: Genealogy of the Holy War* (SNES, 1996) in Godot with C#.
It is a fan project, not affiliated with Nintendo or Intelligent Systems.

For now you can play the prologue until you win it: move your units, attack, heal with staves, change weapons, visit villages, seize castles, enter, leave and defend your own, use the services of the town, give gold, talk, and see the sheet of each unit. Enemies act and reinforcements arrive as in the original. Conversations and events are shown in English or Japanese, and you can skip them. There are four slots for saved games, and the title screen lets you continue or delete them. When you win, the game tells you where to send feedback.

## How to play

### What you need

- A 64-bit (x86-64) computer with Linux or Windows, and about 400 MB of free space. You do not need to install Godot or .NET.
- Your own copy of the Japanese 1.0 ROM. It is required: the data, the graphics and the music come from it.
- Optional: the ROM with the Project Naga translation, to see the text of the original game in English.

This project does not include ROMs or say where to find them. When it extracts the data, the game checks that yours are these ones, by their SHA-1 without the 512-byte header, if they have it:

| ROM | Used for | SHA-1 |
| --- | --- | --- |
| Japanese 1.0 | Data, graphics and audio | `90f0bdeaf0151899f96281258fcb30899fbd0d44` |
| English (Project Naga) | English text | `2b6eb74646a527ba293b0e004db3e0134a28dc6c` |

### Download

All versions are in [Releases](https://github.com/dvillas28/fe4-rebirth/releases). The ones you can play without building the game come with two files; `v0.1.0` does not have them.

- **Linux:** download `FE4-linux-x86_64.zip`, extract all of it into a new folder and run `./FE4.x86_64`.
- **Windows:** download `FE4-windows-x86_64.zip`, extract all of it into a new folder and open `FE4.exe`. The program is not signed, so Windows may show a warning before it opens. It includes a part of Microsoft .NET with [its own license](licenses/dotnet-library-license.txt), which you accept by using it; see [the notice](licenses/dotnet-windows.txt).

If the version you want does not have those files, you can [build the game](#development).

### Load your ROMs

The first time, the game asks for the files (`.smc`, `.sfc`, or a `.zip` with only one of them inside):

1. In *Japanese 1.0*, choose the Japanese ROM.
2. In *Project Naga*, choose the English ROM, if you have it.
3. Press *Extract data* and wait for the title screen.

The data stays on your computer, and your ROMs are not modified. If a new version of the game needs other data, it asks for the ROMs again.

To add Project Naga later, or if *New game* or *Continue* say that a file is missing, extract the data again. You will not lose your saved games:

1. Close the game and open the [user folder](#saved-games).
2. Rename `data` to a name that is not in use, such as `data-backup`. Leave `saves` and `settings.cfg` where they are.
3. Open the game, choose the ROMs and press *Extract data*. Keep the backup until you see that you can play.

### Problems and feedback

Tell us in the [issues](https://github.com/dvillas28/fe4-rebirth/issues), in English or Spanish. When you create one, a form asks for the version, your system and the steps. The version is on the title screen; if you cannot get there, use the one of the release you downloaded. Do not attach ROMs, extracted data or saved games with private information.

### Controls

The game shows them in *Controls*, on the title screen and in the map menu.

| Action | Mouse | Keyboard | Controller |
| --- | --- | --- | --- |
| Choose, accept or speed up what is shown | Left click | Enter, Space or Z | A |
| Continue a conversation, or show the rest of the text at once | Left click | Enter, Space or Z | A |
| Skip the conversation | *Skip* | M | Start |
| Skip the whole event | *Skip event* | F | Back |
| Go back one step | Right click, or click outside of the menu if it is over the map | Esc, Backspace or X | B |
| Open the map menu | Click on an empty tile | M, or accept on an empty tile | Start, or accept on an empty tile |
| Open your own castle | Click on its walls | Accept on its walls | Accept on its walls |
| Change the enemy or the weapon in the forecast | Click on another enemy, or on the arrows of the weapon | Arrows | D-pad or left stick |
| Go to the next unit that can act, or to the previous one | — | Tab and Shift+Tab, or E and Q | RB and LB |
| Jump to another unit in the castle, or to another tab in the town and in *Controls* | Click on it | Q and E | LB and RB |
| Change an option | Click on ‹ or › | Left and right | D-pad or left stick |
| See the sheet of a unit | Right click on it, or *Status* in the castle | R | Y |
| Go to another unit in the sheet | Click on < or > | Q and E | LB and RB |
| Move the cursor | Point | Arrows (Shift: faster) | D-pad or left stick (X: faster) |
| Move the camera | Drag, or take the mouse to the edge | WASD | Right stick |
| Zoom in and out | Wheel | + and - | RT and LT |

The buttons are those of an Xbox controller.

There are two ways to attack, both always available:

- **Classic:** choose the unit and the tile, and then attack, the weapon and the enemy in the menus.
- **Modern:** choose the unit and then the enemy directly. It goes to the tile that takes the least movement, with a weapon that allows it.

Healing with a staff works in the same two ways.

To fight back with another weapon in the enemy's turn, choose *Equip* in the menu of the unit. It appears when the unit can use two or more weapons, and it does not end its action. As in the original, the weapon stays even if you undo the move.

*Options*, on the title screen or in the map menu, changes where the forecast appears, whether it also shows the damage and the HP left, how the castle looks, the speed of the text, the volume of the music and the sound effects, and whether the game uses the full screen. Each change is saved right away.

### Saved games

*Save*, in the map menu, saves in one of the four slots. As in the original, you can only do it before any unit acts in the turn. On the title screen, *Continue* takes you back to the last one and *Load game* lets you choose.

Saved games (`saves/`) and options (`settings.cfg`) are in the user folder:

- Linux: `~/.local/share/godot/app_userdata/FE4`
- Windows: `%APPDATA%\Godot\app_userdata\FE4`

## Development

The rest of the documentation is in Spanish. The scope and the decisions of the project are in [SPEC.md](SPEC.md); the way of working, in [AGENTS.md](AGENTS.md); and the progress, in [Linear](https://linear.app/daniel-villasenor/project/fe4-rebirth-88971e5811d0).

You need the .NET 10 SDK and Godot 4.8 (.NET version). From the root of the repository:

```sh
# Extract the data to extracted/ (the English ROM is optional and adds names, descriptions and dialogue in English)
dotnet run --project src/Fe4.Extractor -- <Japanese ROM> extracted [English ROM]

dotnet test                 # the tests that read data need both ROMs in the root
dotnet build && godot --headless --path game --import && godot --path game
tools/check.sh              # every check, before merging
tools/heavy.py <command>    # run something heavy when no other heavy task is running

# Compare what the game draws with the extracted map (opens the window for a few seconds; needs Pillow)
python3 tools/check_map_view.py

# Play the whole prologue in the original and in Core, and compare them after each order (needs Mesen, takes about 15 minutes)
python3 tools/compare_battle_with_game.py --check-diagnostic [Japanese ROM]

# Compare the map, the portraits, the backdrops of the conversations and the narration with the original game (they need Mesen and Pillow)
python3 tools/compare_map_with_game.py [Japanese ROM]
python3 tools/compare_portraits_with_game.py
python3 tools/compare_backdrops_with_game.py
python3 tools/compare_narration_with_game.py

# Compare the English names and descriptions with the labels and texts of the English ROM
python3 tools/compare_english_names.py <English ROM>

# Compare the extracted data with the disassembly (maps, sprites and backdrops need Pillow)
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
python3 tools/compare_backdrops_with_disassembly.py <disassembly folder>
python3 tools/compare_terrain_with_disassembly.py <disassembly folder>
python3 tools/compare_holy_blood_with_disassembly.py <disassembly folder>
python3 tools/compare_combat_with_disassembly.py <disassembly folder>
python3 tools/compare_castle_seats_with_disassembly.py <disassembly folder>
```

`tools/check.sh` and the comparisons that open the emulator wait for their turn: only one runs at a time among all the worktrees. They do not start with less than 2 GB of available memory.

The game uses [Noto Sans JP Regular 2.004](https://github.com/notofonts/noto-cjk/blob/Sans2.004/Sans/SubsetOTF/JP/NotoSansJP-Regular.otf) as a fallback for Japanese. It is distributed with its [SIL Open Font License 1.1](game/Fonts/OFL.txt). The `--import` step prepares the font after cloning or updating the project.

The extractor writes to `extracted/audio` the map music of the prologue and the effects of the map cursor (`map-cursor`), the menu cursor (`menu-cursor`), confirming and canceling. They are 16-bit stereo WAV files at 32 kHz. The `smpl` block marks the loop of the music, with an inclusive end. The conversion uses the [SPC libraries](native/spc/README.md) included for Linux and Windows x64.

### Compare with the original game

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

For another comparison, add a Lua script in `tools/mesen/` and run it with `run`, from `tools/mesen/emulator.py`. `start_game.lua` already starts a game and reaches the first turn of the prologue; it also explains what the script can use.

### Export for Linux and Windows

The presets are in `game/export_presets.cfg`: x86-64, in debug mode. Besides the above, you need the export templates of Godot 4.8 .NET in `~/.local/share/godot/export_templates/4.8.stable.mono/`. From [that package](https://github.com/godotengine/godot-builds/releases/download/4.8-stable/Godot_v4.8-stable_mono_export_templates.tpz) (1.2 GB), `version.txt`, `linux_debug.x86_64`, `windows_debug_x86_64.exe` and `windows_debug_x86_64_console.exe` are enough. The first export downloads about 105 MB from NuGet with the .NET runtime of each platform.

Run the commands from the root of the repository. To avoid mistaking an old export for a new one, first move the output folders that you want to keep.

```sh
mkdir -p build/linux build/windows
dotnet build FE4.slnx
godot --headless --path game --import
godot --headless --path game --export-debug "Linux x86_64" "$PWD/build/linux/FE4.x86_64"
godot --headless --path game --export-debug "Windows x86_64" "$PWD/build/windows/FE4.exe"
```

Godot can end with code 0 even if the export fails: check that it does not print `ERROR` and that each folder has its `data_Fe4.Game_*`. To move the game, copy the whole folder.

A debug export includes paths of the computer where it was built, so it is not meant to be distributed.

### Release packages

On Linux, with the build dependencies, Python 3, tar and zstd, use the Godot 4.8 .NET templates of the [official package](https://github.com/godotengine/godot-builds/releases/download/4.8-stable/Godot_v4.8-stable_mono_export_templates.tpz). In the same folder, install `version.txt`, `linux_release.x86_64`, `windows_release_x86_64.exe` and `windows_release_x86_64_console.exe`.

From the commit to be distributed, run `tools/heavy.py python3 tools/release.py`. It exports HEAD in a clean folder, without local changes or ROMs. The command checks both ZIP files and leaves them in `dist/<commit>/`. If that folder already exists, move it before running it again. Keep the ZIP files complete, with their licenses. The build paths of AccessKit and GodotSharp, from the servers of Godot, can appear in the official templates.

Extract each complete ZIP into a new folder of an x86-64 computer without Godot or .NET. On Linux, run `./FE4.x86_64`. On Windows, open `FE4.exe`. With a new profile, the screen to choose the ROMs must appear without asking to install anything. Close the game without loading data. If it fails, keep the error message and do not publish the files.

The Linux ZIP uses the invariant globalization mode of .NET, to start without ICU. The dates of the saved games already use that format. To repeat the rejection tests without ROMs, run `python3 tools/test_release.py`.

### Folders

| Folder | Contents |
| --- | --- |
| `src/Fe4.Core` | Data and rules of the game, without Godot dependencies |
| `src/Fe4.Extraction` | Shared library that extracts and installs the data |
| `src/Fe4.Extractor` | Terminal command, and the extractor sources that the library compiles |
| `game` | Godot project |
| `tests` | Tests |
| `tools` | Checks |

## License

The code is distributed under the [GPL-3.0](LICENSE), with an [additional permission](NOTICE) to distribute the game together with the .NET runtime for Windows. Neither covers the original game, which belongs to its owners. These parts have their own license:

| Part | License |
| --- | --- |
| [Game Music Emu](native/spc/README.md), which converts the music, and its bridge | [LGPL-2.1 or later](native/spc/gme/license.txt) |
| MinGW-w64 code inside `fe4spc.dll` | [ZPL-2.1](native/spc/mingw-w64.txt) |
| Noto Sans JP font | [SIL Open Font License 1.1](game/Fonts/OFL.txt) |

The packages also include Godot and .NET, both under the MIT license except for one file: in Windows, [according to Microsoft](https://github.com/dotnet/core/blob/main/license-information-windows.md), `coreclr.dll` uses the [.NET Library License](licenses/dotnet-library-license.txt), which is not free. The additional permission exists because of it, and [its notice](licenses/dotnet-windows.txt) explains what it asks for. In Linux, all of .NET is MIT. All the notices are in the `licenses` folder of each ZIP.

## References

- [FE4 disassembly](https://github.com/oliverwstein/FireEmblem4Disassembly):
  we read it to know what the game does. Its code is not copied.
- [Super Metroid: Rebirth](https://github.com/MrJackSpade/SuperMetroidDecomp):
  the inspiration for this project.
