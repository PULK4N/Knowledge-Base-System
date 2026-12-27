"""Sandbox agents on this host.

    python scripts/sandbox.py runner [--once]
    python scripts/sandbox.py create --agent-id <id> --repository <path>

The runner runs the host actions sandbox agents request through the Knowledge Base. It takes queued
runs from the KB for the project repositories that exist on this machine, runs each run's script in
its repository folder, and reports how it ended. One action runs at a time per repository folder,
and one Heavy action at a time on the whole host. A run is taken from the KB only once, so the
runner keeps the runs it holds in ~/.kb-sandbox/runs.json; after a restart it reports the runs that
were running as failed and starts the ones that were waiting.

On start the runner rebuilds the sandbox image from this repository and recreates every container it
manages, so they get this host's current Codex login; agent turns that are running stop. The runner
also keeps one container per sandbox of every project with auto-create on, for repositories on this
machine: it creates missing ones, recreates changed ones and removes containers whose sandbox is gone. `create` starts a one-off container the runner leaves alone.

Configuration is read from ~/.kb-sandbox/config.json (KB_SANDBOX_HOME moves ~/.kb-sandbox):

    { "kbUrl": "http://localhost:5231", "runnerApiKey": "<session key of an administrator agent>" }

Optional: "containerKbUrl" (how containers reach the KB; default kbUrl with localhost replaced by
host.docker.internal), "image" (default kb-sandbox-codex, built from
integrations/sandbox/Dockerfile) and "model" (the Codex model the agents run; default
gpt-6.1-sol; an agent's own model, set on the agent in the KB, replaces it for that agent in managed
containers). Changing either model recreates the containers.

The log is ~/.kb-sandbox/logs/runner.log, rotated daily and kept for 7 days. Runs on Windows and
Linux.
"""
from __future__ import annotations

import argparse
import hashlib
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
import uuid
from dataclasses import dataclass, field
from pathlib import Path
from typing import Any, Callable, Dict, List, Optional

POLL_SECONDS = 2.0
SYNC_SECONDS = 30.0
DEFAULT_IMAGE = "kb-sandbox-codex"
DEFAULT_MODEL = "gpt-6.1-sol"
LABEL_ID = "kb-sandbox.id"
LABEL_HASH = "kb-sandbox.hash"
LABEL_MANAGED = "kb-sandbox.managed"
SCRIPTS_MOUNT = f"{Path(__file__).resolve().parent}:/opt/Knowledge-Base-System/scripts:ro"
CONTAINER_HOME = "/home/sandbox"
# docker-compose.yml creates it; the KB API calls the managed containers over it.
SANDBOX_NETWORK = "knowledge-base-sandboxes"
PROJECT_REFRESH_SECONDS = 60.0
HEAVY = "Heavy"
OUTPUT_LOG = "output.log"
TAIL_LINES = 50
TAIL_CHARACTERS = 10_000
TAIL_BYTES = 64 * 1024
EXCLUDE_LINE = "/.sandbox/"

REPOSITORY_ROOT = Path(__file__).resolve().parents[1]
DOCKERFILE = REPOSITORY_ROOT / "integrations" / "sandbox" / "Dockerfile"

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
    container_kb_url: str = ""
    image: str = DEFAULT_IMAGE
    model: str = DEFAULT_MODEL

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
        container_url = str(data.get("containerKbUrl") or "").rstrip("/") or (
            kb_url.replace("://localhost", "://host.docker.internal").replace("://127.0.0.1", "://host.docker.internal"))
        return Config(kb_url, key, container_url, str(data.get("image") or DEFAULT_IMAGE),
                      str(data.get("model") or "").strip() or DEFAULT_MODEL)


CONFIG_TEMPLATE = {"kbUrl": "http://localhost:5231", "runnerApiKey": ""}
CONFIG_CHECK_SECONDS = 5.0


def create_config_template(path: Path) -> None:
    """Writes a config with an empty key that only the current user can read."""
    if not path.parent.exists():
        path.parent.mkdir(parents=True)
        if os.name != "nt":
            os.chmod(path.parent, 0o700)
    path.write_text(json.dumps(CONFIG_TEMPLATE, indent=2) + "\n", encoding="utf-8")
    if os.name != "nt":
        os.chmod(path, 0o600)


