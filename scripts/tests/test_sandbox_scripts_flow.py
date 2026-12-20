"""Full-flow test of the project sandbox scripts against the local Knowledge Base MCP.

Creates a temporary project, a project permission and an agent, then runs every
script under scripts/project/host_action/, scripts/project/sandbox/ and
scripts/project/sandbox_auto_create/ on them, the way an agent runs them. Every
step is checked with an authenticated REST read of the project's sandbox setup,
and the cleanup removes whatever a failed step leaves behind. Project
permissions and agents have no MCP tools, so those are made and removed over
REST. Auto-create stays off whenever the project has a sandbox, so a running
sandbox runner never starts a container for it. Needs the API on
localhost:5231, an administrator KB_API_KEY, and a Claude Code or Codex session.

Run from the repository root:
    python -m unittest -f scripts/tests/test_sandbox_scripts_flow.py
"""

from __future__ import annotations

import json
import os
import subprocess
import sys
import tempfile
import unittest
import urllib.request
import uuid
from pathlib import Path

SCRIPTS_DIRECTORY = Path(__file__).resolve().parents[1]
sys.path.insert(0, str(SCRIPTS_DIRECTORY))

import kb_mcp  # noqa: E402

SESSION_VARIABLES = ("CLAUDE_CODE_SESSION_ID", "CODEX_THREAD_ID", "CODEX_SESSION_ID")
BUILD_LUA = 'function build(args, ctx)\n  return { shell = "bash", script = "echo build" }\nend\n'
TEST_LUA = 'function build(args, ctx)\n  return { shell = "bash", script = "echo test " .. quote_bash(args.filter) }\nend\n'


