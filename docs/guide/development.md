# Development

The rest of the documentation is in Spanish. The scope and the decisions of the project are in [SPEC.md](../../SPEC.md); the way of working, in [AGENTS.md](../../AGENTS.md); and the progress, in [Linear](https://linear.app/daniel-villasenor/project/fe4-rebirth-88971e5811d0).

## Commands

You need the .NET 10 SDK and Godot 4.8 (.NET version). From the root of the repository:

```sh
# For English names, descriptions and dialogue, add either the extracted IPS patch or the translated ROM.
dotnet run --project src/Fe4.Extractor -- <Japanese ROM> extracted [Project Naga beta 7 .ips or English ROM]

dotnet test                 # the tests that read data need both ROMs in the root
dotnet build && godot --headless --path game --import && godot --path game
tools/check.sh              # every check, before merging
dotnet build && tools/check_game.py map  # only one part of the checks of the game
tools/heavy.py <command>    # run something heavy when no other heavy task is running
```

For extraction, unzip the Project Naga download and supply either `.ips` file as the last argument. Both accept the same Japanese ROM, with or without a header. The ROM-based tests still read the two ROMs directly.

`tools/check.sh` and the comparisons that open the emulator wait for their turn: only one runs at a time among all the worktrees. They do not start with less than 2 GB of available memory.

The checks of the game play it without a screen. They are divided in parts, in [CheckParts.cs](../../game/Tests/CheckParts.cs), and `tools/check_game.py --list` names them. Each part runs in a game of its own, two at a time, with a limit of 120 seconds and temporary folders for its settings and saves. It fails if it reports an error, does not get to its end or checks nothing.

A new check is a private method, and goes in the part it is about. If no part runs it, the build fails with IDE0051, which only looks at private methods. If a part gets close to its limit, divide it in two instead of raising the limit.

The game uses [Noto Sans JP Regular 2.004](https://github.com/notofonts/noto-cjk/blob/Sans2.004/Sans/SubsetOTF/JP/NotoSansJP-Regular.otf) as a fallback for Japanese. It is distributed with its [SIL Open Font License 1.1](../../game/Fonts/OFL.txt). The `--import` step prepares the font after cloning or updating the project.

Every text goes through `LabelText`, which chooses between the game's letters and the original's, as *Font* in *Options* says:

- A label gets its text from `SetGameText`, never from `Text`. If it has a font size of its own, set it before.
- What draws its own text asks for `LabelText.FontFor(text, size)` and `LabelText.FilterFor(font)`, and measures with that font.
- The letters of the original have two sizes: two units for each pixel, or three from a font size of 30 on. A text that they cannot write whole keeps the game's letters. A new sign goes in `SignLetters`.

The parts `letters…` of the checks run those of the windows again with the original letters, and fail if a text lacks one. The parts `japanese-…` do it as without Project Naga.

The extractor writes to `extracted/audio` the map music of the prologue and the effects of the map cursor (`map-cursor`), the menu cursor (`menu-cursor`), confirming and canceling. They are 16-bit stereo WAV files at 32 kHz. The `smpl` block marks the loop of the music, with an inclusive end. The conversion uses the [SPC libraries](../../native/spc/README.md) included for Linux and Windows x64 and for Android arm64.

To compare the game with the original, see [Comparisons](comparisons.md). To export it or prepare a release, see [Exports and releases](releases.md).

## The look of the windows

[WindowStyle](../../game/Style/WindowStyle.cs) has the borders, colors, margins and text sizes of every window with the look of the original. A new one calls `SetLook(WindowLook.Menu)` in its constructor, and its texts take their colors from there. For another weight, set `ThemeTypeVariation` to one of the names in that class. Do not repeat colors or margins in a window.

Some looks, such as those of the experience or the phase, are always as high as in the original, because their shade goes line by line. `GameWindow` sets that height. A button is a `StyledButton`, and a name in the color of its army, an `ArmyName`.

A full screen of the original goes behind the controls with a [ScreenBackdrop](../../game/Style/ScreenBackdrop.cs), which takes it from `this.Style().Screens`. [ScreenPictures](../../game/Style/ScreenPictures.cs) is the only place that opens the pictures of `extracted/screens`, darkens them and changes their size:

```csharp
SetLook(WindowLook.Screen); // in the constructor: the letters, rows and buttons of the menus, without a window

var pictures = this.Style()!.Screens; // in _EnterTree
var backdrop = new ScreenBackdrop(pictures, pictures["town"], _ => ScreenLayout.Drawing);
AddChild(backdrop);
MoveChild(backdrop, 0); // behind the lines that every GameWindow has
```

`ScreenLayout.Drawing` keeps a drawing at its size, in the middle. With `LeastLines`, `ScreenBackdrop` makes it as large as the screen lets it, as in `CastleScreen`. If the background is too dark for the black letters, use `WindowLook.DarkScreen`, where they are always white. `ScreenLayout.Whole` makes a frame as large as the screen. With pins, a line or a column of the original goes where the controls need it, as in `UnitSheetScreen`. `WindowLook.Saves` is the same for the dark screen of the saved games, where the letters are always white. Dispose of what `TextureOf` gives in `_ExitTree`, so that C# does not free it in another thread.

## Folders

| Folder | Contents |
| --- | --- |
| `src/Fe4.Core` | Data and rules of the game, without Godot dependencies |
| `src/Fe4.Extraction` | Shared library that extracts and installs the data |
| `src/Fe4.Extractor` | Terminal command, and the extractor sources that the library compiles |
| `game` | Godot project |
| `tests` | Tests |
| `tools` | Checks |
