#!/usr/bin/env python3
"""Build both desktop packages from HEAD, then inspect the finished ZIPs."""
import hashlib
import json
import os
from pathlib import Path
import re
import shutil
import struct
import subprocess
import tempfile
import zipfile

ROOT = Path(__file__).resolve().parents[1]
TARGETS = {
    "linux": ("Linux", "FE4.x86_64", "linuxbsd", "libcoreclr.so", "libhostfxr.so", "libfe4spc.so"),
    "windows": ("Windows", "FE4.exe", "windows", "coreclr.dll", "hostfxr.dll", "fe4spc.dll"),
}
LICENSES = {
    "NOTICE": "NOTICE.txt",
    "LICENSE": "GPL-3.0.txt",
    "native/spc/gme/license.txt": "LGPL-2.1.txt",
    "native/spc/mingw-w64.txt": "MinGW-w64.txt",
    "game/Fonts/OFL.txt": "OFL.txt",
}
# On Windows, coreclr.dll is not under the MIT license of the NuGet package.
WINDOWS_LICENSES = {
    "licenses/dotnet-windows.txt": "DotNet-Windows.txt",
    "licenses/dotnet-library-license.txt": "DotNet-Library-License.txt",
}
# The runtime those two files were checked against.
WINDOWS_RUNTIME = "10.0.16"
# It only reads debug symbols, and its license is not free either.
SYMBOL_READER = "Microsoft.DiaSymReader.Native.amd64.dll"


def licenses_for(target):
    return {**LICENSES, **WINDOWS_LICENSES} if target == "windows" else LICENSES


def remove_symbol_reader(folder):
    (folder / SYMBOL_READER).unlink(missing_ok=True)
    path = folder / "Fe4.Game.deps.json"
    deps = json.loads(path.read_text())
    for libraries in deps["targets"].values():
        for library in libraries.values():
            library.get("native", {}).pop(SYMBOL_READER, None)
    path.write_text(json.dumps(deps, indent=2))


def inspect_bytes(name, data):
    # Only exempt known upstream build paths and the OpenXR controller binding.
    if name in ("FE4.exe", "FE4.x86_64"):
        data = data.replace(b"/home/runner/.cargo/registry/src/", b"").replace(b"/input/home/click", b"")
    if name.endswith("/GodotSharp.dll"):
        data = data.replace(b"/root/godot/modules/mono/glue/GodotSharp/", b"")
    data = data.lower()
    for encoding in ("utf-8", "utf-16le", "utf-16be"):
        for prefix in ("/home/", "/root/", "/mnt/", "/media/", "/users/", "\\users\\", str(ROOT), str(Path.home())):
            if prefix.encode(encoding).lower() in data:
                raise ValueError(f"Personal path in {name}. Rebuild without debug information.")


def inspect_name(name):
    private = (r"(^|/)(extracted|data|data-respaldo|data-backup|saves|current-v[0-9]+|\.\.)/|(^|/)(settings\.cfg|slot-?[0-9]+\.json)$|"
               r"\.(smc|sfc|fig|swc|srm|sav|state|ips|xdelta|bps|ups|zip|7z|rar|pdb)$")
    normalized = name.replace("\\", "/").lower()
    normalized = re.sub(r"(?:\.bak|\.old|~)+(?=/|$)", "", normalized)
    if re.search(private, normalized) or (normalized.endswith(".bin") and normalized != ".godot/uid_cache.bin"):
        raise ValueError(f"Unexpected file {name}. Remove private inputs before exporting.")
    inspect_bytes(name, name.encode())


