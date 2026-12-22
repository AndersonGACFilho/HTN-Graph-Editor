"""native-tests: configures, builds and runs the native tests (CMake and CTest) in an ignored build folder."""

import argparse
import os
import shutil
import subprocess
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))

import hooklib  # noqa: E402

HOOK = "native-tests"


def main(argv):
    """Builds and tests ``--source`` in ``--build`` and returns the exit code."""
    hooklib.configure_output()
    parser = argparse.ArgumentParser(prog=HOOK)
    parser.add_argument("--source", default="native")
    parser.add_argument("--build", default=os.path.join("native", "build-pre-commit"),
                        help="build folder (ignored by /native/build*/)")
    parser.add_argument("files", nargs="*")
    args = parser.parse_args(argv)
    for tool in ("cmake", "ctest"):
        if shutil.which(tool) is None:
            return hooklib.tool_missing(HOOK, tool)
    if not os.path.isfile(os.path.join(args.source, "CMakeLists.txt")):
        print(f"{args.source}/CMakeLists.txt: {HOOK}: no CMakeLists.txt")
        return 1
    steps = (
        ("configure", ["cmake", "-S", args.source, "-B", args.build, "-DCMAKE_BUILD_TYPE=Debug",
                       "-DHTN_BUILD_TESTS=ON", "-DHTN_WARNINGS_AS_ERRORS=ON"]),
        ("build", ["cmake", "--build", args.build, "--parallel"]),
        ("test", ["ctest", "--test-dir", args.build, "--output-on-failure"]),
    )
    for name, command in steps:
        result = subprocess.run(command, capture_output=True, text=True, encoding="utf-8", errors="replace")
        if result.returncode != 0:
            print((result.stdout + result.stderr).rstrip())
            print(f"{args.build}: {HOOK}: {name} failed")
            return 1
    return 0


if __name__ == "__main__":
    sys.exit(main(sys.argv[1:]))
