import unittest

import support

import hardcoded_secrets

GITHUB_TOKEN = "gh" + "p_" + "A1b2C3d4E5" * 4
PRIVATE_KEY = "-----BEGIN " + "RSA PRIVATE KEY-----"
SAMPLE_VALUE = "correct-" + "horse-battery"
ASSIGNMENT_LINE = "db_pass" + 'word = "' + SAMPLE_VALUE + '"'


def problems(text):
    return [finding.problem for finding in hardcoded_secrets.check("settings.py", text)]


class HardcodedSecretsTests(unittest.TestCase):
    def test_GithubToken_IsReported(self):
        self.assertIn("GitHub token", problems(f"token: {GITHUB_TOKEN}\n"))

    def test_PrivateKeyBlock_IsReported(self):
        self.assertIn("private key block", problems(PRIVATE_KEY + "\nMIIE\n"))

    def test_PasswordAssignment_IsReported(self):
        self.assertIn("secret assigned to a literal", problems(ASSIGNMENT_LINE + "\n"))

    def test_Finding_DoesNotPrintValue(self):
        output = "\n".join(str(f) for f in hardcoded_secrets.check("settings.py", ASSIGNMENT_LINE + "\n"))
        self.assertNotIn(SAMPLE_VALUE, output)

    def test_AllowMarkerWithReason_Suppresses(self):
        line = f"{ASSIGNMENT_LINE}  # {support.ALLOW} hardcoded-secrets documented sample value\n"
        self.assertEqual(problems(line), [])


if __name__ == "__main__":
    unittest.main()
