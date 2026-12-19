"""Tests of what host/action/request.py, host/action/wait.py, memory/summary/add.py and
memory/prompt_window/get.py send and print.

The tool call is replaced, so these run without the Knowledge Base:
    python -m unittest scripts/tests/test_runtime_scripts.py
"""

from __future__ import annotations

import argparse
import importlib.util
import os
import sys
import tempfile
import unittest
from pathlib import Path
from types import ModuleType
from unittest import mock

SCRIPTS_DIRECTORY = Path(__file__).resolve().parents[1]
sys.path.insert(0, str(SCRIPTS_DIRECTORY))

import kb_mcp  # noqa: E402


def load(relative: str) -> ModuleType:
    spec = importlib.util.spec_from_file_location(relative.replace("/", "_")[:-3], SCRIPTS_DIRECTORY / relative)
    module = importlib.util.module_from_spec(spec)
    spec.loader.exec_module(module)
    return module


REQUEST = load("host/action/request.py")
WAIT = load("host/action/wait.py")
SUMMARY = load("memory/summary/add.py")
PROMPT_WINDOW = load("memory/prompt_window/get.py")
ENTITY_ID = "01a24b64-5da6-718a-beea-539c044d741d"


class HostActionWaitScriptTests(unittest.TestCase):
    def wait(self, answer: object) -> tuple[tuple[str, int], mock.MagicMock]:
        with mock.patch.object(kb_mcp, "rest_get", return_value=answer) as rest_get:
            result = WAIT.wait(WAIT.parse_args([ENTITY_ID]))
        return result, rest_get

    def test_prints_the_result_and_exits_0_when_completed(self) -> None:
        result, rest_get = self.wait({"completed": True, "status": "Completed", "message": "build succeeded"})

        self.assertEqual(("build succeeded", 0), result)
        rest_get.assert_called_once_with(
            f"/api/sandbox/requests/{ENTITY_ID}/wait", timeout_seconds=WAIT.TIMEOUT_SECONDS)

    def test_says_still_running_and_exits_2_when_the_wait_ran_out(self) -> None:
        result, _ = self.wait({"completed": False, "status": "Claimed", "message": None})

        self.assertEqual(("still running (Claimed), run wait again", 2), result)

    def test_exits_1_when_the_request_is_unknown(self) -> None:
        error = kb_mcp.KbMcpError("Knowledge Base API answered HTTP 404 Not Found.")
        with mock.patch.object(kb_mcp, "rest_get", side_effect=error), mock.patch.object(sys, "argv", ["wait.py", ENTITY_ID]):
            self.assertEqual(1, WAIT.main())

    def test_the_http_timeout_outlasts_the_longest_wait(self) -> None:
        self.assertGreater(WAIT.TIMEOUT_SECONDS, 1440 * 60)

    def test_rejects_a_request_id_that_is_not_a_uuid(self) -> None:
        with self.assertRaises(SystemExit), mock.patch.object(sys, "stderr"):
            WAIT.parse_args(["build"])


class HostActionRequestScriptTests(unittest.TestCase):
    def call(self, argv: list[str], environment: dict[str, str]) -> tuple[str, dict]:
        with mock.patch.dict(os.environ, environment), mock.patch.object(kb_mcp, "call_tool", return_value={}) as call:
            REQUEST.request(REQUEST.parse_args(argv))
        return call.call_args.args

    def test_sends_the_action_its_arguments_and_the_sandbox_repository_path(self) -> None:
        tool, arguments = self.call(["commit", "--args", '{"message": "Add tests"}'], {"KB_REPOSITORY_PATH": "/repo"})

        self.assertEqual("host_action_request", tool)
        self.assertEqual({"action": "commit", "args": {"message": "Add tests"}, "repositoryPath": "/repo"}, arguments)

    def test_uses_the_current_folder_and_empty_arguments_outside_a_sandbox(self) -> None:
        _, arguments = self.call(["build"], {"KB_REPOSITORY_PATH": ""})

        self.assertEqual({"action": "build", "args": {}, "repositoryPath": os.getcwd()}, arguments)

    def test_reads_the_arguments_from_a_file(self) -> None:
        with tempfile.TemporaryDirectory() as folder:
            path = Path(folder) / "args.json"
            path.write_text('{"target": "API"}', encoding="utf-8")

            _, arguments = self.call(["build", "--args-file", str(path)], {"KB_REPOSITORY_PATH": "/repo"})

        self.assertEqual({"target": "API"}, arguments["args"])

    def test_rejects_arguments_that_are_not_a_json_object(self) -> None:
        for text, message in (("[1]", "must be a JSON object"), ("{", "not valid JSON")):
            with self.subTest(text=text), self.assertRaisesRegex(kb_mcp.KbMcpError, message):
                self.call(["build", "--args", text], {})


class MemorySummaryScriptTests(unittest.TestCase):
    def test_sends_the_file_unchanged_with_its_entities(self) -> None:
        with tempfile.TemporaryDirectory() as folder:
            path = Path(folder) / "summary.md"
            path.write_text("Did things.\n\nMore.\n", encoding="utf-8")
            args = SUMMARY.parse_args([str(path), "--entity", f"Feature:{ENTITY_ID}", "--entity", f"Skill:{ENTITY_ID}"])

            with mock.patch.object(kb_mcp, "call_tool", return_value={}) as call:
                SUMMARY.add(args)

        self.assertEqual(
            ("memory_summary_add", {
                "summary": "Did things.\n\nMore.\n",
                "relatedEntities": [{"type": "Feature", "id": ENTITY_ID}, {"type": "Skill", "id": ENTITY_ID}],
            }),
            call.call_args.args)

    def test_rejects_an_unknown_entity_type_or_id(self) -> None:
        for value in (f"Thing:{ENTITY_ID}", "Feature:not-an-id"):
            with self.subTest(value=value), self.assertRaises(argparse.ArgumentTypeError):
                SUMMARY.entity(value)


class MemoryPromptWindowScriptTests(unittest.TestCase):
    def test_sends_the_window_around_the_anchor(self) -> None:
        cases = [
            ([ENTITY_ID], {"promptId": None, "before": 1, "after": 1, "maxTokens": 2000, "includeProgressComments": False}),
            ([ENTITY_ID, "--prompt-id", ENTITY_ID, "--before", "3", "--after", "0", "--max-tokens", "500",
              "--include-progress-comments"],
             {"promptId": ENTITY_ID, "before": 3, "after": 0, "maxTokens": 500, "includeProgressComments": True}),
        ]
        for argv, expected in cases:
            with self.subTest(argv=argv), mock.patch.object(kb_mcp, "call_tool", return_value={}) as call:
                PROMPT_WINDOW.get(PROMPT_WINDOW.parse_args(argv))

                self.assertEqual(("memory_prompt_window_get", {"memoryId": ENTITY_ID, **expected}), call.call_args.args)


if __name__ == "__main__":
    unittest.main()
