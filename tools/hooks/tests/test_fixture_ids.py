import unittest

import support  # noqa: F401

import fixture_ids


class FixtureIdsTests(unittest.TestCase):
    def test_IdDiffersFromFileName_IsReported(self):
        findings = fixture_ids.check("conformance/fixtures/01-key-door.json", '{"id": "01-other-name"}\n')
        self.assertEqual([str(f) for f in findings],
                         ["conformance/fixtures/01-key-door.json: fixture-ids: "
                          "id '01-other-name' differs from the file name '01-key-door'"])


if __name__ == "__main__":
    unittest.main()
