"""Full-flow test of every policy write script against the local Knowledge Base MCP.

Runs all scripts under scripts/policy/ the way an agent runs them: general
policies directly, topic and agent family policies inside a temporary topic and
agent family, and project policies inside a temporary project. Every step is
checked with an authenticated REST read, and the cleanup removes whatever a
failed step leaves behind. Needs the API on localhost:5231, KB_API_KEY, and a
Claude Code or Codex session.

The temporary general policy exists for a few seconds and can appear in a
session's loaded policies if a prompt is sent while the test runs.

Run from the repository root:
    python -m unittest -f scripts/tests/test_policy_scripts_flow.py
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

POLICY_SCRIPTS = SCRIPTS_DIRECTORY / "policy"
SESSION_VARIABLES = ("CLAUDE_CODE_SESSION_ID", "CODEX_THREAD_ID", "CODEX_SESSION_ID")


class PolicyScriptsFlowTests(unittest.TestCase):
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
            [sys.executable, str(POLICY_SCRIPTS / script), *arguments],
            capture_output=True, text=True, encoding="utf-8", timeout=120,
        )
        self.assertEqual(0, completed.returncode, f"{script} failed: {completed.stderr}")
        return json.loads(completed.stdout)

    def exists(self, path: str) -> bool:
        try:
            kb_mcp.rest_get(path)
        except kb_mcp.KbMcpError as error:
            if "HTTP 404" in str(error):
                return False
            raise
        return True

    def remove_quietly(self, tool: str, arguments: dict[str, object]) -> None:
        try:
            kb_mcp.call_tool(tool, arguments)
        except kb_mcp.KbMcpError:
            pass

    def check_policy_lifecycle(self, folder: str, scope: list[str], rest_path: str) -> None:
        """add → update (file) → update (--title) → append → prepend → remove, checked over REST."""
        created = self.run_script(f"{folder}/add.py", *scope, self.write("policy.md", f"# Flow policy {self.suffix}\nFirst description.\n"))
        policy_id = created["policyId"]
        path = rest_path.format(policy_id=policy_id)
        self.assertEqual((f"Flow policy {self.suffix}", "First description."),
                         (kb_mcp.rest_get(path)["title"], kb_mcp.rest_get(path)["description"]))

        self.run_script(f"{folder}/update.py", *scope, policy_id, self.write("new.md", "# Updated title\nSecond description.\n"))
        self.run_script(f"{folder}/update.py", *scope, policy_id, "--title", "Final title")
        self.run_script(f"{folder}/append.py", *scope, policy_id, self.write("tail.md", "Tail line.\n"))
        self.run_script(f"{folder}/prepend.py", *scope, policy_id, self.write("head.md", "Head line.\n"))
        policy = kb_mcp.rest_get(path)
        self.assertEqual(("Final title", "Head line.\n\nSecond description.\n\nTail line.\n"),
                         (policy["title"], policy["description"]))

        self.run_script(f"{folder}/remove.py", *scope, policy_id)
        self.assertFalse(self.exists(path))

    def test_general_policy_scripts(self) -> None:
        self.check_policy_lifecycle("general", [], "/api/policies/general/{policy_id}")

    def test_topic_scripts(self) -> None:
        topic = f"kb-scripts flow topic {self.suffix}"
        topic_path = f"/api/policies/topics/{kb_mcp.path_segment(topic)}/policies"
        self.addCleanup(self.remove_quietly, "policy_topic_remove", {"topicName": topic})
        self.run_script("topic/create.py", topic, "--description", "Flow test topic")
        self.run_script("topic/update.py", topic, "--description", "Changed flow test topic")
        topics = kb_mcp.rest_get("/api/policies/topics?pageSize=100")["items"]
        self.assertIn(("Changed flow test topic"), [item["description"] for item in topics if item["topicName"] == topic])

        self.check_policy_lifecycle("topic/policy", [topic], topic_path + "/{policy_id}")

        self.run_script("topic/remove.py", topic)
        topics = kb_mcp.rest_get("/api/policies/topics?pageSize=100")["items"]
        self.assertNotIn(topic, [item["topicName"] for item in topics])

    def test_agent_family_scripts(self) -> None:
        family = f"kb-scripts-flow-{self.suffix}"
        family_path = f"/api/policies/agent-families/{kb_mcp.path_segment(family)}/policies"
        self.addCleanup(self.remove_quietly, "policy_agent_family_remove", {"agentFamilyName": family})
        self.run_script("agent_family/create.py", family, "--description", "Flow test family")
        self.run_script("agent_family/update.py", family, "--description", "Changed flow test family")
        families = kb_mcp.rest_get("/api/policies/agent-families?pageSize=100")["items"]
        self.assertIn("Changed flow test family", [item["description"] for item in families if item["agentFamilyName"] == family])

        self.check_policy_lifecycle("agent_family/policy", [family], family_path + "/{policy_id}")

        self.run_script("agent_family/remove.py", family)
        families = kb_mcp.rest_get("/api/policies/agent-families?pageSize=100")["items"]
        self.assertNotIn(family, [item["agentFamilyName"] for item in families])

    def test_project_policy_scripts(self) -> None:
        project = kb_mcp.call_tool("project_create", {
            "projectName": f"kb-scripts flow project {self.suffix}",
            "projectDescription": "Temporary project created by test_policy_scripts_flow.py.",
            "repositoryPaths": [],
        })
        project_id = project["projectId"]
        self.addCleanup(self.remove_quietly, "policy_project_delete", {"projectId": project_id})

        self.check_policy_lifecycle("project/policy", [project_id], f"/api/policies/projects/{project_id}/policies/{{policy_id}}")


if __name__ == "__main__":
    unittest.main()
