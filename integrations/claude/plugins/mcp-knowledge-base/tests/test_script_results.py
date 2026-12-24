from pathlib import Path
import sys
import unittest
from unittest.mock import patch

sys.path.insert(0, str(Path(__file__).parents[1] / "hooks"))
import load_policies
from script_results import after_script


class ScriptResultTests(unittest.TestCase):
    def test_memory_warning_survives_a_requested_stop(self):
        for script in ("host/action/request", "task/agent_send", "task/agent_spawn"):
            for stream in ("stdout", "output"):
                event = {"hook_event_name": "PostToolUse",
                         "tool_input": {"cmd": f'python "KB scripts/{script}.py" build'},
                         "tool_response": {stream: '{"interrupt":true,"message":"wait"}\n'}}
                self.assertEqual({"continue": False, "stopReason": "wait", "systemMessage": "queued"},
                                 after_script(event, {"systemMessage": "queued"}))
                event["tool_response"]["exit_code"] = 1
                self.assertIsNone(after_script(event, None))

    def test_only_successful_mapping_changes_reload(self):
        for name in ("project/create", "policy/project/repository/add"):
            event = {"hook_event_name": "PostToolUse", "tool_input": {"command": f"python scripts/{name}.py"},
                     "tool_response": {"stdout": '{"status":"OK"}'}}
            with patch.object(load_policies, "process_hook", return_value={"refreshed": True}) as reload:
                self.assertEqual({"refreshed": True}, after_script(event, None))
                event["tool_response"] = {"stdout": "usage: help"}
                self.assertIsNone(after_script(event, None))
                reload.assert_called_once_with(event)

    def test_other_json_output_does_not_stop_the_turn(self):
        event = {"hook_event_name": "PostToolUse", "tool_input": {"command": "python scripts/feature/get.py"},
                 "tool_response": {"stdout": '{"interrupt":true}'}}
        self.assertIsNone(after_script(event, None))

    def test_tools_policy_heading_changes_are_delivered(self):
        rest = "\n\n# General policies\n\n## Stable\nBody"
        changes = load_policies._policy_changes("# Tools\nskill/" + rest, "# Updated\nfeature/" + rest)
        self.assertIn("# Updated\n\nfeature/", changes)
        self.assertNotIn("Stable", changes)
