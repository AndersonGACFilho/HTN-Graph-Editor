#!/usr/bin/env bash
# Builds libhtnspike.so and the native benchmark. Usage: ./build.sh [g++|clang++]
set -euo pipefail
cd "$(dirname "$0")"
CXX="${1:-g++}"
FLAGS="-std=c++20 -O2 -fPIC -fvisibility=hidden -Wall -Wextra -Wpedantic"
start=$(date +%s%N)
"$CXX" $FLAGS -shared -o libhtnspike.so htnspike.cpp
end=$(date +%s%N)
echo "libhtnspike.so built with $CXX in $(( (end - start) / 1000000 )) ms ($(stat -c %s libhtnspike.so) bytes)"
"$CXX" -std=c++20 -O2 -Wall -Wextra -o bench_native bench_native.cpp -L. -lhtnspike -Wl,-rpath,'$ORIGIN'
echo "bench_native built"
