"""Tests of unreal/Tools/sync_native.py over a temporary repository."""

import contextlib
import io
import os
import sys
import tempfile
import unittest

sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)), ".."))

import sync_native  # noqa: E402

MODULE = os.path.join("unreal", "Plugins", "HtnGraph", "Source", "HtnGraphNative")


def write(root, relative, content):
    path = os.path.join(root, *relative.split("/"))
    os.makedirs(os.path.dirname(path), exist_ok=True)
    with open(path, "w", encoding="utf-8") as handle:
        handle.write(content)


class SyncNativeTests(unittest.TestCase):
    def setUp(self):
        self.temporary = tempfile.TemporaryDirectory()
        self.root = self.temporary.name
        write(self.root, "native/core/include/htn/value.hpp", "// value\n")
        write(self.root, "native/core/src/value.cpp", "// source\n")
        write(self.root, "native/core/src/tables.inc", "// tables\n")
        write(self.root, "native/.clang-format", "BasedOnStyle: Google\n")
        write(self.root, MODULE.replace(os.sep, "/") + "/HtnGraphNative.Build.cs", "// rules\n")

    def tearDown(self):
        self.temporary.cleanup()

    def run_main(self, *arguments):
        output = io.StringIO()
        with contextlib.redirect_stdout(output):
            code = sync_native.main([*arguments, "--repository", self.root])
        return code, output.getvalue()

    def test_check_before_sync_fails_listing_missing_files(self):
        code, output = self.run_main("--check")
        self.assertEqual((code, output.count(": missing")), (1, 4))

    def test_check_after_sync_passes(self):
        self.run_main()
        self.assertEqual(self.run_main("--check"), (0, ""))

    def test_sync_maps_include_to_public_and_src_to_private(self):
        self.run_main()
        module = os.path.join(self.root, MODULE)
        found = sorted(sync_native.actual_files(self.root))
        self.assertEqual(found, [".clang-format", "Private/tables.inc", "Private/value.cpp", "Public/htn/value.hpp"])
        self.assertTrue(os.path.isfile(os.path.join(module, "HtnGraphNative.Build.cs")))

    def test_check_modified_copy_fails_naming_the_file(self):
        self.run_main()
        write(self.root, MODULE.replace(os.sep, "/") + "/Private/value.cpp", "// edited by hand\n")
        code, output = self.run_main("--check")
        self.assertEqual(code, 1)
        self.assertIn("HtnGraphNative/Private/value.cpp: differs", output)

    def test_check_extra_file_fails(self):
        self.run_main()
        write(self.root, MODULE.replace(os.sep, "/") + "/Private/extra.cpp", "// not in native/core\n")
        code, output = self.run_main("--check")
        self.assertEqual(code, 1)
        self.assertIn("HtnGraphNative/Private/extra.cpp: not in native/core", output)

    def test_sync_deletes_files_removed_from_core(self):
        self.run_main()
        os.remove(os.path.join(self.root, "native", "core", "src", "tables.inc"))
        self.run_main()
        self.assertNotIn("Private/tables.inc", sync_native.actual_files(self.root))

    def test_check_never_reports_the_build_rules(self):
        self.run_main()
        write(self.root, MODULE.replace(os.sep, "/") + "/HtnGraphNative.Build.cs", "// changed rules\n")
        self.assertEqual(self.run_main("--check")[0], 0)


if __name__ == "__main__":
    unittest.main()
