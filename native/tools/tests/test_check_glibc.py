import os
import sys
import unittest

sys.path.insert(0, os.path.dirname(os.path.dirname(os.path.abspath(__file__))))

import check_glibc  # noqa: E402

BINARY = "libhtncore.so"

# Captured from `LC_ALL=C readelf -d --dyn-syms -W libhtncore.so` (trimmed), then edited per case.
DYNAMIC = """
Dynamic section at offset 0x2dcc8 contains 27 entries:
  Tag        Type                         Name/Value
 0x0000000000000001 (NEEDED)             Shared library: [libm.so.6]
 0x0000000000000001 (NEEDED)             Shared library: [libc.so.6]
 0x0000000000000001 (NEEDED)             Shared library: [ld-linux-x86-64.so.2]
{extra}
 0x000000000000000e (SONAME)             Library soname: [libhtncore.so]
 0x000000000000000c (INIT)               0x4000
"""

SYMBOLS = """
Symbol table '.dynsym' contains 7 entries:
   Num:    Value          Size Type    Bind   Vis      Ndx Name
     0: 0000000000000000     0 NOTYPE  LOCAL  DEFAULT  UND
     1: 0000000000000000     0 FUNC    GLOBAL DEFAULT  UND memset@GLIBC_2.2.5 (2)
     2: 0000000000000000     0 FUNC    GLOBAL DEFAULT  UND pthread_cond_wait@GLIBC_2.3.2 (9)
     3: 0000000000000000     0 FUNC    GLOBAL DEFAULT  UND {symbol}@GLIBC_{version} (11)
     4: 0000000000000000     0 NOTYPE  WEAK   DEFAULT  UND __gmon_start__
     5: 00000000000062e0   248 FUNC    GLOBAL DEFAULT   12 htn_planner_tasks
     6: 00000000000054b0     6 FUNC    GLOBAL DEFAULT   12 htn_abi_version
"""


def readelf(symbol="memcpy", version="2.14", extra=""):
    return DYNAMIC.format(extra=extra) + SYMBOLS.format(symbol=symbol, version=version)


class CheckGlibcTests(unittest.TestCase):
    def test_SymbolAboveMax_IsReported(self):
        problems = check_glibc.check(BINARY, readelf(symbol="__isoc23_strtoul", version="2.38"), "2.28")
        self.assertEqual(len(problems), 1)

    def test_SymbolAtMax_Passes(self):
        problems = check_glibc.check(BINARY, readelf(symbol="pthread_mutex_lock", version="2.28"), "2.28")
        self.assertEqual(problems, [])

    def test_LibstdcxxDependency_IsReported(self):
        extra = " 0x0000000000000001 (NEEDED)             Shared library: [libstdc++.so.6]"
        problems = check_glibc.check(BINARY, readelf(extra=extra), "2.28")
        self.assertEqual(problems, ["libhtncore.so: unexpected dependency libstdc++.so.6"])

    def test_OnlyAllowedDependencies_Passes(self):
        extra = "\n".join(f" 0x0000000000000001 (NEEDED)             Shared library: [{name}]"
                          for name in ("libdl.so.2", "libpthread.so.0", "librt.so.1"))
        problems = check_glibc.check(BINARY, readelf(extra=extra), "2.28")
        self.assertEqual(problems, [])

    def test_ReportNamesSymbol(self):
        problems = check_glibc.check(BINARY, readelf(symbol="_dl_find_object", version="2.35"), "2.28")
        self.assertEqual(problems, ["libhtncore.so: GLIBC_2.35 required by _dl_find_object exceeds 2.28"])


if __name__ == "__main__":
    unittest.main()
