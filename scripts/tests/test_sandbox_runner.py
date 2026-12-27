from __future__ import annotations

import io
import json
import os
import shutil
import subprocess
import sys
import tempfile
import time
import unittest
import unittest.mock
import urllib.error
import uuid
from pathlib import Path
from typing import Any, Dict, List, Optional
from unittest.mock import MagicMock

sys.path.insert(0, str(Path(__file__).resolve().parents[1]))

import sandbox  # noqa: E402

HAS_BASH = shutil.which("bash") is not None


class FakeKb:
    """The runner's view of the KB: one queue of runs per repository folder and the completions, in memory."""

    def __init__(self, repository_paths: List[str]):
        self.paths = repository_paths
        self.queued: List[Dict[str, Any]] = []
        self.completed: Dict[str, Dict[str, Any]] = {}
        self.fail_complete = False
        self.fail_start = False
        self.started: List[str] = []

    def add(self, repository: Path, script: str, weight: str = "None", timeout: float = 30,
            shell: str = "bash", name: str = "build", root_task_id: Optional[str] = None) -> str:
        request_id = str(uuid.uuid4())
        self.queued.append({
            "id": request_id, "actionName": name, "repositoryPath": str(repository), "shell": shell,
            "script": script, "weight": weight, "timeoutSeconds": timeout,
            "outputFolder": f".sandbox/{name}_{request_id}", "rootTaskId": root_task_id,
        })
        return request_id

    def queued_ids(self) -> List[str]:
        return [request["id"] for request in self.queued]

    def repository_paths(self) -> List[str]:
        return self.paths

    def take_runs(self, repository_paths: List[str]) -> List[Dict[str, Any]]:
        taken = []
        for path in repository_paths:
            first = next((request for request in self.queued if request["repositoryPath"] == path), None)
            if first is not None:
                self.queued.remove(first)
                taken.append(dict(first))
        return taken

    def script_started(self, request: Dict[str, Any]) -> None:
        if self.fail_start:
            raise sandbox.KbError("KB is down")
        self.started.append(request["id"])

    def complete(self, request: Dict[str, Any], outcome: str, exit_code: Optional[int], files: List[str],
                 output: str) -> None:
        if self.fail_complete:
            raise sandbox.KbError("KB is down")
        self.completed[request["id"]] = {"outcome": outcome, "exitCode": exit_code, "files": files,
                                          "output": output}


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
        self.assertEqual("finished: succeeded, exit code 0", log.splitlines()[-1])
        self.assertIn(str(self.repo), log)
        self.assertIn("/.sandbox/", (self.repo / ".git" / "info" / "exclude").read_text().splitlines())

    def test_a_sequence_script_reports_its_start_and_its_last_lines(self) -> None:
        request_id = self.kb.add(self.repo, "seq 1 80; exit 2", name="script", root_task_id=str(uuid.uuid4()))

        self.run_until_idle()

        self.assertEqual([request_id], self.kb.started)
        result = self.kb.completed[request_id]
        self.assertEqual(("Failed", 2), (result["outcome"], result["exitCode"]))
        self.assertEqual([str(number) for number in range(31, 81)], result["output"].splitlines())

    def test_a_lost_start_report_does_not_stop_a_sequence_script(self) -> None:
        self.kb.fail_start = True
        request_id = self.kb.add(self.repo, "echo ok", name="script", root_task_id=str(uuid.uuid4()))

        self.run_until_idle()

        self.assertEqual(("Succeeded", "ok"),
                         (self.kb.completed[request_id]["outcome"], self.kb.completed[request_id]["output"]))

    def test_a_repeated_delivery_does_not_run_a_sequence_script_again(self) -> None:
        self.kb.add(self.repo, "echo run >> runs.txt", name="script", root_task_id=str(uuid.uuid4()))
        repeated = dict(self.kb.queued[0])
        self.run_until_idle()
        self.kb.queued.append(repeated)

        self.run_until_idle()

        self.assertEqual("run\n", (self.repo / "runs.txt").read_text())
        self.assertEqual(1, len(self.kb.started))

    def test_a_sequence_script_that_cannot_start_says_why(self) -> None:
        request_id = self.kb.add(self.repo, "echo", shell="fish", name="script", root_task_id=str(uuid.uuid4()))

        self.run_until_idle()

        self.assertEqual("CouldNotStart", self.kb.completed[request_id]["outcome"])
        self.assertIn("'fish' is not installed", self.kb.completed[request_id]["output"])
        self.assertEqual([], self.kb.started)

    def test_stopping_the_runner_interrupts_a_sequence_script_but_fails_a_host_action(self) -> None:
        script = self.kb.add(self.repo, "sleep 30", name="script", root_task_id=str(uuid.uuid4()))
        action = self.kb.add(self.other, "sleep 30")
        self.runner.tick()

        self.runner.stop()

        self.assertEqual("Interrupted", self.kb.completed[script]["outcome"])
        self.assertEqual("Failed", self.kb.completed[action]["outcome"])

    def test_script_reports_use_the_task_addresses(self) -> None:
        client = sandbox.KbClient("http://kb", "key", MagicMock())
        client._request = MagicMock()
        request = {"id": "s1", "rootTaskId": "r1"}

        client.script_started(request)
        client.complete(request, "Failed", 3, ["output.log"], "broken")
        client.complete({"id": "a1", "rootTaskId": None}, "Succeeded", 0, [], "")

        self.assertEqual([
            ("POST", "/api/agent-tasks/r1/scripts/s1/start", {}),
            ("POST", "/api/agent-tasks/r1/scripts/s1/end", {"outcome": "Failed", "exitCode": 3, "output": "broken"}),
        ], [call.args for call in client._request.call_args_list[:2]])
        self.assertEqual("/api/sandbox/runner/requests/a1/complete", client._request.call_args_list[2].args[1])

    def test_a_failing_script_reports_failed_with_its_exit_code(self) -> None:
        request_id = self.kb.add(self.repo, "echo broken >&2; exit 3")

        self.run_until_idle()

        self.assertEqual(("Failed", 3), (self.kb.completed[request_id]["outcome"],
                                         self.kb.completed[request_id]["exitCode"]))
        log = (self.repo / ".sandbox" / f"build_{request_id}" / "output.log").read_text()
        self.assertIn("broken", log)
        self.assertEqual("finished: failed, exit code 3", log.splitlines()[-1])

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
        self.assertIn("finished: timedOut, exit code ", log.splitlines()[-1])

    def test_one_action_runs_per_repository_folder(self) -> None:
        first = self.kb.add(self.repo, "sleep 0.5")
        second = self.kb.add(self.repo, "true")
        elsewhere = self.kb.add(self.other, "sleep 0.5")

        self.runner.tick()

        self.assertEqual({first, elsewhere}, set(self.runner.running))
        self.assertEqual([second], self.kb.queued_ids())
        self.run_until_idle()
        self.run_until_idle()
        self.assertIn(second, self.kb.completed)

    def test_one_heavy_action_runs_on_the_host(self) -> None:
        heavy = self.kb.add(self.repo, "sleep 0.5", weight="Heavy")
        other_heavy = self.kb.add(self.other, "true", weight="Heavy")

        self.runner.tick()

        self.assertEqual({heavy}, set(self.runner.running))
        self.assertEqual([other_heavy], [request["id"] for request in self.runner.waiting])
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
        self.assertEqual("finished: couldNotStart, exit code n/a", log.splitlines()[-1])

    def test_after_a_restart_running_runs_are_reported_failed_and_waiting_runs_start(self) -> None:
        journal = Path(self._temp.name) / "runs.json"
        self.runner = sandbox.Runner(self.kb, journal)
        heavy = self.kb.add(self.repo, "sleep 30", weight="Heavy")
        waiting = self.kb.add(self.other, "true", weight="Heavy")
        self.runner.tick()
        self.assertEqual(({heavy}, [waiting]), (set(self.runner.running), [r["id"] for r in self.runner.waiting]))
        for run in self.runner.running.values():
            sandbox.kill_process_tree(run.process)
            run.log.close()

        restarted = sandbox.Runner(self.kb, journal)
        restarted.recover()
        self.runner = restarted
        self.run_until_idle()

        self.assertEqual(("Failed", None), (self.kb.completed[heavy]["outcome"], self.kb.completed[heavy]["exitCode"]))
        log = (self.repo / ".sandbox" / f"build_{heavy}" / "output.log").read_text()
        self.assertIn("restarted", log)
        self.assertEqual("finished: failed, exit code n/a", log.splitlines()[-1])
        self.assertEqual("Succeeded", self.kb.completed[waiting]["outcome"])
        self.assertEqual([], self.kb.queued_ids())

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
        log = (self.repo / ".sandbox" / f"build_{request_id}" / "output.log").read_text()
        self.assertIn("finished: failed, exit code ", log.splitlines()[-1])

    def test_the_exclude_line_is_added_once(self) -> None:
        exclude = self.repo / ".git" / "info" / "exclude"
        exclude.write_text("*.tmp")

        sandbox.ensure_sandbox_excluded(self.repo)
        sandbox.ensure_sandbox_excluded(self.repo)

        self.assertEqual("*.tmp\n/.sandbox/\n", exclude.read_text())