def inspect_pack(data):
    magic, version, major, minor, patch, flags, base, index = struct.unpack_from("<4s5I2Q", data)
    if (magic, version, major, minor, flags) != (b"GDPC", 4, 4, 8, 2):
        raise ValueError("Unsupported pack. Use Godot 4.8 with an unencrypted external PCK.")
    count, = struct.unpack_from("<I", data, index)
    pos = index + 4
    names = set()
    for _ in range(count):
        length, = struct.unpack_from("<I", data, pos)
        pos += 4
        name = data[pos:pos + length].rstrip(b"\0").decode()
        inspect_name(name)
        names.add(name)
        pos += length
        offset, size, digest, flags = struct.unpack_from("<QQ16sI", data, pos)
        pos += 36
        start = base + offset
        content = data[start:start + size]
        if flags or start + size > index or hashlib.md5(content).digest() != digest:
            raise ValueError(f"Invalid PCK entry {name}. Re-export the project.")
        if content.startswith(b"RSCC"):
            mode, block, total = struct.unpack_from("<III", content, 4)
            if mode != 2 or not block:
                raise ValueError(f"Unsupported compression in {name}. Check the import settings.")
            frames = content[16 + 4 * (total // block + 1):-4]
            content = subprocess.run(["zstd", "-dc"], input=frames, stdout=subprocess.PIPE, check=True).stdout
            if len(content) != total:
                raise ValueError(f"Incomplete resource {name}. Re-export the project.")
        inspect_bytes(name, content)
    if pos != len(data) or len(names) != count or "project.binary" not in names:
        raise ValueError("Invalid PCK index. Re-export the project.")


def verify(path, target):
    _, binary, platform, *native = TARGETS[target]
    folder = f"data_Fe4.Game_{platform}_x86_64/"
    with zipfile.ZipFile(path) as archive:
        required = {binary, "FE4.pck", *("licenses/" + n for n in
                    [*licenses_for(target).values(), "Audio.md", "Godot.txt", "LICENSE.TXT", "THIRD-PARTY-NOTICES.TXT"])}
        required.update(folder + n for n in [*native, "Fe4.Game.dll", "Fe4.Core.dll",
                        "Fe4.Extraction.dll", "GodotSharp.dll", "Fe4.Game.runtimeconfig.json",
                        "Fe4.Game.deps.json"])
        others = {names[-1] for other, names in TARGETS.items() if other != target}
        for entry in archive.infolist():
            name = entry.filename
            inspect_name(name)
            if name.rsplit("/", 1)[-1] in others:
                raise ValueError(f"{name} is for another platform. Check src/Fe4.Extraction/Fe4.Extraction.csproj.")
            data = archive.read(entry)
            inspect_bytes(name, data)
            if data:
                required.discard(name)
            if SYMBOL_READER in name or (name.endswith(".deps.json") and SYMBOL_READER.encode() in data):
                raise ValueError(f"Unexpected {SYMBOL_READER} in {name}. Rebuild with tools/release.py.")
            if target == "linux" and name == folder + "Fe4.Game.runtimeconfig.json":
                props = json.loads(data)["runtimeOptions"]["configProperties"]
                if props.get("System.Globalization.Invariant") is not True:
                    raise ValueError("Linux needs invariant globalization. Rebuild with tools/release.py.")
            if name == "FE4.pck":
                inspect_pack(data)
        if required:
            raise ValueError(f"Missing files {sorted(required)}. Check export templates and runtime.")


def build(work, commit):
    src = work / "src"
    src.mkdir()
    with tempfile.TemporaryFile(dir=work) as snapshot:
        subprocess.run(["git", "archive", commit], cwd=ROOT, stdout=snapshot, check=True)
        snapshot.seek(0)
        subprocess.run(["tar", "-x"], cwd=src, stdin=snapshot, check=True)
    env = os.environ.copy()
    templates = Path(env.get("XDG_DATA_HOME", Path.home() / ".local/share")) / "godot/export_templates"
    for key in ("DATA", "CONFIG", "CACHE"):
        env[f"XDG_{key}_HOME"] = str(work / key)
    # Godot mirrors the absolute project path under user:// for profiler snapshots.
    (work / "DATA/godot/app_userdata/FE4" / str(src / "game").lstrip("/")).mkdir(parents=True)
    (work / "DATA/godot/export_templates").symlink_to(templates)
    presets = src / "game/export_presets.cfg"
    presets.write_text(presets.read_text().replace("include_debug_symbols=true", "include_debug_symbols=false"))

    def godot(*args):
        result = subprocess.run(["godot", "--headless", "--path", "game", *args], cwd=src,
                                env=env, stdout=subprocess.PIPE, stderr=subprocess.STDOUT, text=True)
        if result.returncode or "ERROR:" in result.stdout:
            raise RuntimeError(result.stdout + "\nCheck Godot 4.8 .NET and the release templates.")

    subprocess.run(["dotnet", "build", "game"], cwd=src, env=env, check=True)
    godot("--import")
    godot("--script", str(src / "tools/release_licenses.gd"), "--", str(work / "Godot.txt"))
    for target, (preset, binary, platform, *_) in TARGETS.items():
        out = work / target
        out.mkdir()
        godot("--export-release", preset + " x86_64", str(out / binary))
        licenses = out / "licenses"
        licenses.mkdir()
        for source, name in licenses_for(target).items():
            shutil.copyfile(src / source, licenses / name)
        source_url = f"https://github.com/dvillas28/fe4-rebirth/tree/{commit}"
        (licenses / "Audio.md").write_text(
            "Game Music Emu 0.6.3 de Shay Green y el puente SPC se distribuyen como biblioteca "
            "reemplazable bajo LGPL-2.1 o posterior. Consulta LGPL-2.1.txt.\n\n"
            f"[Código de esta versión]({source_url}) y [fuentes de audio e instrucciones de "
            f"compilación]({source_url}/native/spc).\n", encoding="utf-8")
        shutil.copyfile(work / "Godot.txt", licenses / "Godot.txt")
        folder = out / f"data_Fe4.Game_{platform}_x86_64"
        if target == "windows":
            remove_symbol_reader(folder)
        config = folder / "Fe4.Game.runtimeconfig.json"
        settings = json.loads(config.read_text())
        options = settings["runtimeOptions"]
        if target == "linux":
            # Dates and numeric parsing in the game already use invariant culture.
            options.setdefault("configProperties", {})["System.Globalization.Invariant"] = True
            config.write_text(json.dumps(settings, indent=2))
        framework = options["includedFrameworks"][0]
        if target == "windows" and framework["version"] != WINDOWS_RUNTIME:
            raise ValueError(f"The Windows licenses are those of .NET {WINDOWS_RUNTIME}, not {framework['version']}. "
                             "Compare licenses/ with the LICENSE.txt of the official Windows ZIP of that runtime and with "
                             "Microsoft's license information, and then update WINDOWS_RUNTIME.")
        packages = Path(env.get("NUGET_PACKAGES", Path.home() / ".nuget/packages"))
        rid = "win" if target == "windows" else "linux"
        runtime = packages / f"microsoft.netcore.app.runtime.{rid}-x64" / framework["version"]
        for name in ("LICENSE.TXT", "THIRD-PARTY-NOTICES.TXT"):
            shutil.copyfile(runtime / name, licenses / name)
        path = work / f"FE4-{target}-x86_64.zip"
        with zipfile.ZipFile(path, "w", zipfile.ZIP_DEFLATED, compresslevel=5) as archive:
            for file in sorted(out.rglob("*")):
                if file.is_file():
                    archive.write(file, file.relative_to(out))
        verify(path, target)
        print(f"Verified {path.name}", flush=True)


if __name__ == "__main__":
    commit = subprocess.check_output(["git", "rev-parse", "HEAD"], cwd=ROOT, text=True).strip()
    destination = ROOT / "dist" / commit
    if destination.exists():
        raise SystemExit(f"Move {destination} elsewhere before rebuilding this commit.")
    if not shutil.which("zstd"):
        raise SystemExit("Missing zstd. Install the zstd command before exporting.")
    destination.parent.mkdir(exist_ok=True)
    with tempfile.TemporaryDirectory(dir=destination.parent) as temp:
        build(Path(temp), commit)
        destination.mkdir()
        for package in Path(temp).glob("*.zip"):
            package.rename(destination / package.name)
        print(destination)
