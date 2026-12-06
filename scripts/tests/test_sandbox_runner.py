from __future__ import annotations

import io
import json
import shutil
import sys
import tempfile
import time
import unittest
import urllib.error
import uuid
from pathlib import Path
from typing import Any, Dict, List, Optional
from unittest.mock import MagicMock

sys.path.insert(0, str(Path(__file__).resolve().parents[1]))

import sandbox  # noqa: E402

HAS_BASH = shutil.which("bash") is not None


class FakeKb:
    """The runner's view of the KB: open requests, claims and completions, all in memory."""

    def __init__(self, repository_paths: List[str]):
        self.paths = repository_paths
        self.requests: Dict[str, Dict[str, Any]] = {}
        self.completed: Dict[str, Dict[str, Any]] = {}
        self.fail_complete = False

    def add(self, repository: Path, script: str, weight: str = "None", timeout: float = 30,
            shell: str = "bash", status: str = "Requested", name: str = "build") -> str:
        request_id = str(uuid.uuid4())
        self.requests[request_id] = {
            "id": request_id, "actionName": name, "repositoryPath": str(repository), "shell": shell,
            "script": script, "weight": weight, "timeoutSeconds": timeout, "status": status,
            "outputFolder": f".sandbox/{name}_{request_id}",
            "requestedAt": f"2026-12-06T10:00:{len(self.requests):02d}Z",
        }
        return request_id

    def repository_paths(self) -> List[str]:
        return self.paths

    def open_requests(self, repository_paths: List[str]) -> List[Dict[str, Any]]:
        return sorted(
            (dict(request) for request in self.requests.values()
             if request["repositoryPath"] in repository_paths and request["status"] != "Completed"),
            key=lambda request: request["requestedAt"])

    def claim(self, request_id: str) -> Optional[Dict[str, Any]]:
        request = self.requests[request_id]
        if request["status"] != "Requested":
            return None
        request["status"] = "Claimed"
        return dict(request)

    def complete(self, request_id: str, outcome: str, exit_code: Optional[int],
                 duration_seconds: float, files: List[str]) -> None:
        if self.fail_complete:
            raise sandbox.KbError("KB is down")
        self.requests[request_id]["status"] = "Completed"
        self.completed[request_id] = {
            "outcome": outcome, "exitCode": exit_code, "duration": duration_seconds, "files": files}


@unittest.skipUnless(HAS_BASH, "needs bash")
class RunnerTests(unittest.TestCase):
    def setUp(self) -> None:
        self._temp = tempfile.TemporaryDirectory()
        root = Path(self._temp.name)
        self.repo = root / "repo-one"
        self.other = root / "repo-two"
        for repository in (self.repo, self.other):
            (repository / ".git" / "info").mkdir(parents=True)
        self.kb = FakeKb([str(self.repo), str(self.other), str(root / "not-on-this-host")])
        self.runner = sandbox.Runner(self.kb)

    def tearDown(self) -> None:
        self.runner.stop()
        self._temp.cleanup()

    def run_until_idle(self, seconds: float = 10) -> None:
        deadline = time.monotonic() + seconds
        self.runner.tick()
        while self.runner.running and time.monotonic() < deadline:
            time.sleep(0.05)
            self.runner.tick()

    def test_a_run_writes_its_output_folder_and_reports_its_files(self) -> None:
        request_id = self.kb.add(
            self.repo, 'echo built; echo diff > "$SANDBOX_OUTPUT_DIR/changes.diff"; pwd; exit 0')

        self.run_until_idle()

        result = self.kb.completed[request_id]
        self.assertEqual(("Succeeded", 0), (result["outcome"], result["exitCode"]))
        self.assertEqual(["changes.diff", "output.log"], result["files"])
        log = (self.repo / ".sandbox" / f"build_{request_id}" / "output.log").read_text()
        self.assertIn("built", log)
        self.assertIn(str(self.repo), log)
        self.assertIn("/.sandbox/", (self.repo / ".git" / "info" / "exclude").read_text().splitlines())

    def test_a_failing_script_reports_failed_with_its_exit_code(self) -> None:
        request_id = self.kb.add(self.repo, "echo broken >&2; exit 3")

        self.run_until_idle()

        self.assertEqual(("Failed", 3), (self.kb.completed[request_id]["outcome"],
                                         self.kb.completed[request_id]["exitCode"]))
        log = (self.repo / ".sandbox" / f"build_{request_id}" / "output.log").read_text()
        self.assertIn("broken", log)

    def test_a_script_past_its_timeout_is_stopped_with_everything_it_started(self) -> None:
        marker = Path(self._temp.name) / "child-survived"
        request_id = self.kb.add(
            self.repo, f'(sleep 2; touch "{marker}") & sleep 30', timeout=0.5)

        self.run_until_idle()
        time.sleep(2.5)

        self.assertEqual("TimedOut", self.kb.completed[request_id]["outcome"])
        self.assertFalse(marker.exists(), "the child process outlived the timeout")
        log = (self.repo / ".sandbox" / f"build_{request_id}" / "output.log").read_text()
        self.assertIn("timeout", log)

    def test_one_action_runs_per_repository_folder(self) -> None:
        first = self.kb.add(self.repo, "sleep 0.5")
        second = self.kb.add(self.repo, "true")
        elsewhere = self.kb.add(self.other, "sleep 0.5")

        self.runner.tick()

        self.assertEqual({first, elsewhere}, set(self.runner.running))
        self.assertEqual("Requested", self.kb.requests[second]["status"])
        self.run_until_idle()
        self.run_until_idle()
        self.assertIn(second, self.kb.completed)

    def test_one_heavy_action_runs_on_the_host(self) -> None:
        heavy = self.kb.add(self.repo, "sleep 0.5", weight="Heavy")
        other_heavy = self.kb.add(self.other, "true", weight="Heavy")

        self.runner.tick()

        self.assertEqual({heavy}, set(self.runner.running))
        self.assertEqual("Requested", self.kb.requests[other_heavy]["status"])
        self.run_until_idle()
        self.run_until_idle()
        self.assertIn(other_heavy, self.kb.completed)

    def test_a_missing_shell_or_folder_reports_could_not_start_without_an_exit_code(self) -> None:
        no_shell = self.kb.add(self.repo, "dir", shell="pwsh")
        self.runner = sandbox.Runner(self.kb, shell_resolver=lambda shell, script: None)
        gone = self.kb.add(self.other, "true")
        shutil.rmtree(self.other)
        self.runner.path_exists = lambda path: True

        self.run_until_idle()

        for request_id in (no_shell, gone):
            self.assertEqual(("CouldNotStart", None), (self.kb.completed[request_id]["outcome"],
                                                       self.kb.completed[request_id]["exitCode"]))
        log = (self.repo / ".sandbox" / f"build_{no_shell}" / "output.log").read_text()
        self.assertIn("not installed", log)

    def test_requests_claimed_before_a_restart_are_reported_failed(self) -> None:
        orphan = self.kb.add(self.repo, "true", status="Claimed")
        waiting = self.kb.add(self.repo, "true")

        self.runner.recover()

        self.assertEqual(("Failed", None), (self.kb.completed[orphan]["outcome"],
                                            self.kb.completed[orphan]["exitCode"]))
        self.assertNotIn(waiting, self.kb.completed)
        log = (self.repo / ".sandbox" / f"build_{orphan}" / "output.log").read_text()
        self.assertIn("restarted", log)

    def test_a_result_the_kb_did_not_take_is_reported_again(self) -> None:
        request_id = self.kb.add(self.repo, "true")
        self.kb.fail_complete = True
        self.run_until_idle()
        self.assertNotIn(request_id, self.kb.completed)

        self.kb.fail_complete = False
        self.runner.tick()

        self.assertEqual("Succeeded", self.kb.completed[request_id]["outcome"])

    def test_stopping_the_runner_stops_and_reports_running_actions(self) -> None:
        request_id = self.kb.add(self.repo, "sleep 30")
        self.runner.tick()

        self.runner.stop()

        self.assertEqual("Failed", self.kb.completed[request_id]["outcome"])
        self.assertEqual({}, self.runner.running)

    def test_the_exclude_line_is_added_once(self) -> None:
        exclude = self.repo / ".git" / "info" / "exclude"
        exclude.write_text("*.tmp")

        sandbox.ensure_sandbox_excluded(self.repo)
        sandbox.ensure_sandbox_excluded(self.repo)

        self.assertEqual("*.tmp\n/.sandbox/\n", exclude.read_text())


