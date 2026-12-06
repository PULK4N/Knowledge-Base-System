"""Sandbox agents on this host.

    python scripts/sandbox.py runner [--once]

The runner runs the host actions sandbox agents request through the Knowledge Base. It polls the
KB for open requests in the project repositories that exist on this machine, claims them, runs
each request's script in its repository folder, and reports how it ended. One action runs at a
time per repository folder, and one Heavy action at a time on the whole host.

Configuration is read from ~/.kb-sandbox/config.json (KB_SANDBOX_HOME moves ~/.kb-sandbox):

    { "kbUrl": "http://localhost:5231", "runnerApiKey": "<session key of an administrator agent>" }

The log is ~/.kb-sandbox/logs/runner.log, rotated daily and kept for 7 days. Runs on Windows and
Linux.
"""
from __future__ import annotations

import argparse
import json
import logging
import logging.handlers
import os
import shutil
import signal
import subprocess
import sys
import time
import urllib.error
import urllib.parse
import urllib.request
from dataclasses import dataclass, field
from pathlib import Path
from typing import Any, Callable, Dict, List, Optional

POLL_SECONDS = 2.0
PROJECT_REFRESH_SECONDS = 60.0
HEAVY = "Heavy"
REQUESTED = "Requested"
CLAIMED = "Claimed"
OUTPUT_LOG = "output.log"
EXCLUDE_LINE = "/.sandbox/"

LOGGER = logging.getLogger("kb-sandbox")


class ConfigError(Exception):
    pass


def sandbox_home() -> Path:
    override = os.environ.get("KB_SANDBOX_HOME", "").strip()
    return Path(override) if override else Path.home() / ".kb-sandbox"


@dataclass
class Config:
    kb_url: str
    runner_api_key: str

    @staticmethod
    def load(path: Path) -> "Config":
        try:
            data = json.loads(path.read_text(encoding="utf-8"))
        except FileNotFoundError:
            raise ConfigError(
                f"{path} does not exist. Create it with "
                '{"kbUrl": "http://localhost:5231", "runnerApiKey": "<administrator agent key>"}.'
            )
        except json.JSONDecodeError as error:
            raise ConfigError(f"{path} is not valid JSON: {error}")

        kb_url = str(data.get("kbUrl") or "http://localhost:5231").rstrip("/")
        key = str(data.get("runnerApiKey") or "").strip()
        if not key:
            raise ConfigError(f"{path} has no runnerApiKey.")
        return Config(kb_url, key)


class KbError(Exception):
    pass


class KbClient:
    """The runner's calls to the Knowledge Base REST API, as an administrator agent."""

    def __init__(self, base_url: str, api_key: str, urlopen: Callable[..., Any] = urllib.request.urlopen):
        self._base_url = base_url.rstrip("/")
        self._api_key = api_key
        self._urlopen = urlopen

    def repository_paths(self) -> List[str]:
        paths: List[str] = []
        page = 1
        while True:
            result = self._request("GET", f"/api/policies/projects?page={page}&pageSize=100")
            for project in result.get("items", []):
                paths.extend(project.get("repositoryPaths", []))
            if page >= int(result.get("totalPages", 1)):
                return paths
            page += 1

    def open_requests(self, repository_paths: List[str]) -> List[Dict[str, Any]]:
        if not repository_paths:
            return []
        query = urllib.parse.urlencode([("repositoryPath", path) for path in repository_paths])
        return self._request("GET", f"/api/sandbox/runner/requests?{query}")

    def claim(self, request_id: str) -> Optional[Dict[str, Any]]:
        """The request, or None when someone else already took it."""
        try:
            return self._request("POST", f"/api/sandbox/runner/requests/{request_id}/claim", {})
        except _HttpConflict:
            return None

    def complete(
        self,
        request_id: str,
        outcome: str,
        exit_code: Optional[int],
        duration_seconds: float,
        files: List[str],
    ) -> None:
        try:
            self._request(
                "POST",
                f"/api/sandbox/runner/requests/{request_id}/complete",
                {
                    "outcome": outcome,
                    "exitCode": exit_code,
                    "durationSeconds": round(duration_seconds, 3),
                    "files": files,
                },
            )
        except _HttpConflict:
            # Already completed, for example by an earlier attempt whose answer was lost.
            LOGGER.warning("Request %s was already completed.", request_id)

    def _request(self, method: str, path: str, body: Optional[Dict[str, Any]] = None) -> Any:
        data = None if body is None else json.dumps(body).encode("utf-8")
        request = urllib.request.Request(self._base_url + path, data=data, method=method)
        request.add_header("Authorization", f"Bearer {self._api_key}")
        request.add_header("Accept", "application/json")
        if data is not None:
            request.add_header("Content-Type", "application/json")
        try:
            with self._urlopen(request, timeout=30) as response:
                text = response.read().decode("utf-8")
        except urllib.error.HTTPError as error:
            detail = error.read().decode("utf-8", "replace")
            if error.code == 409:
                raise _HttpConflict(detail)
            raise KbError(f"{method} {path} failed with HTTP {error.code}: {detail}")
        except urllib.error.URLError as error:
            raise KbError(f"{method} {path} failed: {error.reason}")
        return json.loads(text) if text.strip() else None


