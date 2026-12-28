# Exports and releases

Both need the [development setup](development.md#commands).

## Export for Linux and Windows

The presets are in `game/export_presets.cfg`: x86-64, in debug mode. You also need the export templates of Godot 4.8 .NET in `~/.local/share/godot/export_templates/4.8.stable.mono/`. From [that package](https://github.com/godotengine/godot-builds/releases/download/4.8-stable/Godot_v4.8-stable_mono_export_templates.tpz) (1.2 GB), `version.txt`, `linux_debug.x86_64`, `windows_debug_x86_64.exe` and `windows_debug_x86_64_console.exe` are enough. The first export downloads about 105 MB from NuGet with the .NET runtime of each platform.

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

## Release packages

On Linux, with the build dependencies, Python 3, tar and zstd, use the Godot 4.8 .NET templates of the [official package](https://github.com/godotengine/godot-builds/releases/download/4.8-stable/Godot_v4.8-stable_mono_export_templates.tpz). In the same folder, install `version.txt`, `linux_release.x86_64`, `windows_release_x86_64.exe` and `windows_release_x86_64_console.exe`.

From the commit to be distributed, run `tools/heavy.py python3 tools/release.py`. It exports HEAD in a clean folder, without local changes or ROMs. The command checks both ZIP files and leaves them in `dist/<commit>/`. If that folder already exists, move it before running it again. Keep the ZIP files complete, with their licenses. The build paths of AccessKit and GodotSharp, from the servers of Godot, can appear in the official templates.

Extract each complete ZIP into a new folder of an x86-64 computer without Godot or .NET. On Linux, run `./FE4.x86_64`. On Windows, open `FE4.exe`. With a new profile, the screen to choose the ROMs must appear without asking to install anything. Close the game without loading data. If it fails, keep the error message and do not publish the files.

The Linux ZIP uses the invariant globalization mode of .NET, to start without ICU. The dates of the saved games already use that format. To repeat the rejection tests without ROMs, run `python3 tools/test_release.py`.
