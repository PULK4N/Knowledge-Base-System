"""Full-flow test of scripts/feature/summary/update.py against the local Knowledge Base MCP.

Creates a temporary feature in the KnowledgeBaseSystem project, runs the script
the way an agent does, checks the result in the Knowledge Base, and removes the
feature at the end. Needs the API on localhost:5231, KB_API_KEY, and
CLAUDE_CODE_SESSION_ID (set when run from Claude Code).

Run from the repository root:
    python -m unittest scripts/tests/test_feature_summary_update_flow.py
"""

from __future__ import annotations

import os
import subprocess
import sys
import tempfile
import unittest
import urllib.error
import urllib.request
import uuid
from pathlib import Path

SCRIPTS_DIRECTORY = Path(__file__).resolve().parents[1]
sys.path.insert(0, str(SCRIPTS_DIRECTORY))

import kb_mcp  # noqa: E402

SCRIPT = SCRIPTS_DIRECTORY / "feature" / "summary" / "update.py"
PROJECT_NAME = "KnowledgeBaseSystem"


class FeatureSummaryUpdateFlowTests(unittest.TestCase):
    def setUp(self) -> None:
        for name in ("KB_API_KEY", "CLAUDE_CODE_SESSION_ID"):
            if not os.environ.get(name):
                self.fail(f"{name} must be set to run the full-flow test.")
        project = kb_mcp.call_tool("policy_project_get_by_name", {"name": PROJECT_NAME})
        created = kb_mcp.call_tool(
            "feature_add",
            {
                "projectId": project["projectId"],
                "name": f"kb-scripts flow test {uuid.uuid4()}",
                "summary": "Temporary feature created by test_feature_summary_update_flow.py.",
                "status": "Test",
            },
        )
        self.feature_id = created["featureId"]
        self.addCleanup(kb_mcp.call_tool, "feature_remove", {"featureId": self.feature_id})
        directory = tempfile.TemporaryDirectory()
        self.addCleanup(directory.cleanup)
        self.summary = "# Flow test\n\nŠđčćž content from a file, with `code` and a [link](https://example.com).\n"
        self.summary_file = Path(directory.name) / "overview.md"
        self.summary_file.write_text(self.summary, encoding="utf-8")

    def run_script(self, **environment_changes: str | None) -> subprocess.CompletedProcess[str]:
        environment = dict(os.environ)
        for name, value in environment_changes.items():
            if value is None:
                environment.pop(name, None)
            else:
                environment[name] = value
        return subprocess.run(
            [sys.executable, str(SCRIPT), self.feature_id, str(self.summary_file)],
            capture_output=True, text=True, encoding="utf-8", env=environment, timeout=120,
        )

    def current_summary(self) -> str:
        return kb_mcp.call_tool("feature_get", {"featureId": self.feature_id})["summary"]

    def test_replaces_the_overview_with_the_file_content(self) -> None:
        completed = self.run_script()

        self.assertEqual(0, completed.returncode, completed.stderr)
        self.assertEqual(self.summary, self.current_summary())

    def test_refuses_to_run_without_required_settings(self) -> None:
        cases = [
            ({"KB_API_KEY": None}, "KB_API_KEY is not set."),
            ({"CLAUDE_CODE_SESSION_ID": None}, "CLAUDE_CODE_SESSION_ID is not set"),
        ]
        for changes, message in cases:
            with self.subTest(changes=changes):
                completed = self.run_script(**changes)

                self.assertEqual(1, completed.returncode)
                self.assertIn(message, completed.stderr)
                self.assertEqual("", completed.stdout)
        self.assertNotEqual(self.summary, self.current_summary())

    def test_reports_a_refused_key(self) -> None:
        if not authentication_enforced():
            self.skipTest("The API runs with Authentication__Enabled=false, so it accepts any key.")

        completed = self.run_script(KB_API_KEY="not-a-valid-key")

        self.assertEqual(1, completed.returncode)
        self.assertIn("HTTP 401", completed.stderr)
        self.assertNotEqual(self.summary, self.current_summary())


def authentication_enforced() -> bool:
    """True when the MCP refuses a request that carries an invalid key."""
    request = urllib.request.Request(
        kb_mcp.MCP_URL,
        data=b'{"jsonrpc":"2.0","id":1,"method":"initialize","params":{"protocolVersion":"2025-06-18",'
        b'"capabilities":{},"clientInfo":{"name":"kb-scripts-test","version":"1"}}}',
        headers={"Authorization": "Bearer not-a-valid-key", "Content-Type": "application/json",
                 "Accept": "application/json, text/event-stream"},
        method="POST",
    )
    try:
        urllib.request.urlopen(request, timeout=30).close()
    except urllib.error.HTTPError as error:
        return error.code == 401
    return False


if __name__ == "__main__":
    unittest.main()