def key_problem(config: Config) -> Optional[str]:
    """Why the runner cannot work with this config's key, or None when it can."""
    try:
        KbClient(config.kb_url, config.runner_api_key).runner_sandboxes()
    except KbError as error:
        if error.status == 401:
            return "The KB does not accept runnerApiKey."
        if error.status == 403:
            return "runnerApiKey is not the key of an administrator agent."
        return f"The KB cannot be reached: {error}"
    return None


def wait_for_config(
    path: Path,
    check: Callable[[Config], Optional[str]] = key_problem,
    sleep: Callable[[float], None] = time.sleep,
    say: Callable[[str], None] = lambda text: print(text, file=sys.stderr, flush=True),
) -> Config:
    """Creates the config when it is missing, then waits until it holds a working administrator key."""
    if not path.exists():
        create_config_template(path)
        say(f"Created {path}. Put the key of an administrator agent in runnerApiKey "
            "(Administration > Users, generate a key); the runner starts once the key works.")
    reported = None
    while True:
        try:
            config = Config.load(path)
            problem = check(config)
        except ConfigError as error:
            problem = str(error)
        if problem is None:
            return config
        if problem != reported:
            say(f"{problem} Waiting for {path} to be fixed (Ctrl+C stops).")
            reported = problem
        sleep(CONFIG_CHECK_SECONDS)


class KbError(Exception):
    def __init__(self, message: str, status: Optional[int] = None):
        super().__init__(message)
        self.status = status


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

    def runner_sandboxes(self) -> List[Dict[str, Any]]:
        return self._request("GET", "/api/sandbox/runner/sandboxes") or []

    def session_key(self, agent_id: str) -> str:
        return str(self._request("POST", f"/api/agents/{agent_id}/session-keys", {})["sessionKey"])

    def sandbox_session_key(self, project_id: str, sandbox_id: str) -> str:
        path = f"/api/projects/{project_id}/sandboxes/{sandbox_id}/session-key"
        return str(self._request("POST", path, {})["sessionKey"])

    def provision(self, project_id: str, sandbox_id: str) -> Dict[str, Any]:
        return self._request("POST", f"/api/projects/{project_id}/sandboxes/{sandbox_id}/provision", {})

    def take_runs(self, repository_paths: List[str]) -> List[Dict[str, Any]]:
        """At most one queued run per folder; the KB hands each run out once."""
        if not repository_paths:
            return []
        query = urllib.parse.urlencode([("repositoryPath", path) for path in repository_paths])
        return self._request("GET", f"/api/sandbox/runner/requests?{query}") or []

    def script_started(self, request: Dict[str, Any]) -> None:
        self._request("POST", f"/api/agent-tasks/{request['rootTaskId']}/scripts/{request['id']}/start", {})

    def complete(self, request: Dict[str, Any], outcome: str, exit_code: Optional[int], files: List[str],
                 output: str) -> None:
        if is_task_script(request):
            self._request(
                "POST",
                f"/api/agent-tasks/{request['rootTaskId']}/scripts/{request['id']}/end",
                {"outcome": outcome, "exitCode": exit_code, "output": output},
            )
            return
        self._request(
            "POST",
            f"/api/sandbox/runner/requests/{request['id']}/complete",
            {"request": request, "outcome": outcome, "exitCode": exit_code, "files": files},
        )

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
            raise KbError(f"{method} {path} failed with HTTP {error.code}: {detail}", error.code)
        except urllib.error.URLError as error:
            raise KbError(f"{method} {path} failed: {error.reason}")
        return json.loads(text) if text.strip() else None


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


def is_task_script(request: Dict[str, Any]) -> bool:
    """A script of a sequence. Its start and result go to the task instead of to an agent."""
    return bool(request.get("rootTaskId"))


