"""Drives Codex inside a sandbox container.

Starts `codex app-server` (JSON-RPC over stdio), pulls the agent's messages from the Knowledge
Base, and feeds them to Codex one turn at a time:

- ``message`` without a thread starts a new thread; with a thread, or a ``result`` of a host
  action, it starts a turn on that thread;
- ``compact`` compacts a thread once its turn has ended, unless more work for that thread waits;
- nothing interrupts a running turn: everything waits in one list, oldest first.

While a turn runs, each commentary message Codex completes (its progress notes before the final
answer) is written to the KB plugin's memory queue, which the plugin's drain worker sends to the KB.

Messages are acknowledged once they are saved to the waiting list on disk, so a restart picks
them up again. Environment: ``KB_URL``, ``KB_API_KEY``; optional ``CODEX_BIN`` (default
``codex``), ``CODEX_MODEL`` (the model every thread runs on; Codex's default when unset),
``SANDBOX_WORKSPACE`` (default ``/workspace``), ``SANDBOX_STATE`` (default ``/logs``, where
``supervisor.log`` and ``waiting.json`` live), ``MCP_KNOWLEDGE_BASE_MEMORY_QUEUE`` (the memory queue
folder the plugin hooks share) and ``KB_MEMORY_DRAIN_SCRIPT`` (default the plugin copy in the image).
"""
from __future__ import annotations

import json
import logging
import logging.handlers
import os
import queue
import subprocess
import sys
import threading
import time
import urllib.error
import urllib.request
import uuid
from dataclasses import asdict, dataclass
from pathlib import Path
from typing import Any, Callable, Dict, List, Optional, Set

LOGGER = logging.getLogger("kb-sandbox-supervisor")

MESSAGE = "message"
RESULT = "result"
COMPACT = "compact"
IDLE_POLL_SECONDS = 20
BUSY_POLL_SECONDS = 2
TURN_STALL_SECONDS = 6 * 60 * 60
COMMENTARY = "Commentary"
COMMENTARY_PHASE = "commentary"
DEFAULT_DRAIN_SCRIPT = "/opt/kb-marketplace/plugins/mcp-knowledge-base/hooks/write_memory.py"


class AppServerError(Exception):
    pass


class AppServer:
    """JSON-RPC 2.0 over the stdio of `codex app-server`; one JSON object per line."""

    def __init__(self, command: List[str], cwd: str, env: Optional[Dict[str, str]] = None):
        self._process = subprocess.Popen(
            command, cwd=cwd, env=env, stdin=subprocess.PIPE, stdout=subprocess.PIPE, stderr=None,
            text=True, encoding="utf-8", bufsize=1,
        )
        self._next_id = 0
        self._lock = threading.Lock()
        self._responses: Dict[int, "queue.Queue[Dict[str, Any]]"] = {}
        self.events: "queue.Queue[Dict[str, Any]]" = queue.Queue()
        # Called on the reader thread, which also delivers the answers to requests: it must never wait for one.
        self.on_event: Optional[Callable[[Dict[str, Any]], None]] = None
        threading.Thread(target=self._read, daemon=True).start()

    def request(self, method: str, params: Dict[str, Any], timeout: float = 120) -> Any:
        with self._lock:
            self._next_id += 1
            request_id = self._next_id
            waiter: "queue.Queue[Dict[str, Any]]" = queue.Queue(maxsize=1)
            self._responses[request_id] = waiter
        self._send({"jsonrpc": "2.0", "id": request_id, "method": method, "params": params})
        try:
            response = waiter.get(timeout=timeout)
        except queue.Empty:
            raise AppServerError(f"{method} got no answer in {timeout} s.")
        finally:
            self._responses.pop(request_id, None)
        if "error" in response:
            raise AppServerError(f"{method} failed: {response['error']}")
        return response.get("result")

    def notify(self, method: str, params: Optional[Dict[str, Any]] = None) -> None:
        message: Dict[str, Any] = {"jsonrpc": "2.0", "method": method}
        if params is not None:
            message["params"] = params
        self._send(message)

    def respond_error(self, request_id: Any, message: str) -> None:
        self._send({"jsonrpc": "2.0", "id": request_id, "error": {"code": -32601, "message": message}})

    def next_event(self, timeout: float) -> Optional[Dict[str, Any]]:
        try:
            return self.events.get(timeout=timeout)
        except queue.Empty:
            return None

    @property
    def alive(self) -> bool:
        return self._process.poll() is None

    def _send(self, message: Dict[str, Any]) -> None:
        assert self._process.stdin is not None
        with self._lock:
            self._process.stdin.write(json.dumps(message) + "\n")
            self._process.stdin.flush()

    def _read(self) -> None:
        assert self._process.stdout is not None
        for line in self._process.stdout:
            line = line.strip()
            if not line:
                continue
            try:
                message = json.loads(line)
            except json.JSONDecodeError:
                LOGGER.warning("app-server wrote a line that is not JSON: %s", line[:200])
                continue
            if "id" in message and "method" not in message:
                waiter = self._responses.get(message["id"])
                if waiter is not None:
                    waiter.put(message)
            else:
                if self.on_event is not None:
                    self.on_event(message)
                self.events.put(message)
        self.events.put({"method": "supervisor/appServerExited"})


