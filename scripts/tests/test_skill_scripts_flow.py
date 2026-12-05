"""Full-flow test of every skill write script against the local Knowledge Base MCP.

Runs all 14 scripts under scripts/skill/ on one temporary skill, the way an
agent runs them, and checks each step with an authenticated REST read. The
skill is deleted by skill/delete.py at the end, or by the cleanup when a step
fails. Needs the API on localhost:5231, KB_API_KEY, and a Claude Code or Codex
session.

Run from the repository root:
    python -m unittest -f scripts/tests/test_skill_scripts_flow.py
"""

from __future__ import annotations

import json
import os
import subprocess
import sys
import tempfile
import unittest
import uuid
from pathlib import Path

SCRIPTS_DIRECTORY = Path(__file__).resolve().parents[1]
sys.path.insert(0, str(SCRIPTS_DIRECTORY))

import kb_mcp  # noqa: E402

SKILL_SCRIPTS = SCRIPTS_DIRECTORY / "skill"
SESSION_VARIABLES = ("CLAUDE_CODE_SESSION_ID", "CODEX_THREAD_ID", "CODEX_SESSION_ID")


class SkillScriptsFlowTests(unittest.TestCase):
    def setUp(self) -> None:
        if not os.environ.get("KB_API_KEY", "").strip():
            self.fail("KB_API_KEY must be set to run the full-flow test.")
        if not any(os.environ.get(name, "").strip() for name in SESSION_VARIABLES):
            self.fail("A Claude Code or Codex session must be set to run the full-flow test.")
        directory = tempfile.TemporaryDirectory()
        self.addCleanup(directory.cleanup)
        self.directory = Path(directory.name)
        self.skill_id: str | None = None
        self.addCleanup(self.remove_skill_left_behind)

    def remove_skill_left_behind(self) -> None:
        if self.skill_id and not self.skill()["isDeleted"]:
            kb_mcp.call_tool("skill_delete", {"skillId": self.skill_id})

    def write(self, name: str, text: str) -> str:
        path = self.directory / name
        path.write_text(text, encoding="utf-8")
        return str(path)

    def run_script(self, script: str, *arguments: str) -> object:
        completed = subprocess.run(
            [sys.executable, str(SKILL_SCRIPTS / script), *arguments],
            capture_output=True, text=True, encoding="utf-8", timeout=120,
        )
        self.assertEqual(0, completed.returncode, f"{script} failed: {completed.stderr}")
        return json.loads(completed.stdout)

    def skill(self) -> dict:
        return kb_mcp.rest_get(f"/api/skills/{self.skill_id}")

    def test_every_skill_script_against_one_skill(self) -> None:
        name = f"kb-scripts-flow-{uuid.uuid4().hex[:12]}"
        skill_file = self.write("SKILL.md", f"---\nname: {name}\ndescription: Flow test skill\ntags: [flow, test]\n---\n\n# Body\n")
        reference_file = self.write("first.md", "# First reference\n")

        created = self.run_script("add.py", skill_file, "--reference", f"references/first.md={reference_file}")
        self.skill_id = created["skillId"]
        skill = self.skill()
        self.assertEqual((name, "Flow test skill", ["flow", "test"], "# Body"),
                         (skill["name"], skill["description"], skill["tags"], skill["content"]))
        self.assertEqual("# First reference\n", skill["references"]["references/first.md"]["content"])

        self.run_script("update.py", self.skill_id, "--description", "Changed description")
        skill = self.skill()
        self.assertEqual(("Changed description", "# Body", ["flow", "test"]),
                         (skill["description"], skill["content"], skill["tags"]))

        self.run_script("append.py", self.skill_id, self.write("tail.md", "\n\nTail\n"))
        self.run_script("prepend.py", self.skill_id, self.write("head.md", "Head\n\n\n"))
        self.assertEqual("Head\n\n# Body\n\nTail\n", self.skill()["content"])

        self.run_script("use_scenarios/set.py", self.skill_id, "Testing scripts", "Second scenario")
        self.assertEqual(["Testing scripts", "Second scenario"], self.skill()["useScenarios"])
        self.run_script("use_scenarios/set.py", self.skill_id, "--clear")
        self.assertEqual([], self.skill()["useScenarios"])

        guide = "references/guide.md"
        self.run_script("reference/add.py", self.skill_id, self.write("guide.md", "Guide\n"), "--load-automatically")
        self.run_script("reference/update.py", self.skill_id, guide, self.write("new.md", "New guide\n"))
        self.run_script("reference/append.py", self.skill_id, guide, self.write("ref-tail.md", "Ref tail\n"))
        self.run_script("reference/prepend.py", self.skill_id, guide, self.write("ref-head.md", "Ref head\n"))
        self.assertEqual({"content": "Ref head\n\nNew guide\n\nRef tail\n", "loadAutomatically": True},
                         self.skill()["references"][guide])
        self.run_script("reference/auto_load_update.py", self.skill_id, guide, "--off")
        self.assertFalse(self.skill()["references"][guide]["loadAutomatically"])

        attachment = self.run_script("attachment/add.py", self.skill_id, self.write("notes.txt", "attached"))
        attachment_id = attachment["attachment"]["id"]
        self.assertEqual("text/plain", self.skill()["attachments"][attachment_id]["fileType"])
        self.run_script("attachment/delete.py", self.skill_id, attachment_id)
        self.assertNotIn(attachment_id, self.skill()["attachments"])

        self.run_script("reference/delete.py", self.skill_id, guide)
        self.assertEqual(["references/first.md"], list(self.skill()["references"]))

        self.run_script("delete.py", self.skill_id)
        self.assertTrue(self.skill()["isDeleted"])


if __name__ == "__main__":
    unittest.main()