def read_tail(log: Path) -> str:
    """The last lines of a run's log, short enough to store with the task."""
    if not log.is_file():
        return ""
    with open(log, "rb") as stream:
        stream.seek(max(0, log.stat().st_size - TAIL_BYTES))
        text = stream.read().decode("utf-8", "replace")
    return "\n".join(text.splitlines()[-TAIL_LINES:]).strip()[-TAIL_CHARACTERS:]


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
    request: Dict[str, Any]
    outcome: str
    exit_code: Optional[int]
    files: List[str]
    # Missing in journals written before scripts of sequences existed.
    output: str = ""


@dataclass
class Runner:
    client: Any
    journal: Optional[Path] = None
    clock: Callable[[], float] = time.monotonic
    path_exists: Callable[[str], bool] = os.path.isdir
    shell_resolver: Callable[[str, str], Optional[List[str]]] = resolve_shell
    running: Dict[str, Run] = field(default_factory=dict)
    waiting: List[Dict[str, Any]] = field(default_factory=list)
    unreported: List[Completion] = field(default_factory=list)
    _paths: List[str] = field(default_factory=list)
    _paths_loaded_at: Optional[float] = None

    def recover(self) -> None:
        """Reads the runs held before a restart: running ones are reported failed, waiting ones wait again."""
        if self.journal is None or not self.journal.is_file():
            return
        held = json.loads(self.journal.read_text(encoding="utf-8"))
        self.waiting = held.get("waiting", [])
        self.unreported = [Completion(**completion) for completion in held.get("unreported", [])]
        for request in held.get("running", []):
            run = Run(request, self._output_dir(request))
            LOGGER.info("Request %s (%s) was running before a restart; reporting it failed.",
                        run.request_id, request.get("actionName"))
            self._write_note(run, "The runner restarted while this action was running; it did not finish.")
            self.unreported.append(self._end(run, self._interrupted(request), None))
        self._save()
        self._retry_unreported()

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
        held_paths = busy_paths | {str(request["repositoryPath"]) for request in self.waiting}
        idle_paths = [path for path in self.local_paths() if path not in held_paths]
        candidates, self.waiting = self.waiting + self.client.take_runs(idle_paths), []
        for request in candidates:
            heavy = request.get("weight") == HEAVY
            if request["repositoryPath"] in busy_paths or (heavy and heavy_running):
                self.waiting.append(request)
                continue
            run = self._start(request)
            if run is None:
                continue
            busy_paths.add(run.repository_path)
            heavy_running = heavy_running or run.is_heavy
        self._save()

    def _start(self, request: Dict[str, Any]) -> Optional[Run]:
        run = Run(request, self._output_dir(request))
        if is_task_script(request) and (run.output_dir / OUTPUT_LOG).exists():
            LOGGER.warning("Script %s has already run; ignoring a repeated delivery.", run.request_id)
            return None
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
            self._report(self._end(run, "CouldNotStart", None))
            return None

        self.running[run.request_id] = run
        if is_task_script(request):
            self._report_started(request)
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
            self._report(self._end(run, outcome, exit_code))

    def stop(self) -> None:
        """Stops every running action and reports it failed, so no run is left without a result."""
        for run in list(self.running.values()):
            assert run.process is not None
            kill_process_tree(run.process)
            run.log.close()
            self._write_note(run, "The runner was stopped while this action was running.")
            del self.running[run.request_id]
            self._report(self._end(run, self._interrupted(run.request), run.process.returncode))

    @staticmethod
    def _interrupted(request: Dict[str, Any]) -> str:
        """Host actions have no such outcome; for them a run that was cut off counts as failed."""
        return "Interrupted" if is_task_script(request) else "Failed"

    def _end(self, run: Run, outcome: str, exit_code: Optional[int]) -> Completion:
        output = read_tail(run.output_dir / OUTPUT_LOG)
        self._write_finished(run, outcome, exit_code)
        return Completion(run.request, outcome, exit_code, list_files(run.output_dir), output)

    def _report_started(self, request: Dict[str, Any]) -> None:
        """Only for the page that shows the sequence, so a lost report is not repeated."""
        try:
            self.client.script_started(request)
        except KbError as error:
            LOGGER.warning("Could not report the start of script %s: %s", request["id"], error)

    def _report(self, completion: Completion) -> None:
        try:
            self.client.complete(completion.request, completion.outcome, completion.exit_code, completion.files,
                                 completion.output)
        except KbError as error:
            LOGGER.warning("Could not report request %s, retrying later: %s", completion.request["id"], error)
            self.unreported.append(completion)
        self._save()

    def _retry_unreported(self) -> None:
        pending, self.unreported = self.unreported, []
        for completion in pending:
            self._report(completion)

    def _save(self) -> None:
        if self.journal is None:
            return
        held = {
            "running": [run.request for run in self.running.values()],
            "waiting": self.waiting,
            "unreported": [completion.__dict__ for completion in self.unreported],
        }
        self.journal.parent.mkdir(parents=True, exist_ok=True)
        temporary = self.journal.with_suffix(".tmp")
        temporary.write_text(json.dumps(held), encoding="utf-8")
        os.replace(temporary, self.journal)

    def _write_finished(self, run: Run, outcome: str, exit_code: Optional[int]) -> None:
        """The log's last line. An agent that gets no result message waits for it, so every run must write it."""
        status = outcome[0].lower() + outcome[1:]
        self._write_note(run, f"finished: {status}, exit code {'n/a' if exit_code is None else exit_code}")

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