class KbMessages:
    """The agent's queue in the KB."""

    def __init__(self, base_url: str, api_key: str, urlopen: Callable[..., Any] = urllib.request.urlopen):
        self._base_url = base_url.rstrip("/")
        self._api_key = api_key
        self._urlopen = urlopen

    def pull(self, wait_seconds: int) -> List[Dict[str, Any]]:
        return self._call("GET", f"/api/sandbox/messages?wait={wait_seconds}", timeout=wait_seconds + 30) or []

    def supervisor(self, action: str, **values: Any) -> Any:
        return self._call("POST", f"/api/sandboxes/supervisor/{action}", 30, json.dumps(values).encode("utf-8"))

    def ack(self, delivery_id: str) -> None:
        self._call("POST", f"/api/sandbox/messages/{delivery_id}/ack", timeout=30, body=b"")

    def _call(self, method: str, path: str, timeout: float, body: Optional[bytes] = None) -> Any:
        request = urllib.request.Request(self._base_url + path, data=body, method=method)
        if body:
            request.add_header("Content-Type", "application/json")
        request.add_header("Authorization", f"Bearer {self._api_key}")
        with self._urlopen(request, timeout=timeout) as response:
            text = response.read().decode("utf-8")
        return json.loads(text) if text.strip() else None


class MemoryQueue:
    """The KB plugin's memory queue folder, shared with the hooks Codex runs.

    Records are written the way the plugin's hooks write them, one file per record named by time,
    and the plugin's drain worker sends them in order and keeps them when the KB is unreachable.
    """

    def __init__(self, root: Path, drain_script: Path,
                 start: Callable[..., Any] = subprocess.Popen):
        self._root = root
        self._drain_script = drain_script
        self._start = start

    def add_commentary(self, thread_id: str, turn_id: str, item_id: str, text: str) -> None:
        self._enqueue({
            "hook_event_name": COMMENTARY,
            "session_id": thread_id,
            "turn_id": turn_id,
            "item_id": item_id,
            "text": text,
        })
        self._start(
            [sys.executable, str(self._drain_script), "--drain"],
            cwd=str(self._drain_script.parent),
            stdin=subprocess.DEVNULL,
            stdout=subprocess.DEVNULL,
            stderr=subprocess.DEVNULL,
            close_fds=True,
            **_detached_process_options(),
        )

    def _enqueue(self, record: Dict[str, Any]) -> None:
        self._root.mkdir(mode=0o700, parents=True, exist_ok=True)
        name = f"{time.time_ns():020d}-{uuid.uuid4().hex}"
        temporary = self._root / f"{name}.tmp"
        temporary.write_text(json.dumps(record), encoding="utf-8")
        temporary.chmod(0o600)
        os.replace(temporary, self._root / f"{name}.json")


def _detached_process_options() -> Dict[str, Any]:
    """Keep the drain worker running on its own. ``start_new_session`` is POSIX-only; Windows
    detaches the child from the console instead."""
    if hasattr(subprocess, "DETACHED_PROCESS"):
        return {"creationflags": subprocess.DETACHED_PROCESS | subprocess.CREATE_NEW_PROCESS_GROUP}
    return {"start_new_session": True}


@dataclass
class Work:
    kind: str
    thread_id: Optional[str]
    text: Optional[str]
    request_id: Optional[str] = None