class KbClientTests(unittest.TestCase):
    def test_a_claim_someone_else_took_returns_nothing(self) -> None:
        def conflict(request, timeout):
            raise urllib.error.HTTPError(request.full_url, 409, "Conflict", {}, io.BytesIO(b"taken"))

        self.assertIsNone(sandbox.KbClient("http://kb", "key", urlopen=conflict).claim("abc"))

    def test_requests_carry_the_key_and_every_repository_path(self) -> None:
        seen = []

        def respond(request, timeout):
            seen.append(request)
            response = MagicMock()
            response.__enter__.return_value = response
            response.read.return_value = b"[]"
            return response

        sandbox.KbClient("http://kb/", "key", urlopen=respond).open_requests(["/a b", "C:\\repo"])

        self.assertEqual("Bearer key", seen[0].get_header("Authorization"))
        self.assertEqual(
            "http://kb/api/sandbox/runner/requests?repositoryPath=%2Fa+b&repositoryPath=C%3A%5Crepo",
            seen[0].full_url)

    def test_project_paths_are_read_from_every_page(self) -> None:
        pages = {
            "1": {"items": [{"repositoryPaths": ["/a"]}], "totalPages": 2},
            "2": {"items": [{"repositoryPaths": ["/b", "/c"]}], "totalPages": 2},
        }

        def respond(request, timeout):
            page = request.full_url.split("page=")[1].split("&")[0]
            response = MagicMock()
            response.__enter__.return_value = response
            response.read.return_value = json.dumps(pages[page]).encode()
            return response

        self.assertEqual(["/a", "/b", "/c"], sandbox.KbClient("http://kb", "key", urlopen=respond).repository_paths())


class ConfigTests(unittest.TestCase):
    def test_a_config_without_a_key_is_refused(self) -> None:
        with tempfile.TemporaryDirectory() as folder:
            path = Path(folder) / "config.json"
            path.write_text('{"kbUrl": "http://kb"}')
            with self.assertRaises(sandbox.ConfigError):
                sandbox.Config.load(path)

    def test_the_url_defaults_to_the_local_kb(self) -> None:
        with tempfile.TemporaryDirectory() as folder:
            path = Path(folder) / "config.json"
            path.write_text('{"runnerApiKey": "key"}')
            self.assertEqual("http://localhost:5231", sandbox.Config.load(path).kb_url)


if __name__ == "__main__":
    unittest.main()