class DockerError(Exception):
    pass


def docker(arguments: List[str]) -> str:
    completed = subprocess.run(["docker", *arguments], capture_output=True, text=True, check=False)
    if completed.returncode != 0:
        raise DockerError(f"docker {' '.join(arguments[:2])} failed: {completed.stderr.strip()}")
    return completed.stdout


def build_image(image: str, run_docker: Callable[[List[str]], str] = docker) -> None:
    """Rebuilds the sandbox image so containers run the repository's current supervisor and plugin.

    A failed build leaves the image that exists; the runner goes on with it.
    """
    LOGGER.info("Building image %s from %s.", image, DOCKERFILE)
    try:
        run_docker(["build", "-f", str(DOCKERFILE), "-t", image, str(REPOSITORY_ROOT)])
    except DockerError as error:
        LOGGER.warning("Could not build image %s; using the one that exists. %s", image, error)


def container_name(sandbox_id: str) -> str:
    return f"kb-sandbox-{sandbox_id}"


@dataclass
class ContainerSync:
    """Keeps one container per sandbox; only containers labelled as managed are ever removed."""

    client: Any
    config: Config
    home: Path
    run_docker: Callable[[List[str]], str] = docker
    path_exists: Callable[[str], bool] = os.path.isdir
    codex_home: Path = field(default_factory=lambda: Path.home() / ".codex")
    # Set by the runner on start; cleared once every existing container was replaced.
    recreate_all: bool = False

    def sync(self) -> None:
        image_id = self.run_docker(["image", "inspect", "--format", "{{.Id}}", self.config.image]).strip()
        # Checked before any container is removed: without the network none could be created again.
        self.run_docker(["network", "inspect", "--format", "{{.Id}}", SANDBOX_NETWORK])
        wanted = {
            str(sandbox["sandboxId"]): sandbox
            for sandbox in self.client.runner_sandboxes()
            if sandbox.get("agentCli", "Codex") == "Codex" and self.path_exists(str(sandbox["repositoryPath"]))
        }
        existing = self._managed_containers()
        # Without a login no container could be created again, so the existing ones stay.
        recreate_all = self.recreate_all and (self.codex_home / "auth.json").is_file()

        for sandbox_id, (name, current_hash) in existing.items():
            sandbox = wanted.get(sandbox_id)
            unchanged = sandbox is not None and current_hash == definition_hash(sandbox, image_id, self.config.model)
            if unchanged and not recreate_all:
                wanted.pop(sandbox_id)
                continue
            reason = "sandbox removed" if sandbox is None else "runner started" if unchanged else "changed"
            LOGGER.info("Removing container %s (%s).", name, reason)
            self.run_docker(["rm", "-f", name])
        if recreate_all:
            self.recreate_all = False

        for sandbox_id, sandbox in wanted.items():
            try:
                self.create(sandbox, image_id, managed=True)
            except (DockerError, KbError, OSError) as error:
                LOGGER.warning("Could not create the container of sandbox %s: %s", sandbox_id, error)

    def create(self, sandbox: Dict[str, Any], image_id: str, managed: bool) -> str:
        sandbox_id = str(sandbox["sandboxId"])
        name = container_name(sandbox_id)
        auth = self.codex_home / "auth.json"
        if not auth.is_file():
            raise OSError(f"{auth} does not exist; log in to Codex on this host first.")

        logs = (self.home / "logs" / name).resolve()
        logs.mkdir(parents=True, exist_ok=True)
        if managed:
            bundle = self.client.provision(str(sandbox["projectId"]), sandbox_id)
            if not bundle.get("supervisorKey") or not bundle.get("agentKeys", {}).get(str(sandbox["agentId"])):
                raise KbError("Missing supervisor or coordinator key.")
            private = (self.home / "private" / name).resolve()
            repository = Path(str(sandbox["repositoryPath"])).resolve()
            if repository == private or repository in private.parents:
                raise KbError("The provisioning directory must be outside the shared repository.")
            private.mkdir(mode=0o700, parents=True, exist_ok=True)
            temporary = private / ("provision-" + uuid.uuid4().hex)
            temporary.write_text(json.dumps(bundle), encoding="utf-8")
            temporary.replace(private / "provision.json")
            shutil.copy2(auth, private / "auth.json")
            runtime = ["-v", f"{private}:/root/provision:ro", "-v", f"{name}-homes:/home/agents",
                       "-e", "KB_MANAGED=1", "--security-opt", "no-new-privileges",
                       "--network", SANDBOX_NETWORK]
            if os.name != "nt":
                runtime += ["-e", f"KB_HOST_UID={os.getuid()}"]
        else:
            codex = (self.home / "codex" / name).resolve()
            codex.mkdir(parents=True, exist_ok=True)
            shutil.copy2(auth, codex / "auth.json")
            runtime = ["-v", f"{codex}:{CONTAINER_HOME}/.codex",
                       "-e", f"KB_API_KEY={self.client.session_key(str(sandbox['agentId']))}"]
        arguments = [
            "create", "--name", name, "--restart", "unless-stopped",
            "--label", f"{LABEL_ID}={sandbox_id}",
            "--label", f"{LABEL_HASH}={definition_hash(sandbox, image_id, self.config.model)}",
            "--label", f"{LABEL_MANAGED}={'true' if managed else 'false'}",
            "-v", f"{sandbox['repositoryPath']}:/workspace",
            "-v", SCRIPTS_MOUNT,
            "-v", f"{logs}:/logs",
            *runtime,
            "-e", f"KB_URL={self.config.container_kb_url}",
            "-e", f"CODEX_MODEL={self.config.model}",
        ]
        for entry in git_identity(str(sandbox["repositoryPath"])):
            arguments += ["-e", entry]
        if not managed:
            # A managed key names its sandbox, so the KB takes the host folder from it; a one-off
            # container's account key doesn't, so it sends the host path itself.
            arguments += [
                "-e", f"KB_REPOSITORY_PATH={sandbox['repositoryPath']}",
                "-e", f"KB_PROJECT_ID={sandbox.get('projectId', '')}",
                "-e", f"KB_SANDBOX_ID={sandbox_id}",
            ]
        if os.name != "nt":
            # Files the agent writes in the repository belong to the host user, and the container
            # reaches the host's KB the way Docker Desktop does on other systems.
            if not managed:
                arguments += ["--user", f"{os.getuid()}:{os.getgid()}"]
            arguments += ["--add-host", "host.docker.internal:host-gateway"]
        self.run_docker(arguments + [self.config.image])
        self.run_docker(["start", name])
        LOGGER.info("Started container %s for %s.", name, sandbox["repositoryPath"])
        return name

    def _managed_containers(self) -> Dict[str, tuple]:
        listed = self.run_docker([
            "ps", "-a", "--filter", f"label={LABEL_MANAGED}=true",
            "--format", '{{.Names}}\t{{.Label "%s"}}\t{{.Label "%s"}}' % (LABEL_ID, LABEL_HASH),
        ])
        containers = {}
        for line in listed.splitlines():
            parts = line.split("\t")
            if len(parts) == 3:
                containers[parts[1]] = (parts[0], parts[2])
        return containers


