"""Copies the native core into the Unreal module HtnGraphNative, or checks that the copy is current.

UBT compiles only files under a module folder and a plugin must be self-contained, so
unreal/Plugins/HtnGraph/Source/HtnGraphNative/ holds a byte-identical copy of native/core (headers
under Public/, sources under Private/) and of native/.clang-format. The copy is never edited by
hand: change native/core and run this script.

    python3 unreal/Tools/sync_native.py           writes the copy (adds, replaces, deletes files)
    python3 unreal/Tools/sync_native.py --check   exits 1 and lists the differing files

Standard library only; no symbolic links (they break Windows checkouts).
"""

import argparse
import os
import sys

REPOSITORY = os.path.abspath(os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", ".."))
CORE = os.path.join("native", "core")
MODULE = os.path.join("unreal", "Plugins", "HtnGraph", "Source", "HtnGraphNative")

# (source folder relative to the repository, destination folder relative to the module)
FOLDERS = [
    (os.path.join(CORE, "include"), "Public"),
    (os.path.join(CORE, "src"), "Private"),
]
# Single files copied as they are: the core's clang-format style, so the copy is checked like the original.
FILES = [
    (os.path.join("native", ".clang-format"), ".clang-format"),
]
# Files of the module written by hand, never compared or deleted.
HAND_WRITTEN = {"HtnGraphNative.Build.cs"}


def _walk(root):
    """Relative paths ('/' separators) of every file under root, sorted."""
    paths = []
    if not os.path.isdir(root):
        return paths
    for folder, _, names in os.walk(root):
        for name in names:
            full = os.path.join(folder, name)
            paths.append(os.path.relpath(full, root).replace(os.sep, "/"))
    return sorted(paths)


def expected_files(repository):
    """Maps each file the module must hold (relative to the module, '/' separators) to its source path."""
    expected = {}
    for source, destination in FOLDERS:
        source_root = os.path.join(repository, source)
        for relative in _walk(source_root):
            expected[destination + "/" + relative] = os.path.join(source_root, *relative.split("/"))
    for source, destination in FILES:
        expected[destination] = os.path.join(repository, source)
    return expected


def actual_files(repository):
    """Relative paths of the files the module holds, hand-written files excluded."""
    return [path for path in _walk(os.path.join(repository, MODULE)) if path not in HAND_WRITTEN]


def _read(path):
    with open(path, "rb") as handle:
        return handle.read()


def differences(repository):
    """Returns (path, problem) pairs, sorted by path: 'differs', 'missing' or 'not in native/core'."""
    module = os.path.join(repository, MODULE)
    expected = expected_files(repository)
    found = set(actual_files(repository))
    problems = []
    for relative, source in expected.items():
        target = os.path.join(module, *relative.split("/"))
        if relative not in found:
            problems.append((relative, "missing"))
        elif os.path.islink(target) or _read(target) != _read(source):
            problems.append((relative, "differs"))
    for relative in found - set(expected):
        problems.append((relative, "not in native/core"))
    return sorted(problems)


def sync(repository):
    """Writes the copy: adds and replaces files, deletes files that native/core no longer has. Returns the changes."""
    module = os.path.join(repository, MODULE)
    changes = differences(repository)
    expected = expected_files(repository)
    for relative, problem in changes:
        target = os.path.join(module, *relative.split("/"))
        if problem == "not in native/core":
            os.remove(target)
            continue
        if os.path.islink(target):
            os.remove(target)
        os.makedirs(os.path.dirname(target), exist_ok=True)
        with open(target, "wb") as handle:
            handle.write(_read(expected[relative]))
    for folder, subfolders, names in os.walk(module, topdown=False):
        if folder != module and not subfolders and not names:
            os.rmdir(folder)
    return changes


def main(argv):
    """Runs the sync or the check; returns the exit code."""
    parser = argparse.ArgumentParser(prog="sync_native.py", description=__doc__.splitlines()[0])
    parser.add_argument("--check", action="store_true", help="only report differences; exit 1 when there are any")
    parser.add_argument("--repository", default=REPOSITORY, help=argparse.SUPPRESS)
    args = parser.parse_args(argv)
    prefix = MODULE.replace(os.sep, "/")
    if args.check:
        problems = differences(args.repository)
        for relative, problem in problems:
            print(f"{prefix}/{relative}: {problem}")
        if problems:
            print("sync_native.py: the copy differs from native/core; run python3 unreal/Tools/sync_native.py")
            return 1
        return 0
    for relative, problem in sync(args.repository):
        action = "deleted" if problem == "not in native/core" else "written"
        print(f"{prefix}/{relative}: {action}")
    return 0


if __name__ == "__main__":
    sys.exit(main(sys.argv[1:]))
