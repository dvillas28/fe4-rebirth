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

## Try it on Android

This is an experiment, not a version to distribute: Godot 4.8 calls its C# support on Android experimental, and the controls are not made for a touch screen yet. The preset `Android arm64` makes a debug APK for 64-bit phones, without Gradle or the NDK, and with the same `net10.0` as the other platforms.

You need, besides the development setup:

- `android_debug.apk` from the package of templates above, in the same folder as the others.
- Java 17, and an Android SDK with `platform-tools`, `build-tools/36.1.0` and `platforms/android-36`. Their paths go in the editor settings of Godot, in *Export > Android*. Godot also uses a debug keystore there, which it creates if there is none.
- A folder `cmdline-tools/latest` in that SDK. Godot refuses to export without it, but this export uses nothing in it, so an empty folder is enough.

```sh
mkdir -p build/android
tools/heavy.py dotnet build FE4.slnx
tools/heavy.py godot --headless --path game --import
tools/heavy.py godot --headless --path game --export-debug "Android arm64" "$PWD/build/android/FE4.apk"
```

`tools/heavy.py` waits if another worktree is running something heavy.

One `ERROR` is expected, `No project icon specified`: the project has no icon, so the app gets the one of Godot. Any other means that the export failed. To see that the APK has the right audio library, compare the checksum of its `lib/arm64-v8a/libfe4spc.so` with the one in `native/spc/android-arm64`.

To try it on a phone with *USB debugging* turned on:

```sh
adb install build/android/FE4.apk
```

The app opens on the screen that asks for the game files. *Browse…* opens the file picker of Android, which needs no permission, so put the Japanese ROM and any optional Project Naga `.ips` file or translated ROM on the phone first. The game keeps no copy of them. It extracts the data to its private folder, and if Android closes it halfway, it asks for the files again the next time and deletes what was left. The tests on a phone are in [PRUEBAS.md](../PRUEBAS.md).

`adb uninstall io.github.dvillas28.fe4rebirth` removes the app with its data and its saved games.

Keep `runnable=false` in this preset. With `true`, Godot looks for phones in the background and prints an `ERROR` on closing, and `tools/release.py` then refuses to build the Linux and Windows packages.

## Release packages

On Linux, with the build dependencies, Python 3, tar and zstd, use the Godot 4.8 .NET templates of the [official package](https://github.com/godotengine/godot-builds/releases/download/4.8-stable/Godot_v4.8-stable_mono_export_templates.tpz). In the same folder, install `version.txt`, `linux_release.x86_64`, `windows_release_x86_64.exe` and `windows_release_x86_64_console.exe`.

From the commit to be distributed, run `tools/heavy.py python3 tools/release.py`. It exports HEAD in a clean folder, without local changes or ROMs. The command checks both ZIP files and leaves them in `dist/<commit>/`. If that folder already exists, move it before running it again. Keep the ZIP files complete, with their licenses. The build paths of AccessKit and GodotSharp, from the servers of Godot, can appear in the official templates.

To check that a package opens, run `tools/heavy.py python3 tools/open_package.py dist/<commit>/FE4-linux-x86_64.zip screen.png` on Linux, or `python tools/open_package.py FE4-windows-x86_64.zip screen.png` on Windows. It extracts the package into a new folder, opens it with a new profile and compares its window with `tools/rom_screen.png`, the screen that asks for the ROMs.

The Linux ZIP uses the invariant globalization mode of .NET, to start without ICU. The dates of the saved games already use that format. To repeat the rejection tests without ROMs, run `python3 tools/test_release.py`.

## Publish a version

`.github/workflows/release.yml` publishes a version when it reaches `main`. If the number in `config/version` already has a tag, it says so and does nothing else.

1. It builds both packages with `tools/release.py`. The downloads of Godot, its templates and the .NET SDK have a fixed version and checksum. The SDK decides which .NET goes in the packages, so it changes together with `WINDOWS_RUNTIME`.
2. It opens each package on a Linux and a Windows server, after removing their .NET, and checks the screen. Then it breaks the package in three ways and checks that each one is refused.
3. It creates the release as a draft, with the summary of `docs/releases/vX.Y.Z.md`, the .NET notice, the list of pull requests and both ZIP files. It publishes the draft only when the files in it are the ones that were tested. GitHub creates the tag in that last step.

Only the last job can write in the repository, and it does not run in pull requests. A pull request that changes `game` or these tools does the first two steps.

If it fails before publishing, there is no tag. If GitHub publishes but does not answer, the job looks for the release for about a minute, and says so if it cannot confirm it. Running it again is safe in both cases. For a temporary failure, use *Re-run failed jobs* in the run: the next attempt deletes the draft that the workflow left. Otherwise, fix the cause in a pull request to `dev` and bring it to `main` with the same number.

If the ROM screen changes on purpose, download `screen-linux` and `screen-windows` from the run, look at them, and replace `tools/rom_screen.png` with one of them.

`python3 tools/test_open_package.py` and `python3 tools/test_publish_release.py` repeat the checks that need neither packages nor GitHub.