class _HttpConflict(Exception):
    pass


def resolve_shell(shell: str, script: str) -> Optional[List[str]]:
    """The command line that runs the script, or None when this machine has no such shell."""
    if shell == "bash":
        executable = shutil.which("bash")
        return None if executable is None else [executable, "-c", script]
    if shell == "pwsh":
        executable = shutil.which("pwsh") or (shutil.which("powershell") if os.name == "nt" else None)
        return None if executable is None else [executable, "-NoProfile", "-NonInteractive", "-Command", script]
    return None


def start_process(command: List[str], cwd: str, env: Dict[str, str], output) -> subprocess.Popen:
    """Starts the script in its own process group, so a timeout can stop everything it started."""
    if os.name == "nt":
        return subprocess.Popen(
            command, cwd=cwd, env=env, stdin=subprocess.DEVNULL, stdout=output, stderr=subprocess.STDOUT,
            creationflags=subprocess.CREATE_NEW_PROCESS_GROUP,
        )
    return subprocess.Popen(
        command, cwd=cwd, env=env, stdin=subprocess.DEVNULL, stdout=output, stderr=subprocess.STDOUT,
        start_new_session=True,
    )


def kill_process_tree(process: subprocess.Popen) -> None:
    if process.poll() is not None:
        return
    if os.name == "nt":
        subprocess.run(
            ["taskkill", "/T", "/F", "/PID", str(process.pid)],
            stdout=subprocess.DEVNULL, stderr=subprocess.DEVNULL, check=False,
        )
    else:
        try:
            os.killpg(process.pid, signal.SIGKILL)
        except ProcessLookupError:
            pass
    try:
        process.wait(timeout=10)
    except subprocess.TimeoutExpired:
        process.kill()
        process.wait()


def ensure_sandbox_excluded(repository: Path) -> None:
    """Keeps .sandbox/ out of git status without touching the repository's .gitignore."""
    git_dir = repository / ".git"
    if not git_dir.is_dir():
        return
    exclude = git_dir / "info" / "exclude"
    current = exclude.read_text(encoding="utf-8") if exclude.exists() else ""
    if EXCLUDE_LINE in current.splitlines():
        return
    exclude.parent.mkdir(parents=True, exist_ok=True)
    separator = "" if current == "" or current.endswith("\n") else "\n"
    exclude.write_text(current + separator + EXCLUDE_LINE + "\n", encoding="utf-8")


def list_files(folder: Path) -> List[str]:
    if not folder.is_dir():
        return []
    return sorted(path.relative_to(folder).as_posix() for path in folder.rglob("*") if path.is_file())


@dataclass
class Run:
    request: Dict[str, Any]
    output_dir: Path
    process: Optional[subprocess.Popen] = None
    log: Any = None
    started: float = 0.0
    timed_out: bool = False

    @property
    def request_id(self) -> str:
        return str(self.request["id"])

    @property
    def repository_path(self) -> str:
        return str(self.request["repositoryPath"])

    @property
    def is_heavy(self) -> bool:
        return self.request.get("weight") == HEAVY


@dataclass
class Completion:
    request_id: str
    outcome: str
    exit_code: Optional[int]
    duration_seconds: float
    files: List[str]


