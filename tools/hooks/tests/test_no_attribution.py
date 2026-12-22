import unittest

import support

import no_attribution


def problems(text):
    return [finding.problem for finding in no_attribution.check("NOTES.md", text)]


class NoAttributionTests(unittest.TestCase):
    def test_CoAuthoredByAssistant_IsReported(self):
        trailer = f"{support.CO_AUTHORED_BY} {support.ASSISTANT} <{support.VENDOR_ADDRESS}>\n"
        self.assertIn("co-author trailer naming an assistant", problems(trailer))

    def test_GeneratedWith_IsReported(self):
        self.assertIn("generated-with attribution", problems(f"{support.GENERATED_WITH} a tool\n"))

    def test_GameAi_IsAllowed(self):
        self.assertEqual(problems("The game AI uses an AI director, RL policies and LLM authoring.\n"), [])


if __name__ == "__main__":
    unittest.main()
