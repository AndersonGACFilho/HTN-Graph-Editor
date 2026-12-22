#!/usr/bin/env bash
# Builds the native core for the Unity package and copies the binaries into its Plugins folder:
#   Plugins/Linux/x86_64/libhtncore.so   (host gcc, Release, stripped, static libstdc++)
#   Plugins/Android/arm64-v8a/libhtncore.so (the NDK bundled with the Unity editor, Release,
#                                         stripped, static libc++, 16 KB pages)
#   Plugins/WebGL/libhtncore.a           (the Emscripten bundled with the Unity editor)
# A platform whose editor module is not installed is skipped with a message.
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
ndk="$editor/Data/PlaybackEngines/AndroidPlayer/NDK"

cmake -S "$native" -B "$build/linux" -DCMAKE_BUILD_TYPE=Release -DCMAKE_C_COMPILER=gcc -DCMAKE_CXX_COMPILER=g++ \
    -DHTN_BUILD_TESTS=OFF -DHTN_WARNINGS_AS_ERRORS=ON
cmake --build "$build/linux" --target htncore -j
mkdir -p "$plugins/Linux/x86_64"
strip --strip-unneeded -o "$plugins/Linux/x86_64/libhtncore.so" "$build/linux/libhtncore.so"

if [[ -f "$ndk/build/cmake/android.toolchain.cmake" ]]; then
    # c++_static: libc++ is linked into libhtncore.so (its symbols hidden), so the APK needs no
    # libc++_shared.so that could clash with the one of another plugin.
    cmake -S "$native" -B "$build/android-arm64" -Wno-deprecated -DCMAKE_BUILD_TYPE=Release \
        -DCMAKE_TOOLCHAIN_FILE="$ndk/build/cmake/android.toolchain.cmake" -DANDROID_ABI=arm64-v8a \
        -DANDROID_PLATFORM=android-23 -DANDROID_STL=c++_static -DHTN_BUILD_TESTS=OFF -DHTN_WARNINGS_AS_ERRORS=ON
    cmake --build "$build/android-arm64" --target htncore -j
    mkdir -p "$plugins/Android/arm64-v8a"
    "$ndk/toolchains/llvm/prebuilt/linux-x86_64/bin/llvm-strip" --strip-unneeded \
        -o "$plugins/Android/arm64-v8a/libhtncore.so" "$build/android-arm64/libhtncore.so"
else
    echo "Android skipped: no NDK at $ndk (install the Android Build Support module with the NDK)" >&2
fi

if [[ -f "$emsdk/.emscripten" ]]; then
    export EM_CONFIG="$emsdk/.emscripten"
    "$emsdk/emscripten/emcmake" cmake -S "$native" -B "$build/webgl" -DCMAKE_BUILD_TYPE=Release \
        -DHTN_BUILD_SHARED=OFF -DHTN_BUILD_TESTS=OFF -DHTN_WARNINGS_AS_ERRORS=ON -DCMAKE_CXX_FLAGS=-fno-exceptions
    cmake --build "$build/webgl" --target htncore_static -j
    mkdir -p "$plugins/WebGL"
    cp "$build/webgl/libhtncore.a" "$plugins/WebGL/libhtncore.a"
else
    echo "WebGL skipped: no Emscripten at $emsdk (install the WebGL Build Support module)" >&2
fi

echo "Plugins written to $plugins"
