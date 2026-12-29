#!/usr/bin/env bash
set -eu
cd "$(dirname "$0")"
args=(-Igme -O2 -fwrapv -DNDEBUG '-Ddebug_printf(...)=((void)0)' -shared -s render.cpp gme/{Snes_Spc,Spc_Cpu,Spc_Dsp}.cpp)
g++ -fPIC "${args[@]}" -o libfe4spc.so
android="${ANDROID_NDK:-$HOME/Android/Sdk/ndk/27.1.12297006}/toolchains/llvm/prebuilt/linux-x86_64/bin"
mkdir -p android-arm64
# char has no sign on ARM. Nothing here needs the library of C++, and Android can use memory pages of 16 KB.
"$android/aarch64-linux-android24-clang++" -fPIC -fsigned-char -nostdlib++ -Wl,-z,max-page-size=16384 "${args[@]}" -o android-arm64/libfe4spc.so
x86_64-w64-mingw32-g++ -static -Wl,--no-insert-timestamp "${args[@]}" -o fe4spc.dll
