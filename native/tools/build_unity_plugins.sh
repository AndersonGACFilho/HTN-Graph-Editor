#!/usr/bin/env bash
# Builds the native core for the Unity package and copies the binaries into its Plugins folder:
#   Plugins/Linux/x86_64/libhtncore.so   (host gcc, Release, stripped, static libstdc++)
#   Plugins/WebGL/libhtncore.a           (the Emscripten bundled with the Unity editor)
# Usage: native/tools/build_unity_plugins.sh <Unity editor folder> [build folder]
#   e.g. native/tools/build_unity_plugins.sh /path/to/Unity/6000.6.2f1/Editor /tmp/htn-build
set -euo pipefail

if [[ $# -lt 1 ]]; then
    echo "usage: $0 <Unity editor folder> [build folder]" >&2
    exit 2
fi

editor="$1"
build="${2:-$(mktemp -d)}"
root="$(cd "$(dirname "${BASH_SOURCE[0]}")/../.." && pwd)"
native="$root/native"
plugins="$root/unity/Packages/com.andersongacfilho.htn-graph/Plugins"
emsdk="$editor/Data/PlaybackEngines/WebGLSupport/BuildTools/Emscripten"

cmake -S "$native" -B "$build/linux" -DCMAKE_BUILD_TYPE=Release -DCMAKE_C_COMPILER=gcc -DCMAKE_CXX_COMPILER=g++ \
    -DHTN_BUILD_TESTS=OFF -DHTN_WARNINGS_AS_ERRORS=ON
cmake --build "$build/linux" --target htncore -j
mkdir -p "$plugins/Linux/x86_64"
strip --strip-unneeded -o "$plugins/Linux/x86_64/libhtncore.so" "$build/linux/libhtncore.so"

if [[ ! -f "$emsdk/.emscripten" ]]; then
    echo "WebGL skipped: no Emscripten at $emsdk (install the WebGL Build Support module)" >&2
    exit 0
fi
export EM_CONFIG="$emsdk/.emscripten"
"$emsdk/emscripten/emcmake" cmake -S "$native" -B "$build/webgl" -DCMAKE_BUILD_TYPE=Release \
    -DHTN_BUILD_SHARED=OFF -DHTN_BUILD_TESTS=OFF -DHTN_WARNINGS_AS_ERRORS=ON -DCMAKE_CXX_FLAGS=-fno-exceptions
cmake --build "$build/webgl" --target htncore_static -j
mkdir -p "$plugins/WebGL"
cp "$build/webgl/libhtncore.a" "$plugins/WebGL/libhtncore.a"

echo "Plugins written to $plugins"
