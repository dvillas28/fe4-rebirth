<p align="center">
  <img src="docs/assets/fe4-rebirth.png" alt="FE4 Rebirth in gold over a blue banner with a sword" width="200" height="200">
</p>

# FE4 Rebirth

A remake of *Fire Emblem: Genealogy of the Holy War* (SNES, 1996) in Godot with C#, for Windows and Linux. It keeps the rules and the look of the original, and adds widescreen, mouse, keyboard and controller support, and a faster way to attack.

**The prologue can be played from start to finish.** [Download the latest version](https://github.com/dvillas28/fe4-rebirth/releases/latest).

You need your own ROM: the game takes its graphics, music and data from it, on your computer. This is a fan project, not affiliated with Nintendo or Intelligent Systems.

<table>
  <tr>
    <td align="center" colspan="2"><img src="docs/images/title.png" alt="The title screen of the original, with its knights in the background and the emblem of FE4 Rebirth"><br><sub>The title screen</sub></td>
  </tr>
  <tr>
    <td align="center"><img src="docs/images/narration.png" alt="The map of the continent, with the portraits of Gandolf and Sigurd and the way of each to Jungby"><br><sub>The narration before the prologue</sub></td>
    <td align="center"><img src="docs/images/conversation.png" alt="Sigurd and Noish talk in the castle"><br><sub>A conversation, with the text of Project Naga</sub></td>
  </tr>
  <tr>
    <td align="center"><img src="docs/images/map-far.png" alt="The map of the prologue from afar, with both armies, and the window of the terrain under the cursor"><br><sub>The map, zoomed out</sub></td>
    <td align="center"><img src="docs/images/movement.png" alt="The tiles that Sigurd can reach, in blue, and attack, in red"><br><sub>Movement and attack range</sub></td>
  </tr>
  <tr>
    <td align="center"><img src="docs/images/danger-zone.png" alt="Purple stripes over every tile that an enemy can attack, up to the gate of Chalphy castle"><br><sub>Danger zone: where the enemies can attack (optional)</sub></td>
    <td align="center"><img src="docs/images/talk-markers.png" alt="A gold balloon over Quan and a gold arrow over Sigurd. The window says that Quan can talk to Sigurd"><br><sub>Talk markers: who can talk with whom (optional)</sub></td>
  </tr>
  <tr>
    <td align="center"><img src="docs/images/forecast.png" alt="The forecast of a fight between Sigurd and a barbarian, with arrows to change the weapon"><br><sub>Forecast of a fight</sub></td>
    <td align="center"><img src="docs/images/fight.png" alt="Sigurd loses 10 HP in a fight on the map"><br><sub>A fight on the map</sub></td>
  </tr>
  <tr>
    <td align="center"><img src="docs/images/unit-sheet.png" alt="The sheet of Sigurd, with his portrait, stats, weapons and skills"><br><sub>The sheet of a unit</sub></td>
    <td align="center"><img src="docs/images/save.png" alt="The screen to save, with three saved games and an empty slot"><br><sub>Saved games</sub></td>
  </tr>
  <tr>
    <td align="center" colspan="2"><img src="docs/images/map-ultrawide.png" alt="The map of the prologue in a 21:9 window"><br><sub>On an ultrawide screen (21:9)</sub></td>
  </tr>
</table>

<sub>Screenshots of the game running with the player's own ROM. The original graphics belong to their owners and are not included.</sub>

## What you can do

- **Battle** — Move, attack in two ways, heal with staves, change weapons and see the forecast before each fight. Enemies act and reinforcements arrive as in the original.
- **Explore** — Visit villages, talk, and seize and defend castles.
- **Manage your army** — Sort the unit list to compare your troops, open a unit's sheet or jump to its location. You can also use the town services and give gold.
- **Follow the story** — Watch the history of Jugdral, the narration and events in English or Japanese, or skip them. Turn on the conversation log to reread dialogue during an event.
- **Plan your moves** — Check the terrain under the cursor. Optional markers show who can talk to whom. The danger zone shows where all enemies can attack or just the ones you mark.
- **Play your way** — Use a mouse, keyboard or controller, with optional on-screen button hints. Choose the modern or original font and white or black text. Set a delay for automatic turn endings or end turns yourself. Save in any of four slots.

## Play

### What you need

- A 64-bit (x86-64) computer with Linux or Windows, and about 400 MB of free space. You do not need to install Godot or .NET.
- Your own copy of the Japanese 1.0 ROM.
- For English text, either an `.ips` patch from [Project Naga beta 7](https://forums.serenesforest.net/topic/63676-fe4-translation-patch-open-beta-v7/) or your ROM with that translation already applied. Leave this out to use the Japanese text.

This project includes neither ROMs nor patches. The game applies the patch in memory. It never saves or changes a ROM. It checks the SHA-1 of the Japanese ROM and, for English, the translated image, ignoring any 512-byte copier header.

| ROM | SHA-1 |
| --- | --- |
| Japanese 1.0 | `90f0bdeaf0151899f96281258fcb30899fbd0d44` |
| English (Project Naga) | `2b6eb74646a527ba293b0e004db3e0134a28dc6c` |

### Install

1. Download the file for your system from [Releases](https://github.com/dvillas28/fe4-rebirth/releases/latest) and extract all of it into a new folder.
   - **Windows:** `FE4-windows-x86_64.zip`. Open `FE4.exe`. The program is not signed, so Windows may show a warning before it opens. It includes a part of Microsoft .NET with [its own license](licenses/dotnet-library-license.txt), which you accept by using it; see [the notice](licenses/dotnet-windows.txt).
   - **Linux:** `FE4-linux-x86_64.zip`. Run `./FE4.x86_64`.
2. Choose your ROM in *Japanese 1.0*. Each ROM can be a `.smc`, a `.sfc` or a `.zip` containing a single ROM.
   - For English, extract either `.ips` file from the Project Naga beta 7 download and choose it in *Project Naga*. Both work with or without a copier header. Leave the `.xdelta` files in the archive.
   - If you already have the translated ROM, choose it in the same field instead. Leave the field empty for Japanese.
3. Press *Extract data* and wait for the title screen.

[How to play](docs/guide/playing.md) has the controls, the ways to attack, where the saved games are, and [what to do if a file is missing](docs/guide/playing.md#extract-the-data-again).

## Problems and feedback

Tell us in the [issues](https://github.com/dvillas28/fe4-rebirth/issues), in English or Spanish. A form asks for the version, your system and the steps. The version is on the title screen; if you cannot get there, use the one of the release you downloaded. Do not attach ROMs, patches, extracted data or saved games with private information.

## Development

You need the .NET 10 SDK and Godot 4.8 (.NET version). From the root of the repository:

```sh
# For English names, descriptions and dialogue, add either the extracted IPS patch or the translated ROM.
dotnet run --project src/Fe4.Extractor -- <Japanese ROM> extracted [Project Naga beta 7 .ips or English ROM]

# Build and open the game
dotnet build && godot --headless --path game --import && godot --path game
```

- [Development](docs/guide/development.md): tests, checks and folders.
- [Comparisons](docs/guide/comparisons.md): how the game is checked against the original.
- [Exports and releases](docs/guide/releases.md).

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
