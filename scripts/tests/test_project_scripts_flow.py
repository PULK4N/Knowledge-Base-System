"""Full-flow test of every project write script against the local Knowledge Base MCP.

Creates a temporary project with project/create.py and runs every script under
scripts/project/ and the project-management scripts under scripts/policy/project/
on it, the way an agent runs them. A temporary topic and skill are made for the
link steps. Every step is checked with an authenticated REST read, and the
cleanup removes whatever a failed step leaves behind. Needs the API on
localhost:5231, KB_API_KEY, and a Claude Code or Codex session.

The project read is a projection that catches up shortly after each write, so
every check waits up to EVENTUAL_SECONDS for the expected state.

Run from the repository root:
    python -m unittest -f scripts/tests/test_project_scripts_flow.py
"""

from __future__ import annotations

import json
import os
import subprocess
import sys
import tempfile
import time
import unittest
import uuid
from pathlib import Path

SCRIPTS_DIRECTORY = Path(__file__).resolve().parents[1]
sys.path.insert(0, str(SCRIPTS_DIRECTORY))

import kb_mcp  # noqa: E402

SESSION_VARIABLES = ("CLAUDE_CODE_SESSION_ID", "CODEX_THREAD_ID", "CODEX_SESSION_ID")
EVENTUAL_SECONDS = 15.0


