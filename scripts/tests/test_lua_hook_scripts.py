"""Checks what the Lua hook scripts read and send.

The tool call is replaced, so these run without the Knowledge Base:
    python -m unittest scripts/tests/test_lua_hook_scripts.py
"""

from __future__ import annotations

import contextlib
import io
import runpy
import sys
import tempfile
import unittest
from pathlib import Path
from unittest.mock import patch

SCRIPTS = Path(__file__).resolve().parents[1]
sys.path.insert(0, str(SCRIPTS))

import kb_mcp  # noqa: E402

ID = "00000000-0000-0000-0000-000000000001"
LUA = "function run(event, state, config)\n  log.info('č')\nend\n"
SAVED = {"id": ID, "name": "Old", "eventName": "AgentTaskCompleted", "script": "old", "isEnabled": True}


class LuaHookScriptTests(unittest.TestCase):
    def setUp(self) -> None:
        temporary = tempfile.TemporaryDirectory()
        self.addCleanup(temporary.cleanup)
        self.folder = Path(temporary.name)
        self.lua = self.write("hook.lua", LUA)

    def write(self, name: str, text: str) -> str:
        path = self.folder / name
        path.write_bytes(text.encode("utf-8"))
        return str(path)

    def run_script(self, name: str, *args: str) -> tuple[int, list, str]:
        script = str(SCRIPTS / "lua_hook" / name)
        errors = io.StringIO()
        with patch.object(sys, "argv", [script, *args]), \
                patch.object(kb_mcp, "call_tool", return_value=SAVED) as call, \
                contextlib.redirect_stdout(io.StringIO()), contextlib.redirect_stderr(errors), \
                self.assertRaises(SystemExit) as result:
            runpy.run_path(script, run_name="__main__")
        return result.exception.code, [item.args for item in call.call_args_list], errors.getvalue()

    def test_create_sends_the_file(self) -> None:
        for flags, enabled in (([], True), (["--disabled"], False)):
            with self.subTest(flags=flags):
                code, calls, _ = self.run_script("create.py", "Slack", "AgentTaskCompleted", self.lua, *flags)
                self.assertEqual(0, code)
                self.assertEqual([("lua_hook_create", {
                    "name": "Slack", "eventName": "AgentTaskCompleted", "script": LUA, "isEnabled": enabled})], calls)

    def test_update_keeps_what_is_not_given(self) -> None:
        for args, changed in ((["--file", self.lua], {"script": LUA}), (["--name", "New"], {"name": "New"}),
                              (["--event-name", "AgentTaskCompletedV1"], {"eventName": "AgentTaskCompletedV1"})):
            with self.subTest(args=args):
                _, calls, _ = self.run_script("update.py", ID, *args)
                expected = {"hookId": ID, "name": "Old", "eventName": "AgentTaskCompleted", "script": "old", **changed}
                self.assertEqual([("lua_hook_get", {"hookId": ID}), ("lua_hook_update", expected)], calls)

    def test_test_sends_event_and_state(self) -> None:
        event = self.write("event.json", '{"id": "1:2"}')
        state = self.write("state.json", '{"Open": true}')
        _, calls, _ = self.run_script("test.py", self.lua, "--event", event, "--state", state)
        self.assertEqual([("lua_hook_test", {"script": LUA, "event": {"id": "1:2"}, "state": {"Open": True}})], calls)

    def test_test_data_is_saved_for_a_hook(self) -> None:
        event = self.write("event.json", '{"id": "1:2"}')
        _, calls, _ = self.run_script("test_data/save.py", ID, event, self.write("state.json", "{}"))
        self.assertEqual([("lua_hook_test_data_save", {"hookId": ID, "event": {"id": "1:2"}, "state": {}})], calls)

    def test_broken_json_is_not_sent(self) -> None:
        code, calls, errors = self.run_script("test.py", self.lua, "--event", self.write("event.json", "{"))
        self.assertEqual(1, code)
        self.assertEqual([], calls)
        self.assertIn("not valid JSON", errors)


if __name__ == "__main__":
    unittest.main()
