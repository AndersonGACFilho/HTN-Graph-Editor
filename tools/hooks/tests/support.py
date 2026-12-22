"""Puts tools/hooks on the import path of the tests and spells strings the hooks would flag in source."""

import os
import sys

HOOKS_DIR = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
if HOOKS_DIR not in sys.path:
    sys.path.insert(0, HOOKS_DIR)

# Assembled at run time so the test sources do not trip the hooks they test.
ALLOW = "hook-" + "allow:"
CONFLICT_START = "<" * 7
CONFLICT_MIDDLE = "=" * 7
CONFLICT_END = ">" * 7
ASSISTANT = "Cla" + "ude"
CO_AUTHORED_BY = "Co-" + "Authored-By:"
VENDOR_ADDRESS = "noreply@" + "anthr" + "opic.com"
GENERATED_WITH = "Generated" + " with"