class KbClientTests(unittest.TestCase):
    def test_managed_key_is_requested_for_the_project_and_sandbox(self) -> None:
        respond = MagicMock()
        respond.return_value.__enter__.return_value.read.return_value = b'{"sessionKey":"issued"}'

        key = sandbox.KbClient("http://kb", "runner-key", urlopen=respond).sandbox_session_key("p1", "s1")

        self.assertEqual("issued", key)
        request = respond.call_args.args[0]
        self.assertEqual("POST", request.get_method())
        self.assertEqual("http://kb/api/projects/p1/sandboxes/s1/session-key", request.full_url)
        self.assertEqual(b"{}", request.data)


    def test_requests_carry_the_key_and_every_repository_path(self) -> None:
        seen = []

        def respond(request, timeout):
            seen.append(request)
            response = MagicMock()
            response.__enter__.return_value = response
            response.read.return_value = b"[]"
            return response

        sandbox.KbClient("http://kb/", "key", urlopen=respond).take_runs(["/a b", "C:\\repo"])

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
    def test_a_missing_config_is_created_and_the_runner_waits_for_a_working_key(self) -> None:
        with tempfile.TemporaryDirectory() as folder:
            path = Path(folder) / "home" / "config.json"
            said: List[str] = []
            problems = iter(["runnerApiKey is not the key of an administrator agent.", None])

            def fill_key(_: float) -> None:
                path.write_text('{"kbUrl": "http://kb", "runnerApiKey": "key"}')

            config = sandbox.wait_for_config(
                path, check=lambda config: next(problems), sleep=fill_key, say=said.append)

            self.assertEqual("key", config.runner_api_key)
            self.assertIn("Created", said[0])
            self.assertIn("has no runnerApiKey", said[1])
            self.assertIn("not the key of an administrator", said[2])
            if os.name != "nt":
                self.assertEqual(0o600, path.stat().st_mode & 0o777)
                self.assertEqual(0o700, path.parent.stat().st_mode & 0o777)

    def test_a_working_config_is_used_at_once(self) -> None:
        with tempfile.TemporaryDirectory() as folder:
            path = Path(folder) / "config.json"
            path.write_text('{"runnerApiKey": "key"}')
            said: List[str] = []

            config = sandbox.wait_for_config(path, check=lambda config: None, sleep=self.fail, say=said.append)

            self.assertEqual(("http://localhost:5231", "key"), (config.kb_url, config.runner_api_key))
            self.assertEqual([], said)

    def test_the_same_problem_is_reported_once(self) -> None:
        with tempfile.TemporaryDirectory() as folder:
            path = Path(folder) / "config.json"
            path.write_text('{"runnerApiKey": "wrong"}')
            said: List[str] = []
            answers = iter(["The KB does not accept runnerApiKey."] * 3 + [None])

            sandbox.wait_for_config(path, check=lambda config: next(answers), sleep=lambda _: None, say=said.append)

            self.assertEqual(1, len(said))

    def test_key_problems_name_the_reason(self) -> None:
        config = sandbox.Config("http://kb", "key")
        for status, expected in ((401, "does not accept"), (403, "administrator"), (None, "cannot be reached")):
            with self.subTest(status=status):
                failing = MagicMock()
                failing.return_value.runner_sandboxes.side_effect = sandbox.KbError("failed", status)
                with unittest.mock.patch.object(sandbox, "KbClient", failing):
                    self.assertIn(expected, sandbox.key_problem(config))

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

    def test_the_model_defaults_to_gpt_6_1_sol(self) -> None:
        for text, expected in (('{"runnerApiKey": "key"}', "gpt-6.1-sol"),
                               ('{"runnerApiKey": "key", "model": "gpt-6-luna"}', "gpt-6-luna")):
            with self.subTest(text=text), tempfile.TemporaryDirectory() as folder:
                path = Path(folder) / "config.json"
                path.write_text(text)
                self.assertEqual(expected, sandbox.Config.load(path).model)