class ProjectScriptsFlowTests(unittest.TestCase):
    def setUp(self) -> None:
        if not os.environ.get("KB_API_KEY", "").strip():
            self.fail("KB_API_KEY must be set to run the full-flow test.")
        if not any(os.environ.get(name, "").strip() for name in SESSION_VARIABLES):
            self.fail("A Claude Code or Codex session must be set to run the full-flow test.")
        directory = tempfile.TemporaryDirectory()
        self.addCleanup(directory.cleanup)
        self.directory = Path(directory.name)
        self.suffix = uuid.uuid4().hex[:10]

    def write(self, name: str, text: str) -> str:
        path = self.directory / name
        path.write_text(text, encoding="utf-8")
        return str(path)

    def run_script(self, script: str, *arguments: str) -> object:
        completed = subprocess.run(
            [sys.executable, str(SCRIPTS_DIRECTORY / script), *arguments],
            capture_output=True, text=True, encoding="utf-8", timeout=120,
        )
        self.assertEqual(0, completed.returncode, f"{script} failed: {completed.stderr}")
        return json.loads(completed.stdout)

    def remove_quietly(self, tool: str, arguments: dict[str, object]) -> None:
        try:
            kb_mcp.call_tool(tool, arguments)
        except kb_mcp.KbMcpError:
            pass

    def project(self) -> dict:
        return kb_mcp.rest_get(f"/api/policies/projects/{self.project_id}")

    def eventually(self, check) -> None:
        """Retries a check that reads the project until it passes or EVENTUAL_SECONDS run out."""
        deadline = time.monotonic() + EVENTUAL_SECONDS
        while True:
            try:
                check()
                return
            except (AssertionError, StopIteration, KeyError):
                if time.monotonic() > deadline:
                    raise
                time.sleep(0.5)

    def test_every_project_script_against_one_project(self) -> None:
        repository = str(self.directory.resolve() / "repo-a")
        created = self.run_script("project/create.py", f"kb-scripts flow project {self.suffix}",
                                  "--description", "Flow test project", "--repository", repository)
        self.project_id = created["projectId"]
        self.addCleanup(self.remove_quietly, "policy_project_delete", {"projectId": self.project_id})
        self.eventually(lambda: self.assertEqual([repository], self.project()["repositoryPaths"]))

        self.run_script("policy/project/update.py", self.project_id, "--description", "Changed flow test project")
        project = self.project()
        self.assertEqual((f"kb-scripts flow project {self.suffix}", "Changed flow test project"),
                         (project["projectName"], project["projectDescription"]))
        second_repository = str(self.directory.resolve() / "repo-b")
        self.run_script("policy/project/repository/add.py", self.project_id, second_repository)
        self.eventually(lambda: self.assertEqual(sorted([repository, second_repository]), sorted(self.project()["repositoryPaths"])))

        topic = f"kb-scripts flow topic {self.suffix}"
        kb_mcp.call_tool("policy_topic_create", {"topicName": topic, "description": "Flow test topic"})
        self.addCleanup(self.remove_quietly, "policy_topic_remove", {"topicName": topic})
        self.run_script("policy/project/topic/add.py", self.project_id, topic)
        self.eventually(lambda: self.assertIn(topic, self.project()["topicNames"]))
        self.run_script("policy/project/topic/remove.py", self.project_id, topic)
        self.eventually(lambda: self.assertNotIn(topic, self.project()["topicNames"]))

        note = self.run_script("project/proposal_note/add.py", self.project_id, self.write("idea.md", "# Idea\nFirst idea.\n"))
        note_id = note.get("noteId") or note.get("proposalNoteId") or note.get("id")

        def saved_note() -> tuple[str, str]:
            item = next(item for item in self.project()["proposalNotes"] if str(item["noteId"]) == note_id)
            return item["title"], item["content"]

        # Each read-modify-write script reads the projection, so wait for the previous write first.
        self.eventually(lambda: self.assertEqual(("Idea", "First idea."), saved_note()))
        self.run_script("project/proposal_note/update.py", self.project_id, note_id, self.write("idea2.md", "# Better idea\nSecond idea.\n"))
        self.eventually(lambda: self.assertEqual(("Better idea", "Second idea."), saved_note()))
        self.run_script("project/proposal_note/update.py", self.project_id, note_id, "--title", "Final idea")
        self.eventually(lambda: self.assertEqual(("Final idea", "Second idea."), saved_note()))
        self.run_script("project/proposal_note/append.py", self.project_id, note_id, self.write("tail.md", "Tail.\n"))
        self.eventually(lambda: self.assertEqual(("Final idea", "Second idea.\n\nTail.\n"), saved_note()))
        self.run_script("project/proposal_note/prepend.py", self.project_id, note_id, self.write("head.md", "Head.\n"))
        self.eventually(lambda: self.assertEqual(("Final idea", "Head.\n\nSecond idea.\n\nTail.\n"), saved_note()))
        self.run_script("project/proposal_note/remove.py", self.project_id, note_id)
        self.eventually(lambda: self.assertEqual([], self.project()["proposalNotes"]))

        skill = kb_mcp.call_tool("skill_add", {"name": f"kb-scripts-flow-{self.suffix}", "description": "Flow test skill", "content": "# Body"})
        skill_id = skill["skillId"]
        self.addCleanup(self.remove_quietly, "skill_delete", {"skillId": skill_id})

        # The API trims review notes, so expected notes have no trailing newline.
        def link() -> tuple[bool, str | None, str]:
            item = next(item for item in self.project()["skills"] if str(item["skillId"]) == skill_id)
            return item["usedForReview"], item["reviewLevel"], item["reviewNotes"]

        self.run_script("project/skill/add.py", self.project_id, skill_id, "--review-level", "Medium",
                        "--review-notes", self.write("notes.md", "Check names.\n"))
        self.eventually(lambda: self.assertEqual((True, "Medium", "Check names."), link()))
        self.run_script("project/skill/update.py", self.project_id, skill_id, "--review-level", "Heavy")
        self.eventually(lambda: self.assertEqual((True, "Heavy", "Check names."), link()))
        self.run_script("project/skill/append.py", self.project_id, skill_id, self.write("n-tail.md", "Check tests.\n"))
        self.eventually(lambda: self.assertEqual((True, "Heavy", "Check names.\n\nCheck tests."), link()))
        self.run_script("project/skill/prepend.py", self.project_id, skill_id, self.write("n-head.md", "Read the plan.\n"))
        self.eventually(lambda: self.assertEqual((True, "Heavy", "Read the plan.\n\nCheck names.\n\nCheck tests."), link()))
        self.run_script("project/skill/update.py", self.project_id, skill_id, "--no-review")
        self.eventually(lambda: self.assertEqual((False, None), link()[:2]))
        self.run_script("project/skill/remove.py", self.project_id, skill_id)
        self.eventually(lambda: self.assertNotIn(skill_id, [str(item["skillId"]) for item in self.project()["skills"]]))

        def configured_levels() -> dict:
            return {level: value for level, value in self.project()["reviewLevelModels"].items() if value}

        self.run_script("project/review_level_models/set.py", self.project_id,
                        "--level", "Easy=model-a:low", "--level", "Heavy=model-b:high")
        self.eventually(lambda: self.assertEqual(
            {"Easy": {"model": "model-a", "reasoning": "low"}, "Heavy": {"model": "model-b", "reasoning": "high"}},
            configured_levels()))
        self.run_script("project/review_level_models/set.py", self.project_id, "--clear")
        self.eventually(lambda: self.assertEqual({}, configured_levels()))

        self.run_script("policy/project/delete.py", self.project_id)
        with self.assertRaisesRegex(kb_mcp.KbMcpError, "HTTP 404"):
            self.project()


if __name__ == "__main__":
    unittest.main()