def git_identity(repository_path: str) -> List[str]:
    """Environment entries that make commits in the container carry the host's git name and email."""
    entries = []
    for key, suffix in (("user.name", "NAME"), ("user.email", "EMAIL")):
        try:
            completed = subprocess.run(["git", "-C", repository_path, "config", "--get", key],
                                       capture_output=True, encoding="utf-8", check=False)
        except OSError:
            return []
        value = completed.stdout.strip()
        if value:
            entries += [f"GIT_AUTHOR_{suffix}={value}", f"GIT_COMMITTER_{suffix}={value}"]
    return entries


def definition_hash(sandbox: Dict[str, Any], image_id: str, model: str) -> str:
    """Changes when anything the container is created from changes, including the image."""
    definition = json.dumps({
        "sessionKeyVersion": 3,
        "scriptsMount": SCRIPTS_MOUNT,
        "gitWritable": True,
        "gitIdentity": git_identity(str(sandbox["repositoryPath"])),
        "network": SANDBOX_NETWORK,
        "agentIds": sorted(sandbox.get("agentIds", [])),
        "agentModels": sandbox.get("agentModels", {}),
        "projectId": str(sandbox.get("projectId", "")),
        "sandboxId": str(sandbox["sandboxId"]),
        "agentId": str(sandbox["agentId"]),
        "agentCli": sandbox.get("agentCli", "Codex"),
        "repositoryPath": str(sandbox["repositoryPath"]),
        "image": image_id,
        "model": model,
    }, sort_keys=True)
    return hashlib.sha256(definition.encode("utf-8")).hexdigest()[:16]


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