class FakeDocker:
    """Containers by name with their labels; records every docker command."""

    def __init__(self) -> None:
        self.containers: Dict[str, Dict[str, str]] = {}
        self.commands: List[List[str]] = []

    def __call__(self, arguments: List[str]) -> str:
        self.commands.append(arguments)
        verb = arguments[0]
        if verb == "image":
            return "sha256:image\n"
        if verb == "ps":
            return "".join(
                f"{name}\t{labels.get(sandbox.LABEL_ID, '')}\t{labels.get(sandbox.LABEL_HASH, '')}\n"
                for name, labels in self.containers.items() if labels.get(sandbox.LABEL_MANAGED) == "true")
        if verb == "create":
            name = arguments[arguments.index("--name") + 1]
            labels = dict(
                arguments[index + 1].split("=", 1)
                for index, value in enumerate(arguments) if value == "--label")
            self.containers[name] = labels
        if verb == "rm":
            self.containers.pop(arguments[-1], None)
        return ""

    def verbs(self) -> List[str]:
        return [command[0] for command in self.commands if command[0] not in ("image", "network", "ps")]


class FakeSandboxKb:
    def __init__(self) -> None:
        self.sandboxes: List[Dict[str, Any]] = []
        self.keys: List[str] = []

    def runner_sandboxes(self) -> List[Dict[str, Any]]:
        return self.sandboxes

    def session_key(self, agent_id: str) -> str:
        self.keys.append(agent_id)
        return f"key-{agent_id}"

    def sandbox_session_key(self, project_id: str, sandbox_id: str) -> str:
        self.keys.append(f"{project_id}/{sandbox_id}")
        return f"key-{project_id}-{sandbox_id}"


    def provision(self, project_id: str, sandbox_id: str) -> Dict[str, Any]:
        self.keys.append(f"{project_id}/{sandbox_id}")
        agent = next(entry["agentId"] for entry in self.sandboxes if entry["sandboxId"] == sandbox_id)
        return {"supervisorKey": "supervisor-secret", "agentKeys": {agent: "agent-secret"}}