@dataclass
class Runner:
    client: Any
    clock: Callable[[], float] = time.monotonic
    path_exists: Callable[[str], bool] = os.path.isdir
    shell_resolver: Callable[[str, str], Optional[List[str]]] = resolve_shell
    running: Dict[str, Run] = field(default_factory=dict)
    unreported: List[Completion] = field(default_factory=list)
    _paths: List[str] = field(default_factory=list)
    _paths_loaded_at: Optional[float] = None

    def recover(self) -> None:
        """Completes, as failed, requests this host claimed but never finished before a restart."""
        for request in self.client.open_requests(self.local_paths()):
            if request.get("status") != CLAIMED or str(request["id"]) in self.running:
                continue
            run = Run(request, self._output_dir(request))
            try:
                run.output_dir.mkdir(parents=True, exist_ok=True)
                with open(run.output_dir / OUTPUT_LOG, "a", encoding="utf-8") as log:
                    log.write("\nThe runner restarted while this action was running; it did not finish.\n")
            except OSError as error:
                LOGGER.warning("Could not write to %s: %s", run.output_dir, error)
            LOGGER.info("Request %s (%s) was claimed before a restart; reporting it failed.",
                        run.request_id, request.get("actionName"))
            self._report(Completion(run.request_id, "Failed", None, 0.0, list_files(run.output_dir)))

    def tick(self) -> None:
        self._retry_unreported()
        self._finish_runs()
        self._start_runs()

    def local_paths(self) -> List[str]:
        now = self.clock()
        if self._paths_loaded_at is None or now - self._paths_loaded_at >= PROJECT_REFRESH_SECONDS:
            self._paths = sorted({path for path in self.client.repository_paths() if self.path_exists(path)})
            self._paths_loaded_at = now
        return self._paths

    def _start_runs(self) -> None:
        busy_paths = {run.repository_path for run in self.running.values()}
        heavy_running = any(run.is_heavy for run in self.running.values())
        for request in self.client.open_requests(self.local_paths()):
            if request.get("status") != REQUESTED:
                continue
            if request["repositoryPath"] in busy_paths:
                continue
            if request.get("weight") == HEAVY and heavy_running:
                continue

            claimed = self.client.claim(str(request["id"]))
            if claimed is None:
                continue
            run = self._start(claimed)
            if run is None:
                continue
            busy_paths.add(run.repository_path)
            heavy_running = heavy_running or run.is_heavy

    def _start(self, request: Dict[str, Any]) -> Optional[Run]:
        run = Run(request, self._output_dir(request))
        run.started = self.clock()
        LOGGER.info("Starting %s (%s) in %s.", request.get("actionName"), run.request_id, run.repository_path)

        repository = Path(run.repository_path)
        command = self.shell_resolver(str(request.get("shell")), str(request.get("script")))
        reason = None
        if not repository.is_dir():
            reason = f"The repository folder {repository} does not exist on this host."
        elif command is None:
            reason = f"The shell '{request.get('shell')}' is not installed on this host."
        if reason is None:
            try:
                ensure_sandbox_excluded(repository)
                run.output_dir.mkdir(parents=True, exist_ok=True)
                run.log = open(run.output_dir / OUTPUT_LOG, "wb")
                env = dict(os.environ)
                env["SANDBOX_OUTPUT_DIR"] = str(run.output_dir)
                env["SANDBOX_ACTION_ID"] = run.request_id
                env["SANDBOX_ACTION_NAME"] = str(request.get("actionName"))
                run.process = start_process(command, str(repository), env, run.log)
            except OSError as error:
                reason = f"The action could not start: {error}"
                if run.log is not None:
                    run.log.close()
                    run.log = None

        if reason is not None:
            LOGGER.warning("Request %s could not start: %s", run.request_id, reason)
            self._write_note(run, reason)
            self._report(Completion(run.request_id, "CouldNotStart", None, 0.0, list_files(run.output_dir)))
            return None

        self.running[run.request_id] = run
        return run

    def _finish_runs(self) -> None:
        for run in list(self.running.values()):
            assert run.process is not None
            elapsed = self.clock() - run.started
            if run.process.poll() is None and elapsed >= float(run.request.get("timeoutSeconds") or 0):
                LOGGER.warning("Request %s ran past its timeout; stopping it.", run.request_id)
                kill_process_tree(run.process)
                run.timed_out = True
            exit_code = run.process.poll()
            if exit_code is None:
                continue

            run.log.close()
            if run.timed_out:
                self._write_note(run, f"Stopped after the action's timeout of {run.request.get('timeoutSeconds')} s.")
            del self.running[run.request_id]
            outcome = "TimedOut" if run.timed_out else "Succeeded" if exit_code == 0 else "Failed"
            LOGGER.info("Request %s finished: %s, exit code %s.", run.request_id, outcome, exit_code)
            self._report(Completion(
                run.request_id, outcome, exit_code, self.clock() - run.started, list_files(run.output_dir)))

    def stop(self) -> None:
        """Stops every running action and reports it failed, so nothing is left claimed."""
        for run in list(self.running.values()):
            assert run.process is not None
            kill_process_tree(run.process)
            run.log.close()
            self._write_note(run, "The runner was stopped while this action was running.")
            del self.running[run.request_id]
            self._report(Completion(
                run.request_id, "Failed", run.process.returncode, self.clock() - run.started,
                list_files(run.output_dir)))

    def _report(self, completion: Completion) -> None:
        try:
            self.client.complete(
                completion.request_id, completion.outcome, completion.exit_code,
                completion.duration_seconds, completion.files)
        except KbError as error:
            LOGGER.warning("Could not report request %s, retrying later: %s", completion.request_id, error)
            self.unreported.append(completion)

    def _retry_unreported(self) -> None:
        pending, self.unreported = self.unreported, []
        for completion in pending:
            self._report(completion)

    def _write_note(self, run: Run, text: str) -> None:
        try:
            run.output_dir.mkdir(parents=True, exist_ok=True)
            with open(run.output_dir / OUTPUT_LOG, "a", encoding="utf-8") as log:
                log.write(f"\n{text}\n")
        except OSError as error:
            LOGGER.warning("Could not write to %s: %s", run.output_dir, error)

    @staticmethod
    def _output_dir(request: Dict[str, Any]) -> Path:
        return Path(str(request["repositoryPath"])) / str(request["outputFolder"])


