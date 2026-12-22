import unittest

import support

import commit_message


def problems(message):
    return [finding.problem for finding in commit_message.check("COMMIT_EDITMSG", message)]


class CommitMessageTests(unittest.TestCase):
    def test_ConventionalSubject_Passes(self):
        self.assertEqual(problems("feat(world): add WorldValue comparison semantics\n\n- body\n"), [])

    def test_UnknownType_Fails(self):
        self.assertIn("unknown type 'feature' (use feat, fix, docs, refactor, test, chore)",
                      problems("feature(world): add WorldValue\n"))

    def test_SubjectOver72_Fails(self):
        subject = "feat: " + "a" * 67
        self.assertIn("subject has 73 characters (at most 72)", problems(subject + "\n"))

    def test_MergeCommit_Passes(self):
        self.assertEqual(problems("Merge pull request #147 from someone/docs/adr-0002\n\nAccept the ADR\n"), [])

    def test_RevertCommit_Passes(self):
        message = 'Revert "feat(planner): order methods by the declared heuristic weight"\n\nThis reverts commit 0f32678.\n'
        self.assertEqual(problems(message), [])

    def test_AssistantTrailer_Fails(self):
        message = f"fix(planner): keep port order\n\n{support.CO_AUTHORED_BY} {support.ASSISTANT} <{support.VENDOR_ADDRESS}>\n"
        self.assertIn("co-author trailer naming an assistant", problems(message))


if __name__ == "__main__":
    unittest.main()
