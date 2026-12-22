"""unreal-mutable-statics: runs unreal/Tools/check_no_mutable_statics.sh and reports in the hook format."""

import os
import re
import shutil
import subprocess
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))

import hooklib  # noqa: E402

HOOK = "unreal-mutable-statics"
SCRIPT = os.path.join("unreal", "Tools", "check_no_mutable_statics.sh")
SCRIPT_LINE = re.compile(r"^(?P<path>[^:]+):(?P<line>\d+): (?P<problem>.+)$")


def parse_output(output):
    """Turns the script's ``file:line: mutable static`` lines (relative to unreal/) into findings."""
    findings = []
    for line in output.splitlines():
        match = SCRIPT_LINE.match(line.strip())
        if match:
            findings.append(hooklib.Finding("unreal/" + match.group("path"), int(match.group("line")), HOOK,
                                            match.group("problem")))
    return findings


def main(argv):
    """Runs the script once and returns the exit code (the staged files only trigger it)."""
    hooklib.configure_output()
    bash = shutil.which("bash")
    if bash is None:
        return hooklib.tool_missing(HOOK, "bash")
    result = subprocess.run([bash, SCRIPT], capture_output=True, text=True, encoding="utf-8", errors="replace")
    if result.returncode == 0:
        return 0
    findings = parse_output(result.stdout)
    if not findings:
        print(f"{HOOK}: {(result.stdout + result.stderr).strip()}")
        return 1
    return hooklib.report(findings)


if __name__ == "__main__":
    sys.exit(main(sys.argv[1:]))
