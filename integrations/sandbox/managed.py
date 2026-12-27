"""Managed container supervisor. One Codex process per agent.

Messages the user sends arrive over HTTP (``server.py``) and go to Codex at once. Host action results, compacts
and tasks come from the KB queue and wait in a SQLite inbox until Codex says their thread is idle.
"""
from __future__ import annotations

import json
import os
import sqlite3
import subprocess
import sys
import threading
import time
import uuid
from dataclasses import dataclass
from pathlib import Path
from typing import Callable, Dict, Optional, Set

from supervisor import (AppServer, AppServerError, COMPACT, DEFAULT_DRAIN_SCRIPT, KbMessages,
                        LOGGER, MemoryQueue, Supervisor, configure_logging)

# Codex can still call a thread idle for a moment after a turn was started on it.
IDLE_TRUSTED_AFTER_SECONDS = 1
INTERRUPT_SECONDS = 10


class Refused(Exception):
    """Codex cannot do what was asked right now; the text is shown to the user."""

    def __init__(self, code: str, message: str):
        super().__init__(message)
        self.code = code


def compacting_refusal() -> Refused:
    return Refused("Compacting", "Compacting is in progress.")


def nothing_running_refusal() -> Refused:
    return Refused("NothingRunning", "Nothing is running.")


def delivery_key(message: dict) -> str:
    return message.get("messageId") or message["kind"] + "/" + str(message.get("requestId") or message["deliveryId"])


class Inbox:
    """Work pulled from the KB that waits until its thread is free, kept across container restarts."""

    def __init__(self, path: Path):
        # The supervisor loop and the HTTP handlers share the connection.
        self.lock = threading.RLock()
        self.db = sqlite3.connect(str(path), check_same_thread=False)
        self.db.execute("CREATE TABLE IF NOT EXISTS inbox (id TEXT PRIMARY KEY, body TEXT, accepted INTEGER)")

    def accept(self, message: dict) -> None:
        with self.lock, self.db:
            self.db.execute("INSERT OR IGNORE INTO inbox VALUES (?,?,?)",
                            (delivery_key(message), json.dumps(message), int(time.time())))

    def pending(self):
        with self.lock:
            rows = self.db.execute("SELECT id, body FROM inbox WHERE body IS NOT NULL ORDER BY rowid").fetchall()
        return [(key, json.loads(body)) for key, body in rows]

    def is_waiting(self, key: str) -> bool:
        with self.lock:
            return self.db.execute(
                "SELECT 1 FROM inbox WHERE id=? AND body IS NOT NULL", (key,)).fetchone() is not None

    def drop_compacts(self, agent_id: str, thread: str) -> None:
        for key, message in self.pending():
            if (message["kind"], message["agentId"], message.get("threadId")) == (COMPACT, agent_id, thread):
                self.finish(key)

    def update(self, key: str, message: dict) -> None:
        with self.lock, self.db:
            self.db.execute("UPDATE inbox SET body=? WHERE id=?", (json.dumps(message), key))

    def finish(self, key: str) -> None:
        with self.lock, self.db:
            self.db.execute("UPDATE inbox SET body=NULL WHERE id=?", (key,))
            self.db.execute("DELETE FROM inbox WHERE body IS NULL AND accepted < ?", (int(time.time()) - 7 * 86400,))


class AgentMemory:
    """Write hook files as the owner of the home, never as the supervisor."""

    def __init__(self, command, env):
        self.command, self.env = command, env

    def add_commentary(self, *values):
        subprocess.run(self.command + [sys.executable, __file__, "commentary"], env=self.env,
                       input=json.dumps(values), text=True, check=True, timeout=15)


def agent_settings(config: dict, agent_id: str):
    """The agent's model, or the container's CODEX_MODEL, and its reasoning effort; None leaves Codex's default."""
    chosen = (config.get("agentModels") or {}).get(agent_id) or {}
    model = (chosen.get("model") or "").strip() or os.environ.get("CODEX_MODEL", "").strip() or None
    return model, (chosen.get("reasoning") or "").strip() or None


@dataclass
class Turn:
    id: str
    is_compact: bool


