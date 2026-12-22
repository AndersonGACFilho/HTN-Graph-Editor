#!/usr/bin/env bash
# Builds the Linux x86_64 release of the native core inside the manylinux_2_28 container
# (AlmaLinux 8, glibc 2.28, gcc-toolset), so the plugin loads on glibc 2.28 and newer: Steam Linux
# Runtime 3.0 "sniper", Ubuntu 20.04+, Debian 11+, RHEL 8+. Release, warnings as errors, libstdc++
# and libgcc linked statically, stripped, written to the Unity plugin path by default.
# The repository is mounted read-only; only the output folder (and the tests folder) is writable.
# The container runs as the invoking user, without network, and never pulls: pull the pinned image
# once with `podman pull <image>` (or docker).
# Usage: native/tools/build_linux_release.sh [--output <file.so>] [--tests <folder>]
#   --tests <folder>  also builds htn_tests, runs it in the container and copies it to <folder>.
set -euo pipefail

image="quay.io/pypa/manylinux_2_28_x86_64@sha256:70ef1f19865cfe172f19bc340a8937d119f29a00822803ae3f1880a6e5ae4de7"
root="$(cd "$(dirname "${BASH_SOURCE[0]}")/../.." && pwd)"
output="$root/unity/Packages/com.andersongacfilho.htn-graph/Plugins/Linux/x86_64/libhtncore.so"
tests=""

while [[ $# -gt 0 ]]; do
    case "$1" in
        --output)
            output="$2"
            shift 2
            ;;
        --tests)
            tests="$2"
            shift 2
            ;;
        *)
            echo "usage: $0 [--output <file.so>] [--tests <folder>]" >&2
            exit 2
            ;;
    esac
done

if command -v podman > /dev/null 2>&1; then
    engine=podman
    user_args=(--userns=keep-id)
elif command -v docker > /dev/null 2>&1; then
    engine=docker
    user_args=(--user "$(id -u):$(id -g)")
else
    echo "build_linux_release.sh: podman or docker not found"
    exit 1
fi

mkdir -p "$(dirname "$output")"
out_dir="$(cd "$(dirname "$output")" && pwd)"
out_name="$(basename "$output")"
mounts=(-v "$root:/src:ro" -v "$out_dir:/out")
build_tests=OFF
targets="htncore"
if [[ -n "$tests" ]]; then
    mkdir -p "$tests"
    mounts+=(-v "$(cd "$tests" && pwd):/tests")
    build_tests=ON
    targets="htncore htn_tests"
fi

# gcc and g++ explicitly: the static libstdc++ link options of htncore apply to gcc only
# (native/CMakeLists.txt). htn_tests links libstdc++ and libgcc statically too, so it runs anywhere
# the plugin loads (for example inside the Steam Linux Runtime).
script='set -euo pipefail
gcc --version | head -n 1
cmake -S /src/native -B /tmp/build -DCMAKE_BUILD_TYPE=Release -DCMAKE_C_COMPILER=gcc \
    -DCMAKE_CXX_COMPILER=g++ -DHTN_BUILD_TESTS="$BUILD_TESTS" -DHTN_WARNINGS_AS_ERRORS=ON \
    "-DCMAKE_EXE_LINKER_FLAGS=-static-libstdc++ -static-libgcc"
cmake --build /tmp/build --target $TARGETS -j
strip --strip-unneeded -o "/out/$OUT_NAME" /tmp/build/libhtncore.so
python3 -I /src/native/tools/check_glibc.py "/out/$OUT_NAME" --max 2.28
if [[ "$BUILD_TESTS" == ON ]]; then
    python3 -I /src/native/tools/check_glibc.py /tmp/build/htn_tests --max 2.28
    /tmp/build/htn_tests
    cp /tmp/build/htn_tests /tests/htn_tests
fi'

# label=disable: no SELinux relabeling of the repository on hosts that enforce it.
"$engine" run --rm --pull=never --network=none --security-opt label=disable "${user_args[@]}" "${mounts[@]}" \
    -e BUILD_TESTS="$build_tests" -e TARGETS="$targets" -e OUT_NAME="$out_name" \
    "$image" bash -c "$script"

echo "Linux plugin written to $output"
