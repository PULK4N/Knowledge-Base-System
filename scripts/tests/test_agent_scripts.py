"""Offline checks for agent-facing scripts, including tools hidden from discovery."""

from __future__ import annotations

import ast
import contextlib
import io
import os
import re
import runpy
import sys
import unittest
from pathlib import Path
from unittest.mock import patch

SCRIPTS = Path(__file__).resolve().parents[1]
sys.path.insert(0, str(SCRIPTS))

import kb_mcp

GROUPS = "feature policy skill memory project host task schedule lua_hook knowledge".split()
ID = "00000000-0000-0000-0000-000000000001"


class AgentScriptTests(unittest.TestCase):
    def test_operation_coverage(self):
        # Tool names are literals in each module's MCP registration, even for factory helpers.
        modules = SCRIPTS.parent / "API" / "DomainsModules"
        names = {name for file in modules.glob("*/MCP/**/*.cs")
                 if "obj" not in file.parts and "bin" not in file.parts
                 for name in re.findall(r'"([a-z]+_[a-z_]+)"', file.read_text(encoding="utf-8"))}
        calls = set()
        for group in GROUPS:
            for script in (SCRIPTS / group).rglob("*.py"):
                for node in ast.walk(ast.parse(script.read_text(encoding="utf-8"))):
                    if isinstance(node, ast.Call) and (
                        isinstance(node.func, ast.Attribute) and node.func.attr == "call_tool"
                        or isinstance(node.func, ast.Name) and node.func.id == "read"
                    ):
                        calls.add(ast.literal_eval(node.args[0]))
        self.assertTrue(names)
        self.assertEqual(names, calls)

    def test_settings_offer_every_script_group(self):
        template = SCRIPTS.parent / "API/DomainsModules/PolicyModule/Shared/ToolsPolicyTemplate.cs"
        groups = re.search(r"Groups \{ get; \} =\s*\[([^\]]*)\]", template.read_text(encoding="utf-8")).group(1)
        self.assertEqual(set(GROUPS), set(re.findall(r'"(\w+)"', groups)))

    def test_read_arguments(self):
        cases = [
            ("feature/record/get", [ID, ID, ID, "--order-number", "8"], "feature_record_get",
             {"featureId": ID, "recordIds": [ID, ID], "orderNumber": 8}),
            ("skill/search", ["how to test", "test", "tests"], "skill_search",
             {"query": "how to test", "keywords": ["test", "tests"]}),
            ("memory/tool_call/search", ["--input-keywords", "a", "b", "--page", "2"],
             "memory_tool_call_search", {"inputKeywords": ["a", "b"], "page": 2}),
            ("host/action/list", [], "host_action_list", {"repositoryPath": "repo with spaces"}),
            ("skill/list", [], "skill_list", {}),
            ("schedule/list", ["--project-id", ID, "--status", "Paused"], "schedule_list",
             {"projectId": ID, "status": "Paused"}),
            ("schedule/preview", ["0 7 * * 1", "Europe/Belgrade"], "schedule_preview",
             {"cron": "0 7 * * 1", "timeZone": "Europe/Belgrade"}),
            ("schedule/run/list", [ID, "--page", "2"], "schedule_run_list", {"scheduleId": ID, "page": 2}),
            ("schedule/pause", [ID, "3"], "schedule_pause", {"scheduleId": ID, "revision": 3}),
            ("lua_hook/get", [ID], "lua_hook_get", {"hookId": ID}),
            ("lua_hook/disable", [ID], "lua_hook_disable", {"hookId": ID}),
            ("lua_hook/event/list", ["--search", "task"], "lua_hook_event_list", {"search": "task"}),
            ("schedule/run/start", [ID, "3"], "schedule_run_start", {"scheduleId": ID, "revision": 3}),
        ]
        for path, args, name, expected in cases:
            script = str(SCRIPTS / (path + ".py"))
            with self.subTest(path=path), patch.object(sys, "argv", [script, *args]), \
                    patch.dict(os.environ, KB_REPOSITORY_PATH="repo with spaces"), \
                    patch.object(kb_mcp, "call_tool", return_value={}) as call, \
                    contextlib.redirect_stdout(io.StringIO()), self.assertRaises(SystemExit) as result:
                runpy.run_path(script, run_name="__main__")
            self.assertEqual(0, result.exception.code)
            call.assert_called_once_with(name, expected)