class Agent:
    """One agent's Codex process.

    ``lock`` lets one caller at a time change the agent's threads: an HTTP handler or the supervisor loop.
    The reader thread only takes ``state``, and nobody asks Codex anything while holding ``state``: the
    answer would come from that same reader thread.
    """

    def __init__(self, server, kb, agent_id, workspace, model, effort, memory,
                 clock: Callable[[], float] = time.monotonic):
        self.id = agent_id
        self.kb = kb
        self.server = server
        self.effort = effort
        self.clock = clock
        self.codex = Supervisor(server, kb, None, workspace, model, memory)
        self.lock = threading.RLock()
        self.state = threading.Condition()
        self.turns: Dict[str, Turn] = {}
        self.compact_requested: Set[str] = set()
        self.started_at: Dict[str, float] = {}

    def observe(self, event) -> None:
        """Runs on the app-server's reader thread. Remembers the latest turn, which stopping it needs."""
        method, params = event.get("method"), event.get("params") or {}
        if method not in ("turn/started", "turn/completed"):
            return
        thread, turn = params.get("threadId"), (params.get("turn") or {}).get("id")
        with self.state:
            if method == "turn/started":
                self.turns[thread] = Turn(turn, thread in self.compact_requested)
                self.compact_requested.discard(thread)
            elif thread in self.turns and self.turns[thread].id == turn:
                del self.turns[thread]
            self.state.notify_all()

    @property
    def has_turns(self) -> bool:
        with self.state:
            return bool(self.turns or self.compact_requested)

    def is_busy(self, thread: str) -> bool:
        """Codex is asked each time: a missed event must not keep a thread busy forever."""
        started = self.started_at.get(thread)
        if started is not None and self.clock() - started < IDLE_TRUSTED_AFTER_SECONDS:
            return True
        answer = self.server.request("thread/read", {"threadId": thread}) or {}
        if ((answer.get("thread") or {}).get("status") or {}).get("type") == "active":
            return True
        with self.state:
            self.turns.pop(thread, None)
            self.compact_requested.discard(thread)
        return False

    def is_compacting(self, thread: str) -> bool:
        with self.state:
            turn = self.turns.get(thread)
            compacting = thread in self.compact_requested or (turn is not None and turn.is_compact)
        return compacting and self.is_busy(thread)

    def start_thread(self) -> str:
        with self.lock:
            return self.codex.start_thread()

    def send(self, thread: str, text: str, interrupt: bool, inbox: Inbox) -> None:
        """Hands the text to Codex now. On a running turn Codex adds it to that turn."""
        with self.lock:
            if self.is_compacting(thread):
                raise compacting_refusal()
            if interrupt:
                self._interrupt(thread)
            self.codex.resume(thread)
            self._start_turn(thread, text)
            inbox.drop_compacts(self.id, thread)

    def stop(self, thread: str) -> None:
        with self.lock:
            if self.is_compacting(thread):
                raise compacting_refusal()
            self._interrupt(thread)

    def _interrupt(self, thread: str) -> None:
        with self.state:
            turn = self.turns.get(thread)
        if turn is None:
            raise nothing_running_refusal()
        try:
            self.server.request("turn/interrupt", {"threadId": thread, "turnId": turn.id})
        except AppServerError as error:
            if "no active turn" in str(error):
                raise nothing_running_refusal() from error
            raise
        with self.state:
            # A turn started before this one has ended would be added to it.
            self.state.wait_for(lambda: self.turns.get(thread) is not turn, INTERRUPT_SECONDS)

    def _start_turn(self, thread: str, text: Optional[str]) -> None:
        turn = {"threadId": thread, "input": [{"type": "text", "text": text or ""}]}
        if self.effort:
            turn["effort"] = self.effort
        try:
            self.server.request("turn/start", turn)
        except AppServerError as error:
            if "ActiveTurnNotSteerable" in str(error):
                raise compacting_refusal() from error
            raise
        self.started_at[thread] = self.clock()

    def _start_compact(self, thread: str) -> None:
        # Before the request: the reader thread may see the turn start before the request returns.
        with self.state:
            self.compact_requested.add(thread)
        try:
            self.server.request("thread/compact/start", {"threadId": thread})
        except AppServerError:
            with self.state:
                self.compact_requested.discard(thread)
            raise
        self.started_at[thread] = self.clock()

    def dispatch(self, key, message, inbox):
        """Hands queued work to Codex, unless its thread is busy."""
        with self.lock:
            if not inbox.is_waiting(key):
                return
            thread = message.get("threadId")
            if thread and self.is_busy(thread):
                return
            if not thread:
                thread = message["threadId"] = self.codex.start_thread()
                message["bind"] = bool(message.get("taskId"))
                inbox.update(key, message)
            if message.get("bind"):
                # The KB links the new thread to its task before the first prompt reaches the hooks.
                self.kb.supervisor("tasks/threads", rootTaskId=message["rootTaskId"],
                                   taskId=message["taskId"], threadId=thread)
                message["bind"] = False
                inbox.update(key, message)
            self.codex.resume(thread)
            if message["kind"] == COMPACT:
                self._start_compact(thread)
            else:
                try:
                    self._start_turn(thread, message.get("text"))
                except Refused:
                    return
            inbox.finish(key)

    def event(self, event):
        if event.get("method") not in ("turn/completed", "thread/compacted", "supervisor/appServerExited"):
            self.codex.handle_event(event)


def prepare_workspace(workspace: Path) -> None:
    # Linux bind mounts retain host ownership. Restrict extra access to the workspace group.
    if "KB_HOST_UID" in os.environ:
        host = int(os.environ["KB_HOST_UID"])
        common = "g:kb-workspace:rwX"
        subprocess.run(["find", str(workspace), "-xdev", "-type", "d",
                        "-exec", "setfacl", "-m", f"{common},d:g:kb-workspace:rwx,d:u:{host}:rwx", "{}", "+"],
                       check=True)
        # Git never rewrites its object files, so they stay read-only.
        subprocess.run(["find", str(workspace), "-xdev", "-type", "f", "-not", "-path", "*/.git/*objects/*",
                        "-exec", "setfacl", "-m", common, "{}", "+"], check=True)