class WaitingList:
    """Oldest first, saved to disk after every change."""

    def __init__(self, path: Path):
        self._path = path
        self.items: List[Work] = []
        if path.exists():
            try:
                self.items = [Work(**item) for item in json.loads(path.read_text(encoding="utf-8"))]
            except (ValueError, TypeError) as error:
                LOGGER.warning("Ignoring unreadable %s: %s", path, error)

    def append(self, work: Work) -> None:
        self.items.append(work)
        self._save()

    def remove(self, work: Work) -> None:
        self.items.remove(work)
        self._save()

    def _save(self) -> None:
        self._path.parent.mkdir(parents=True, exist_ok=True)
        temporary = self._path.with_suffix(".tmp")
        temporary.write_text(json.dumps([asdict(item) for item in self.items]), encoding="utf-8")
        os.replace(temporary, self._path)


class Supervisor:
    def __init__(self, server: Any, kb: Any, waiting: WaitingList, workspace: str,
                 model: Optional[str], memory: Any, clock: Callable[[], float] = time.monotonic):
        self.server = server
        self.model = model
        self.memory = memory
        self.kb = kb
        self.waiting = waiting
        self.workspace = workspace
        self.clock = clock
        self.running_thread: Optional[str] = None
        self.running_since = 0.0
        self.loaded_threads: Set[str] = set()

    def start(self) -> None:
        self.server.request("initialize", {
            "clientInfo": {"name": "kb-sandbox-supervisor", "title": "KB sandbox supervisor", "version": "1"},
        })
        self.server.notify("initialized")
        self.trust_hooks()

    def trust_hooks(self) -> None:
        """The container's Codex runs no one's hooks but the KB plugin's, so it trusts them all."""
        listed = self.server.request("hooks/list", {"cwds": [self.workspace]}) or {}
        state: Dict[str, Any] = {}
        for entry in listed.get("data", []):
            for hook in entry.get("hooks", []):
                if hook.get("trustStatus") in ("untrusted", "modified") and hook.get("key"):
                    state[hook["key"]] = {"trusted_hash": hook["currentHash"], "enabled": True}
        if state:
            self.server.request("config/batchWrite", {
                "edits": [{"keyPath": "hooks.state", "mergeStrategy": "upsert", "value": state}],
                "reloadUserConfig": True,
            })
            LOGGER.info("Trusted %d hook(s).", len(state))

    def poll_kb(self) -> None:
        wait = BUSY_POLL_SECONDS if self.running_thread or self.waiting.items else IDLE_POLL_SECONDS
        for message in self.kb.pull(wait):
            work = Work(
                str(message.get("kind")), _optional(message.get("threadId")), message.get("text"),
                _optional(message.get("requestId")))
            if work.kind not in (MESSAGE, RESULT, COMPACT):
                LOGGER.warning("Dropping a message of unknown kind %r.", work.kind)
            else:
                self.waiting.append(work)
                LOGGER.info("Queued %s for thread %s.", work.kind, work.thread_id or "(new)")
            self.kb.ack(str(message["deliveryId"]))

    def handle_event(self, event: Dict[str, Any]) -> None:
        method = event.get("method")
        params = event.get("params") or {}
        if "id" in event:
            # Approvals and other server requests: the container runs without them.
            self.server.respond_error(event["id"], f"The sandbox supervisor does not handle {method}.")
            return
        if method == "item/completed":
            self._record_commentary(params)
        elif method in ("turn/completed", "thread/compacted") and params.get("threadId") == self.running_thread:
            LOGGER.info("Thread %s is idle (%s).", self.running_thread, method)
            self.running_thread = None
        elif method == "supervisor/appServerExited":
            raise AppServerError("codex app-server exited.")

    def _record_commentary(self, params: Dict[str, Any]) -> None:
        """Only completed commentary: final answers come from the Stop hook, and deltas are partial."""
        item = params.get("item") or {}
        text = item.get("text")
        if (item.get("type") != "agentMessage" or item.get("phase") != COMMENTARY_PHASE
                or not isinstance(text, str) or not text.strip()):
            return
        try:
            self.memory.add_commentary(
                str(params["threadId"]), str(params["turnId"]), str(item["id"]), text)
        except (KeyError, OSError) as error:
            # Progress notes are not worth stopping the agent for.
            LOGGER.warning("Could not queue commentary: %s", error)

    def start_next(self) -> None:
        if self.running_thread is not None:
            if self.clock() - self.running_since < TURN_STALL_SECONDS:
                return
            LOGGER.warning("Thread %s never reported its turn completed; moving on.", self.running_thread)
            self.running_thread = None

        while self.waiting.items and self.running_thread is None:
            work = self.waiting.items[0]
            try:
                self._begin(work)
            except AppServerError as error:
                if not self.server.alive:
                    raise
                # A thread that no longer exists, for example: drop the work rather than retry forever.
                LOGGER.error("Dropping %s for thread %s: %s", work.kind, work.thread_id, error)
            self.waiting.remove(work)

    def _begin(self, work: Work) -> None:
        if work.kind == COMPACT:
            if work.thread_id is None or any(
                    other.thread_id == work.thread_id for other in self.waiting.items[1:]):
                LOGGER.info("Skipping compact of %s: more work for it waits.", work.thread_id)
                return
            self.resume(work.thread_id)
            self.server.request("thread/compact/start", {"threadId": work.thread_id})
            self._running(work.thread_id)
            return

        thread_id = work.thread_id or self.start_thread()
        self.resume(thread_id)
        self.server.request("turn/start", {
            "threadId": thread_id,
            "input": [{"type": "text", "text": work.text or ""}],
        })
        self._running(thread_id)

    def start_thread(self) -> str:
        result = self.server.request("thread/start", self._thread_settings({
            "cwd": self.workspace, "approvalPolicy": "never", "sandbox": "danger-full-access",
        }))
        thread_id = str(result["thread"]["id"])
        self.loaded_threads.add(thread_id)
        LOGGER.info("Started thread %s.", thread_id)
        return thread_id

    def resume(self, thread_id: str) -> None:
        if thread_id in self.loaded_threads:
            return
        self.server.request("thread/resume", self._thread_settings({
            "threadId": thread_id, "cwd": self.workspace, "approvalPolicy": "never",
            "sandbox": "danger-full-access",
        }))
        self.loaded_threads.add(thread_id)

    def _thread_settings(self, settings: Dict[str, Any]) -> Dict[str, Any]:
        """Resuming with the model also moves threads started on another model over to it."""
        return dict(settings, model=self.model) if self.model else settings

    def _running(self, thread_id: str) -> None:
        self.running_thread = thread_id
        self.running_since = self.clock()

    def run_forever(self) -> None:
        self.start()
        while True:
            event = self.server.next_event(0)
            while event is not None:
                self.handle_event(event)
                event = self.server.next_event(0)
            self.start_next()
            try:
                self.poll_kb()
            except (urllib.error.URLError, OSError, ValueError) as error:
                LOGGER.warning("Could not read the agent's queue: %s", error)
                time.sleep(5)