class SandboxScriptsFlowTests(unittest.TestCase):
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

    def rest(self, method: str, path: str, body: dict | None = None) -> object:
        request = urllib.request.Request(
            kb_mcp.API_URL + path,
            data=None if body is None else json.dumps(body).encode("utf-8"),
            method=method,
            headers={"Authorization": f"Bearer {os.environ['KB_API_KEY'].strip()}", "Content-Type": "application/json"},
        )
        with urllib.request.urlopen(request, timeout=30) as response:
            text = response.read().decode("utf-8")
        return json.loads(text) if text.strip() else None

    def remove_quietly(self, action) -> None:
        try:
            action()
        except Exception:  # cleanup must not hide the test's own failure
            pass

    def sandbox(self) -> dict:
        return kb_mcp.rest_get(f"/api/projects/{self.project_id}/sandboxes")

    def action(self, name: str) -> dict:
        return next(action for action in self.sandbox()["actions"] if action["name"] == name)

    def test_every_sandbox_script_against_one_project(self) -> None:
        repository = str(self.directory.resolve() / "repo")
        created = self.run_script("project/create.py", f"kb-sandbox flow project {self.suffix}",
                                  "--description", "Sandbox scripts flow test", "--repository", repository)
        self.project_id = created["projectId"]
        self.addCleanup(self.remove_quietly, lambda: kb_mcp.call_tool("policy_project_delete", {"projectId": self.project_id}))
        build_permission = self.rest("POST", f"/api/projects/{self.project_id}/permissions", {"key": "build.run"})["permissionId"]
        test_permission = self.rest("POST", f"/api/projects/{self.project_id}/permissions", {"key": "test.run"})["permissionId"]
        agent = self.rest("POST", "/api/agents", {"userName": f"kb-sandbox-flow-{self.suffix}"})
        agent_id = str(agent.get("agentId") or agent.get("id"))
        self.addCleanup(self.remove_quietly, lambda: self.rest("DELETE", f"/api/agents/{agent_id}"))

        self.assertEqual(
            {"build.run": build_permission, "test.run": test_permission},
            {permission["key"]: permission["id"] for permission in self.sandbox()["permissions"]})

        self.rest("POST", f"/api/projects/{self.project_id}/sandboxes/configuration", {"coordinatorAgentId": agent_id})
        self.run_script("project/sandbox_auto_create/set.py", self.project_id, "on")
        self.assertTrue(self.sandbox()["autoCreateSandboxes"])
        self.run_script("project/sandbox_auto_create/set.py", self.project_id, "off")
        self.assertFalse(self.sandbox()["autoCreateSandboxes"])

        added = self.run_script(
            "project/host_action/add.py", self.project_id, "build", "--lua", self.write("build.lua", BUILD_LUA),
            "--permission", "build.run", "--description", "Builds it.", "--weight", "Heavy",
            "--timeout-minutes", "15", "--auto-compact", "on", "--interrupt", "on",
            "--tool-response", self.write("reply.txt", "{actionName} queued"))
        action_id = str(added["actionId"])
        build = self.action("build")
        self.assertEqual(
            (action_id, "Builds it.", BUILD_LUA, build_permission, "Heavy", 15, 0, True, True, "{actionName} queued", ""),
            (build["id"], build["description"], build["luaScript"], build["permissionId"], build["weight"],
             build["timeoutMinutes"], build["timeoutSeconds"], build["autoCompact"], build["interrupt"],
             build["toolResponse"], build["resultMessage"]))

        schema = '{"type":"object","properties":{"filter":{"type":"string"}},"required":["filter"]}'
        self.run_script(
            "project/host_action/update.py", self.project_id, "build", "--name", "test",
            "--lua", self.write("test.lua", TEST_LUA), "--schema", self.write("schema.json", schema),
            "--permission", test_permission, "--auto-compact", "off")
        updated = self.action("test")
        self.assertEqual(
            (action_id, "Builds it.", TEST_LUA, schema, test_permission, "Heavy", 15, False, True, "{actionName} queued"),
            (updated["id"], updated["description"], updated["luaScript"], updated["argsSchema"],
             updated["permissionId"], updated["weight"], updated["timeoutMinutes"], updated["autoCompact"],
             updated["interrupt"], updated["toolResponse"]))
        self.run_script("project/host_action/update.py", self.project_id, action_id, "--timeout-seconds", "30",
                        "--interrupt", "off")
        self.assertEqual((15, 30, TEST_LUA, False), (self.action("test")["timeoutMinutes"], self.action("test")["timeoutSeconds"],
                                                     self.action("test")["luaScript"], self.action("test")["interrupt"]))

        broken = subprocess.run(
            [sys.executable, str(SCRIPTS_DIRECTORY / "project/host_action/add.py"), self.project_id, "broken",
             "--lua", self.write("broken.lua", "return 1\n"), "--permission", "build.run"],
            capture_output=True, text=True, encoding="utf-8", timeout=120)
        self.assertEqual(1, broken.returncode)
        self.assertIn("build(args, ctx)", broken.stderr)

        self.run_script("project/host_action/remove.py", self.project_id, action_id)
        self.assertEqual([], self.sandbox()["actions"])

        sandbox_id = str(self.run_script("project/sandbox/add.py", self.project_id, repository)["sandboxId"])
        sandbox = self.sandbox()["sandboxes"]
        self.assertEqual([(sandbox_id, agent_id, "Codex", repository)],
                         [(item["id"], item["agentId"], item["agentCli"], item["repositoryPath"]) for item in sandbox])
        other_repository = str(self.directory.resolve() / "other")
        self.run_script("project/sandbox/update.py", self.project_id, sandbox_id, "--repository", other_repository)
        self.assertEqual([(sandbox_id, agent_id, other_repository)],
                         [(item["id"], item["agentId"], item["repositoryPath"]) for item in self.sandbox()["sandboxes"]])
        self.run_script("project/sandbox/remove.py", self.project_id, sandbox_id)
        self.assertEqual([], self.sandbox()["sandboxes"])


if __name__ == "__main__":
    unittest.main()
