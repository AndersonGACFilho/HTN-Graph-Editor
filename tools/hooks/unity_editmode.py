"""unity-editmode (manual stage): runs the EditMode suite headless with the editor named by UNITY_EDITOR."""

import argparse
import os
import shutil
import subprocess
import sys
import tempfile
import xml.etree.ElementTree as ElementTree

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))

import hooklib  # noqa: E402

HOOK = "unity-editmode"


def editor_is_open(lockfile):
    """True when another process holds ``Temp/UnityLockfile`` (the editor has the project open)."""
    if not os.path.exists(lockfile):
        return False
    try:
        handle = open(lockfile, "a+b")
    except OSError:
        return True
    try:
        if os.name == "nt":
            import msvcrt
            try:
                msvcrt.locking(handle.fileno(), msvcrt.LK_NBLCK, 1)
                msvcrt.locking(handle.fileno(), msvcrt.LK_UNLCK, 1)
            except OSError:
                return True
            return False
        import fcntl
        for lock, unlock in ((fcntl.flock, fcntl.flock), (fcntl.lockf, fcntl.lockf)):
            try:
                lock(handle.fileno(), fcntl.LOCK_EX | fcntl.LOCK_NB)
                unlock(handle.fileno(), fcntl.LOCK_UN)
            except OSError:
                return True
        return False
    finally:
        handle.close()


def failed_tests(results_path):
    """Returns the full names of the failed test cases in a NUnit 3 results file."""
    tree = ElementTree.parse(results_path)
    return [case.get("fullname") or case.get("name") or "?" for case in tree.iter("test-case")
            if case.get("result") == "Failed"]


def main(argv):
    """Runs the suite and returns the exit code."""
    hooklib.configure_output()
    parser = argparse.ArgumentParser(prog=HOOK)
    parser.add_argument("--project", default="unity")
    parser.add_argument("files", nargs="*")
    args = parser.parse_args(argv)
    editor = os.environ.get("UNITY_EDITOR")
    if not editor:
        print(f"{HOOK}: UNITY_EDITOR not set (path of the Unity editor executable)")
        return 1
    if shutil.which(editor) is None:
        return hooklib.tool_missing(HOOK, editor)
    if editor_is_open(os.path.join(args.project, "Temp", "UnityLockfile")):
        print(f"{HOOK}: Close the Unity editor first")
        return 1
    with tempfile.TemporaryDirectory(prefix="htn-editmode-") as folder:
        results = os.path.join(folder, "editmode-results.xml")
        log = os.path.join(folder, "editmode.log")
        command = [editor, "-batchmode", "-nographics", "-projectPath", args.project, "-runTests",
                   "-testPlatform", "EditMode", "-testResults", results, "-logFile", log]
        code = subprocess.run(command).returncode
        if not os.path.exists(results):
            print(f"{HOOK}: Unity exited with {code} and wrote no test results")
            if os.path.exists(log):
                with open(log, encoding="utf-8", errors="replace") as handle:
                    print("".join(handle.readlines()[-40:]).rstrip())
            return 1
        failures = failed_tests(results)
    for name in failures:
        print(f"{args.project}: {HOOK}: {name} failed")
    if code != 0 and not failures:
        print(f"{HOOK}: Unity exited with {code}")
    return 1 if failures or code != 0 else 0


if __name__ == "__main__":
    sys.exit(main(sys.argv[1:]))
