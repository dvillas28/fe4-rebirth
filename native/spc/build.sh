#!/usr/bin/env bash
set -eu
cd "$(dirname "$0")"
args=(-Igme -O2 -fwrapv -DNDEBUG '-Ddebug_printf(...)=((void)0)' -shared -s render.cpp gme/{Snes_Spc,Spc_Cpu,Spc_Dsp}.cpp)
g++ -fPIC "${args[@]}" -o libfe4spc.so
x86_64-w64-mingw32-g++ -static -Wl,--no-insert-timestamp "${args[@]}" -o fe4spc.dll