def configure_logging(home: Path) -> None:
    logs = home / "logs"
    logs.mkdir(parents=True, exist_ok=True)
    formatter = logging.Formatter("%(asctime)s %(levelname)s %(message)s")
    file_handler = logging.handlers.TimedRotatingFileHandler(
        logs / "runner.log", when="midnight", backupCount=7, encoding="utf-8")
    file_handler.setFormatter(formatter)
    console = logging.StreamHandler(sys.stderr)
    console.setFormatter(formatter)
    LOGGER.handlers[:] = [file_handler, console]
    LOGGER.setLevel(logging.INFO)


def run_runner(config: Config, once: bool) -> int:
    runner = Runner(KbClient(config.kb_url, config.runner_api_key))
    LOGGER.info("Runner started against %s.", config.kb_url)
    recovered = False
    try:
        while True:
            try:
                if not recovered:
                    runner.recover()
                    recovered = True
                runner.tick()
            except KbError as error:
                LOGGER.warning("%s", error)
            if once and not runner.running:
                return 0
            time.sleep(POLL_SECONDS)
    except KeyboardInterrupt:
        LOGGER.info("Runner stopping; stopping %d running action(s).", len(runner.running))
        runner.stop()
        return 0


def main(argv: Optional[List[str]] = None) -> int:
    parser = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    commands = parser.add_subparsers(dest="command", required=True)
    runner = commands.add_parser("runner", help="Run requested host actions until stopped.")
    runner.add_argument("--once", action="store_true", help="Stop once nothing is running.")
    runner.add_argument("--config", type=Path, help="Config file; default ~/.kb-sandbox/config.json.")
    arguments = parser.parse_args(argv)

    home = sandbox_home()
    try:
        config = Config.load(arguments.config or home / "config.json")
    except ConfigError as error:
        print(error, file=sys.stderr)
        return 1

    configure_logging(home)
    return run_runner(config, arguments.once)


if __name__ == "__main__":
    sys.exit(main())
