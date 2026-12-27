"""Tests of the schedule file that schedule/create.py and schedule/update.py read and send.

The tool call is replaced, so these run without the Knowledge Base:
    python -m unittest scripts/tests/test_schedule_scripts.py
"""

from __future__ import annotations

import contextlib
import io
import json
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
SENT = {
    "name": "Nightly", "projectId": ID, "cron": "0 7 * * *", "timeZone": "UTC", "runAt": None,
    "steps": [
        {"agents": [], "scripts": [
            {"repositoryPath": "/repo", "shell": "bash", "script": "make\n", "timeoutMinutes": 60}]},
        {"agents": [
            {"sandboxId": ID, "agentId": ID, "prompt": "Review.", "includeEarlierResults": True}], "scripts": []},
    ],
}


class ScheduleFileTests(unittest.TestCase):
    def setUp(self) -> None:
        temporary = tempfile.TemporaryDirectory()
        self.addCleanup(temporary.cleanup)
        self.folder = Path(temporary.name)
        (self.folder / "build.sh").write_text("make\n", encoding="utf-8")

    def source(self) -> dict:
        return {
            "name": "Nightly", "projectId": ID, "cron": "0 7 * * *", "timeZone": "UTC",
            "steps": [
                {"scripts": [{"repositoryPath": "/repo", "scriptFile": "build.sh"}]},
                {"agents": [{"sandboxId": ID, "agentId": ID, "prompt": "Review.", "includeEarlierResults": True}]},
            ],
        }

    def run_script(self, script: str, arguments: list[str], source: object):
        path = self.folder / "schedule.json"
        path.write_text(json.dumps(source), encoding="utf-8")
        errors = io.StringIO()
        with patch.object(sys, "argv", [script, *arguments, str(path)]), \
                patch.object(kb_mcp, "call_tool", return_value={}) as call, \
                contextlib.redirect_stdout(io.StringIO()), contextlib.redirect_stderr(errors), \
                self.assertRaises(SystemExit) as result:
            runpy.run_path(str(SCRIPTS / "schedule" / script), run_name="__main__")
        return result.exception.code, call, errors.getvalue()

    def test_create_reads_script_files_and_fills_defaults(self) -> None:
        code, call, _ = self.run_script("create.py", [], self.source())

        self.assertEqual(0, code)
        call.assert_called_once_with("schedule_create", {"schedule": SENT})

    def test_update_takes_the_output_of_get(self) -> None:
        read = {**SENT, "id": ID, "revision": 3, "status": "Enabled", "upcoming": [], "updatedAt": "",
                "lastRun": None, "lastTaskId": None}

        _, call, _ = self.run_script("update.py", [ID, "3"], read)

        call.assert_called_once_with("schedule_update", {"scheduleId": ID, "revision": 3, "schedule": SENT})

    def test_a_wrong_file_is_refused_before_anything_is_sent(self) -> None:
        both, neither, misspelled = self.source(), self.source(), self.source()
        both["steps"][0]["scripts"][0]["script"] = "make"
        del neither["steps"][1]["agents"][0]["prompt"]
        misspelled["steps"][0]["scripts"][0]["timeout"] = 5
        for source, expected in [(both, "scriptFile"), (neither, "promptFile"), (misspelled, "timeout"), ([], "object")]:
            with self.subTest(expected=expected):
                code, call, errors = self.run_script("create.py", [], source)
                self.assertEqual(1, code)
                call.assert_not_called()
                self.assertIn(expected, errors)


if __name__ == "__main__":
    unittest.main()