def launch(agent_id: str, key: str, settings, kb, workspace: Path, login: bytes, prepare: bool):
    # The persisted folder is keyed by account ID so a rename does not move any threads.
    identifier = uuid.UUID(agent_id)
    name = "kb" + identifier.hex[:24]
    home = Path("/home/agents") / identifier.hex
    uid = 100000 + identifier.int % 1000000000
    if prepare:
        if subprocess.run(["id", "-u", name], stdout=subprocess.DEVNULL, stderr=subprocess.DEVNULL).returncode:
            subprocess.run(["useradd", "--no-log-init", "-M", "-u", str(uid), "-U", "-G", "kb-workspace",
                            "-d", str(home), name], check=True)
        subprocess.run(["install", "-d", "-m", "0700", "-o", name, "-g", name, str(home)], check=True)
    command = ["setpriv", "--reuid", name, "--regid", name, "--init-groups", "--no-new-privs", "--"]
    env = {"HOME": str(home), "USER": name, "LOGNAME": name, "CODEX_HOME": str(home / ".codex"),
           "PATH": os.environ["PATH"], "LANG": "C.UTF-8", "KB_URL": os.environ["KB_URL"],
           "KB_API_KEY": key, "MCP_KNOWLEDGE_BASE_URL": os.environ["KB_URL"].rstrip("/") + "/mcp",
           "MCP_KNOWLEDGE_BASE_MEMORY_QUEUE": str(home / ".codex/kb-memory-queue")}
    env.update({name: value for name, value in os.environ.items()
                if name.startswith(("GIT_AUTHOR_", "GIT_COMMITTER_"))})
    if prepare:
        subprocess.run(command + ["bash", "-c",
                       'umask 077; mkdir -p "$CODEX_HOME" && cat > "$CODEX_HOME/auth.json"'],
                       input=login, env=env, check=True)
        subprocess.run(command + ["/opt/kb-sandbox/entrypoint.sh", "prepare"], cwd=home, env=env, check=True)
    server = AppServer(command + ["codex", "app-server"], str(workspace), env=env)
    model, effort = settings
    LOGGER.info("Agent %s runs on %s with %s reasoning.", agent_id, model or "Codex's default model",
                effort or "the default")
    worker = Agent(server, kb, agent_id, str(workspace), model, effort, AgentMemory(command, env))
    server.on_event = worker.observe
    worker.codex.start()
    return worker


def main():
    if sys.argv[1:] == ["commentary"]:
        memory = MemoryQueue(Path(os.environ["MCP_KNOWLEDGE_BASE_MEMORY_QUEUE"]), Path(DEFAULT_DRAIN_SCRIPT))
        memory.add_commentary(*json.load(sys.stdin))
        return
    state = Path("/logs")
    configure_logging(state)
    os.umask(0o027)
    private = Path("/root/provision")
    config = json.loads((private / "provision.json").read_text(encoding="utf-8"))
    keys = config["agentKeys"]
    kb = KbMessages(os.environ["KB_URL"], config["supervisorKey"])
    workspace = Path("/workspace")
    prepare_workspace(workspace)
    login = (private / "auth.json").read_bytes()
    inbox = Inbox(state / "inbox.sqlite3")
    workers = {aid: launch(aid, key, agent_settings(config, aid), kb, workspace, login, True)
               for aid, key in keys.items()}
    # Imported here because the server module needs the classes above, and one-off runs of this file do not need it.
    from server import create_app, is_address_of, serve
    serve(create_app(workers, inbox, is_address_of(os.environ.get("KB_CONTAINER", "knowledge-base-api"))))
    while True:
        try:
            for aid, worker in workers.items():
                while True:
                    event = worker.server.next_event(0)
                    if event is None:
                        break
                    worker.event(event)
                if not worker.server.alive:
                    LOGGER.warning("Restarting app-server for %s", aid)
                    workers[aid] = launch(aid, keys[aid], agent_settings(config, aid), kb, workspace, login, False)
            for key, message in inbox.pending():
                worker = workers.get(message["agentId"])
                if worker is None:
                    LOGGER.warning("Agent %s is no longer provisioned", message["agentId"])
                    continue
                try:
                    worker.dispatch(key, message, inbox)
                except AppServerError as error:
                    if not worker.server.alive:
                        raise
                    # A thread that no longer exists, for example: drop the work rather than retry forever.
                    LOGGER.error("Dropping %s for thread %s: %s", message["kind"], message.get("threadId"), error)
                    inbox.finish(key)
            for message in kb.pull(1 if inbox.pending() or any(agent.has_turns for agent in workers.values()) else 10):
                inbox.accept(message)
                kb.ack(message["deliveryId"])
        except (OSError, AppServerError, subprocess.SubprocessError) as error:
            LOGGER.warning("Supervisor operation failed: %s", error)
            time.sleep(2)


if __name__ == "__main__":
    # server.py imports this file as `managed`; running that same copy keeps its classes, such as Refused, one and the same.
    import managed
    managed.main()