def run_runner(config: Config, home: Path, once: bool) -> int:
    client = KbClient(config.kb_url, config.runner_api_key)
    runner = Runner(client, home / "runs.json")
    containers = ContainerSync(client, config, home, recreate_all=True)
    build_image(config.image)
    LOGGER.info("Runner started against %s.", config.kb_url)
    recovered = False
    synced_at: Optional[float] = None
    try:
        while True:
            try:
                if not recovered:
                    runner.recover()
                    recovered = True
                runner.tick()
                if synced_at is None or time.monotonic() - synced_at >= SYNC_SECONDS:
                    synced_at = time.monotonic()
                    containers.sync()
            except (KbError, DockerError) as error:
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
    create = commands.add_parser("create", help="Start a one-off sandbox container the runner leaves alone.")
    create.add_argument("--agent-id", required=True, help="The agent account the container runs as.")
    create.add_argument("--repository", required=True, help="The repository folder to mount at /workspace.")
    create.add_argument("--project-id", default="", help="The project, passed to the container.")
    create.add_argument("--config", type=Path, help="Config file; default ~/.kb-sandbox/config.json.")
    arguments = parser.parse_args(argv)

    home = sandbox_home()
    try:
        config = wait_for_config(arguments.config or home / "config.json")
    except KeyboardInterrupt:
        return 0

    configure_logging(home)
    if arguments.command == "create":
        sync = ContainerSync(KbClient(config.kb_url, config.runner_api_key), config, home)
        repository = os.path.abspath(arguments.repository)
        sandbox = {
            "sandboxId": f"oneoff-{uuid.uuid4().hex[:8]}", "agentId": arguments.agent_id,
            "projectId": arguments.project_id, "repositoryPath": repository,
        }
        try:
            image_id = docker(["image", "inspect", "--format", "{{.Id}}", config.image]).strip()
            print(sync.create(sandbox, image_id, managed=False))
        except (DockerError, KbError, OSError) as error:
            print(error, file=sys.stderr)
            return 1
        return 0
    return run_runner(config, home, arguments.once)


if __name__ == "__main__":
    sys.exit(main())