class ContainerSyncTests(unittest.TestCase):
    def setUp(self) -> None:
        self._temp = tempfile.TemporaryDirectory()
        root = Path(self._temp.name)
        self.repo = root / "repo"
        self.repo.mkdir()
        codex = root / "codex"
        codex.mkdir()
        (codex / "auth.json").write_text("{}")
        self.docker = FakeDocker()
        self.kb = FakeSandboxKb()
        config = sandbox.Config("http://localhost:5231", "runner", "http://host.docker.internal:5231")
        self.sync = sandbox.ContainerSync(
            self.kb, config, root / "home", run_docker=self.docker, codex_home=codex)

    def tearDown(self) -> None:
        self._temp.cleanup()

    def add_sandbox(self, sandbox_id: str = "s1", agent_id: str = "a1", path: Optional[str] = None) -> Dict[str, Any]:
        entry = {"projectId": "p1", "sandboxId": sandbox_id, "agentId": agent_id, "agentCli": "Codex",
                 "repositoryPath": path or str(self.repo)}
        self.kb.sandboxes.append(entry)
        return entry

    def test_a_missing_container_is_created_with_the_repository_key_and_login(self) -> None:
        self.add_sandbox()

        self.sync.sync()

        self.assertEqual(["create", "start"], self.docker.verbs())
        create = next(command for command in self.docker.commands if command[0] == "create")
        self.assertIn(f"{self.repo}:/workspace", create)
        self.assertFalse(any("/workspace/.git" in arg for arg in create))
        self.assertIn(f"{Path(sandbox.__file__).resolve().parent}:/opt/Knowledge-Base-System/scripts:ro", create)
        self.assertNotIn("KB_API_KEY", " ".join(create))
        self.assertNotIn("secret", " ".join(create))
        self.assertIn("KB_MANAGED=1", create)
        self.assertEqual("knowledge-base-sandboxes", create[create.index("--network") + 1])
        self.assertNotIn("--publish", create)
        self.assertFalse(any(arg.startswith(("KB_REPOSITORY_PATH=", "KB_PROJECT_ID=", "KB_SANDBOX_ID=")) for arg in create))
        self.assertIn("KB_URL=http://host.docker.internal:5231", create)
        self.assertIn("CODEX_MODEL=gpt-6.1-sol", create)
        private = Path(self._temp.name) / "home" / "private" / "kb-sandbox-s1"
        self.assertIn(f"{private.resolve()}:/root/provision:ro", create)
        self.assertIn("kb-sandbox-s1-homes:/home/agents", create)
        self.assertEqual("{}", (private / "auth.json").read_text())
        self.assertEqual("agent-secret", json.loads((private / "provision.json").read_text())["agentKeys"]["a1"])

    def test_commits_in_the_container_carry_the_repository_git_identity(self) -> None:
        for command in (["init", "-q"], ["config", "user.name", "Test User"], ["config", "user.email", "test@example.com"]):
            subprocess.run(["git", "-C", str(self.repo), *command], check=True)
        self.add_sandbox()

        self.sync.sync()

        create = next(command for command in self.docker.commands if command[0] == "create")
        for entry in ("GIT_AUTHOR_NAME=Test User", "GIT_COMMITTER_NAME=Test User",
                      "GIT_AUTHOR_EMAIL=test@example.com", "GIT_COMMITTER_EMAIL=test@example.com"):
            self.assertIn(entry, create)

    def test_an_unchanged_container_is_left_running(self) -> None:
        self.add_sandbox()
        self.sync.sync()
        self.docker.commands.clear()

        self.sync.sync()

        self.assertEqual([], self.docker.verbs())
        self.assertEqual(["p1/s1"], self.kb.keys)

    def test_starting_the_runner_recreates_unchanged_containers_once(self) -> None:
        self.add_sandbox()
        self.sync.sync()
        self.docker.commands.clear()
        (self.sync.codex_home / "auth.json").write_text("new login", encoding="utf-8")

        self.sync.recreate_all = True
        self.sync.sync()
        self.sync.sync()

        self.assertEqual(["rm", "create", "start"], self.docker.verbs())
        copied = self.sync.home / "private" / "kb-sandbox-s1" / "auth.json"
        self.assertEqual("new login", copied.read_text(encoding="utf-8"))

    def test_starting_without_a_codex_login_keeps_the_containers_until_there_is_one(self) -> None:
        self.add_sandbox()
        self.sync.sync()
        self.docker.commands.clear()
        login = self.sync.codex_home / "auth.json"
        login.unlink()

        self.sync.recreate_all = True
        self.sync.sync()
        self.assertEqual([], self.docker.verbs())

        login.write_text("new login", encoding="utf-8")
        self.sync.sync()
        self.assertEqual(["rm", "create", "start"], self.docker.verbs())

    def test_without_the_network_no_container_is_removed(self) -> None:
        entry = self.add_sandbox()
        self.sync.sync()
        entry["agentId"] = "a2"

        def no_network(arguments: List[str]) -> str:
            if arguments[0] == "network":
                raise sandbox.DockerError("network not found")
            return self.docker(arguments)

        self.sync.run_docker = no_network
        with self.assertRaises(sandbox.DockerError):
            self.sync.sync()
        self.assertEqual({"kb-sandbox-s1"}, set(self.docker.containers))

    def test_one_off_container_keeps_its_account_key_and_host_path(self) -> None:
        entry = self.add_sandbox()
        self.sync.create(entry, "image", managed=False)
        create = self.docker.commands[-2]
        self.assertIn("KB_API_KEY=key-a1", create)
        self.assertIn(sandbox.SCRIPTS_MOUNT, create)
        self.assertIn("KB_PROJECT_ID=p1", create)
        self.assertIn("KB_SANDBOX_ID=s1", create)
        self.assertIn(f"KB_REPOSITORY_PATH={self.repo}", create)

    def test_changing_projects_refreshes_the_managed_key(self) -> None:
        entry = self.add_sandbox()
        self.sync.sync()
        entry["projectId"] = "p2"
        self.sync.sync()
        self.assertEqual(["p1/s1", "p2/s1"], self.kb.keys)

    def test_a_changed_sandbox_is_recreated_and_a_removed_one_is_removed(self) -> None:
        changed = self.add_sandbox()
        self.add_sandbox("s2", "a2")
        self.sync.sync()
        self.docker.commands.clear()

        changed["agentId"] = "a3"
        self.kb.sandboxes.pop()
        self.sync.sync()

        self.assertEqual(["rm", "rm", "create", "start"], self.docker.verbs())
        self.assertEqual({"kb-sandbox-s1"}, set(self.docker.containers))

    def test_a_new_model_recreates_the_containers(self) -> None:
        self.add_sandbox()
        self.sync.sync()
        self.docker.commands.clear()

        self.sync.config.model = "gpt-6-luna"
        self.sync.sync()

        self.assertEqual(["rm", "create", "start"], self.docker.verbs())
        self.assertIn("CODEX_MODEL=gpt-6-luna", self.docker.commands[-2])

    def test_a_changed_agent_model_recreates_the_container(self) -> None:
        sandbox = self.add_sandbox()
        sandbox["agentModels"] = {"a1": {"model": "", "reasoning": ""}}
        self.sync.sync()
        self.docker.commands.clear()

        self.sync.sync()
        self.assertEqual([], self.docker.verbs())

        sandbox["agentModels"] = {"a1": {"model": "gpt-6.1-luna", "reasoning": "high"}}
        self.sync.sync()

        self.assertEqual(["rm", "create", "start"], self.docker.verbs())

    def test_repositories_not_on_this_host_and_one_off_containers_are_left_alone(self) -> None:
        self.add_sandbox(path=str(Path(self._temp.name) / "elsewhere"))
        self.docker.containers["kb-sandbox-oneoff"] = {sandbox.LABEL_ID: "oneoff", sandbox.LABEL_MANAGED: "false"}

        self.sync.sync()

        self.assertEqual([], self.docker.verbs())
        self.assertIn("kb-sandbox-oneoff", self.docker.containers)

    def test_without_a_codex_login_nothing_is_created(self) -> None:
        self.add_sandbox()
        (self.sync.codex_home / "auth.json").unlink()

        self.sync.sync()

        self.assertEqual([], self.docker.verbs())
        self.assertEqual([], self.kb.keys)

    def test_the_image_is_built_from_the_repository_and_a_failed_build_is_not_fatal(self) -> None:
        for fails in (False, True):
            with self.subTest(fails=fails):
                commands: List[List[str]] = []

                def run_docker(arguments: List[str]) -> str:
                    commands.append(arguments)
                    if fails:
                        raise sandbox.DockerError("build failed")
                    return ""

                sandbox.build_image("kb-sandbox-codex", run_docker)

                self.assertEqual([["build", "-f", str(sandbox.DOCKERFILE), "-t", "kb-sandbox-codex",
                                   str(sandbox.REPOSITORY_ROOT)]], commands)
                self.assertTrue(sandbox.DOCKERFILE.is_file())

    def test_containers_reach_the_kb_through_the_docker_host(self) -> None:
        with tempfile.TemporaryDirectory() as folder:
            path = Path(folder) / "config.json"
            path.write_text('{"runnerApiKey": "key"}')
            self.assertEqual("http://host.docker.internal:5231", sandbox.Config.load(path).container_kb_url)


if __name__ == "__main__":
    unittest.main()
