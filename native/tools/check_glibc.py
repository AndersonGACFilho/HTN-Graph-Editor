#!/usr/bin/env python3
"""Checks that a Linux binary loads on glibc <max>: no GLIBC_x.y symbol version above it and no shared
library outside glibc's own (no libstdc++.so.6, no libgcc_s.so.1).

Usage: check_glibc.py <binary> [<binary> ...] --max 2.28
Reads ``readelf -d --dyn-syms -W`` (binutils, C locale). Python 3, standard library only.
Exit code 0 when every binary passes, 1 otherwise.
"""

import argparse
import os
import re
import shutil
import subprocess
import sys

PROG = "check_glibc.py"
# glibc's own libraries and the dynamic loaders of the Linux targets: everything a binary built in
# manylinux may need from the system.
ALLOWED_LIBRARIES = frozenset({"libc.so.6", "libm.so.6", "libdl.so.2", "libpthread.so.0", "librt.so.1"})
DYNAMIC_LOADER = re.compile(r"^ld-linux(-[a-z0-9_-]+)?\.so\.[0-9]+$")
NEEDED = re.compile(r"\(NEEDED\)\s+Shared library: \[(?P<soname>[^\]]+)\]")
# A .dynsym row: "  31: 0000000000000000  0 FUNC  GLOBAL DEFAULT  UND name@GLIBC_2.38 (11)".
SYMBOL = re.compile(r"^\s*\d+:\s+[0-9a-fA-F]+\s+\d+\s+\S+\s+\S+\s+\S+\s+(?P<ndx>\S+)\s+"
                    r"(?P<name>[^@\s]+)@{1,2}GLIBC_(?P<version>[0-9A-Za-z_.]+)")
VERSION = re.compile(r"^[0-9]+(\.[0-9]+)*$")


def parse_version(text):
    """Returns ``"2.3.2"`` as ``(2, 3, 2)``, or ``None`` for a non-numeric version (``PRIVATE``)."""
    if not VERSION.match(text):
        return None
    return tuple(int(part) for part in text.split("."))


def parse(readelf_text):
    """Returns ``(needed, symbols)``: the NEEDED sonames and the ``(symbol, version)`` pairs the
    binary imports from glibc (undefined symbols only), both in readelf order."""
    needed = []
    symbols = []
    for line in readelf_text.splitlines():
        match = NEEDED.search(line)
        if match:
            needed.append(match.group("soname"))
            continue
        match = SYMBOL.match(line)
        if match and match.group("ndx") == "UND":
            symbols.append((match.group("name"), match.group("version")))
    return needed, symbols


def check(binary, readelf_text, maximum):
    """Returns the problem lines of one binary, given its readelf output and the maximum version text."""
    limit = parse_version(maximum)
    needed, symbols = parse(readelf_text)
    problems = []
    for name, version in symbols:
        parsed = parse_version(version)
        if parsed is None or parsed > limit:
            problems.append(f"{binary}: GLIBC_{version} required by {name} exceeds {maximum}")
    for soname in needed:
        if soname not in ALLOWED_LIBRARIES and not DYNAMIC_LOADER.match(soname):
            problems.append(f"{binary}: unexpected dependency {soname}")
    return problems


def read_elf(binary):
    """Returns the readelf output of ``binary`` in the C locale; raises ``RuntimeError`` on failure."""
    environment = dict(os.environ, LC_ALL="C")
    result = subprocess.run(["readelf", "-d", "--dyn-syms", "-W", binary], capture_output=True, text=True,
                            encoding="utf-8", errors="replace", env=environment)
    if result.returncode != 0:
        raise RuntimeError(f"{binary}: readelf failed: {result.stderr.strip()}")
    return result.stdout


def main(argv):
    """Checks every binary in ``argv`` and returns the exit code."""
    parser = argparse.ArgumentParser(prog=PROG)
    parser.add_argument("binaries", nargs="+", metavar="binary")
    parser.add_argument("--max", required=True, help="highest glibc version allowed, e.g. 2.28")
    args = parser.parse_args(argv)
    if parse_version(args.max) is None:
        parser.error(f"--max {args.max}: expected a version such as 2.28")
    if shutil.which("readelf") is None:
        print(f"{PROG}: readelf not found")
        return 1
    problems = []
    for binary in args.binaries:
        try:
            problems.extend(check(binary, read_elf(binary), args.max))
        except RuntimeError as error:
            problems.append(str(error))
    for problem in problems:
        print(problem)
    return 1 if problems else 0


if __name__ == "__main__":
    sys.exit(main(sys.argv[1:]))
