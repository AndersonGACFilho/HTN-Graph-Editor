"""unity-meta: every Unity asset and folder has a .meta, no .meta is orphaned, no two share a GUID."""

import argparse
import os
import posixpath
import re
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))

import hooklib  # noqa: E402

HOOK = "unity-meta"
GUID_LINE = re.compile(r"^guid:\s*([0-9a-fA-F]{32})\s*$", re.MULTILINE)


def ignored_by_unity(name):
    """True for names Unity's asset database skips (hidden, trailing ``~``, ``cvs``, ``.tmp``)."""
    return name.startswith(".") or name.endswith("~") or name.lower() == "cvs" or name.lower().endswith(".tmp")


def _under(path, root):
    return path.startswith(root.rstrip("/") + "/")


def _visible(path, root):
    relative = path[len(root.rstrip("/")) + 1:]
    return not any(ignored_by_unity(part) for part in relative.split("/"))


def check(staged, indexed, guids, roots):
    """Returns the findings for ``staged`` paths given the ``indexed`` paths and ``{meta path: guid}``."""
    indexed = set(indexed)
    folders = set()
    for path in indexed:
        parent = posixpath.dirname(path)
        while parent:
            folders.add(parent)
            parent = posixpath.dirname(parent)
    findings = []
    reported = set()
    staged_metas = set()
    for path in sorted(staged):
        root = next((r for r in roots if _under(path, r)), None)
        if root is None or not _visible(path, root):
            continue
        if path.endswith(".meta"):
            staged_metas.add(path)
            target = path[:-len(".meta")]
            if target not in indexed and target not in folders:
                findings.append(hooklib.Finding(path, None, HOOK, f"orphan .meta: {target} does not exist"))
            continue
        candidate = path
        while candidate != root.rstrip("/") and _under(candidate, root):
            meta = candidate + ".meta"
            if meta not in indexed and meta not in reported:
                kind = "file" if candidate == path else "folder"
                findings.append(hooklib.Finding(candidate, None, HOOK, f"{kind} has no .meta"))
                reported.add(meta)
            candidate = posixpath.dirname(candidate)
    by_guid = {}
    for meta, guid in guids.items():
        by_guid.setdefault(guid.lower(), []).append(meta)
    for guid, metas in sorted(by_guid.items()):
        if len(metas) < 2:
            continue
        for meta in sorted(metas):
            if meta in staged_metas:
                others = ", ".join(m for m in sorted(metas) if m != meta)
                findings.append(hooklib.Finding(meta, None, HOOK, f"guid {guid} also used by {others}"))
    return findings


def read_guid(path):
    """Returns the ``guid`` of a .meta file, or ``None``."""
    text = hooklib.read_text(path)
    if text is None:
        return None
    match = GUID_LINE.search(text)
    return match.group(1) if match else None


def main(argv):
    """Checks the given files and returns the exit code."""
    hooklib.configure_output()
    parser = argparse.ArgumentParser(prog=HOOK)
    parser.add_argument("--root", action="append", required=True, help="a folder whose assets need .meta files")
    parser.add_argument("files", nargs="*")
    args = parser.parse_args(argv)
    roots = [root.rstrip("/") for root in args.root]
    listing = hooklib.git("ls-files", "-z", "--", *roots)
    indexed = [path for path in listing.split("\0") if path]
    guids = {}
    for path in indexed:
        if path.endswith(".meta"):
            guid = read_guid(path)
            if guid:
                guids[path] = guid
    staged = [path.replace(os.sep, "/") for path in args.files]
    return hooklib.report(check(staged, indexed, guids, roots))


if __name__ == "__main__":
    sys.exit(main(sys.argv[1:]))