def _optional(value: Any) -> Optional[str]:
    return None if value in (None, "") else str(value)


def configure_logging(state: Path) -> None:
    state.mkdir(parents=True, exist_ok=True)
    formatter = logging.Formatter("%(asctime)s %(levelname)s %(message)s")
    handler = logging.handlers.TimedRotatingFileHandler(
        state / "supervisor.log", when="midnight", backupCount=7, encoding="utf-8")
    handler.setFormatter(formatter)
    console = logging.StreamHandler(sys.stderr)
    console.setFormatter(formatter)
    LOGGER.handlers[:] = [handler, console]
    LOGGER.setLevel(logging.INFO)


def main() -> int:
    state = Path(os.environ.get("SANDBOX_STATE", "/logs"))
    workspace = os.environ.get("SANDBOX_WORKSPACE", "/workspace")
    configure_logging(state)
    kb_url = os.environ.get("KB_URL", "").strip()
    api_key = os.environ.get("KB_API_KEY", "").strip()
    if not kb_url or not api_key:
        LOGGER.error("KB_URL and KB_API_KEY must be set.")
        return 1

    server = AppServer([os.environ.get("CODEX_BIN", "codex"), "app-server"], workspace)
    model = os.environ.get("CODEX_MODEL", "").strip() or None
    LOGGER.info("Threads run on %s.", model or "Codex's default model")
    queue = os.environ.get("MCP_KNOWLEDGE_BASE_MEMORY_QUEUE", "").strip()
    if not queue:
        LOGGER.error("MCP_KNOWLEDGE_BASE_MEMORY_QUEUE must be set.")
        return 1
    memory = MemoryQueue(
        Path(queue), Path(os.environ.get("KB_MEMORY_DRAIN_SCRIPT", DEFAULT_DRAIN_SCRIPT)))
    supervisor = Supervisor(
        server, KbMessages(kb_url, api_key), WaitingList(state / "waiting.json"), workspace, model,
        memory)
    try:
        supervisor.run_forever()
    except AppServerError as error:
        # The container restarts (restart policy) and the supervisor starts over.
        LOGGER.error("%s", error)
        return 1
    return 0


if __name__ == "__main__":
    sys.exit(main())
