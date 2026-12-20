"""Managed container supervisor. A durable inbox feeds one Codex process per agent."""
from __future__ import annotations

import json
import os
import sqlite3
import subprocess
import sys
import time
import uuid
from pathlib import Path
from typing import Dict

from task_protocol import claim, delivery_key, dispatch_for, execution_id, prompt, record_item, turn_report
from supervisor import (AppServer, AppServerError, COMPACT, DEFAULT_DRAIN_SCRIPT, KbMessages,
                        LOGGER, MemoryQueue, Supervisor, configure_logging)


class Inbox:
    """Remember accepted message IDs across redelivery and container restarts."""

    def __init__(self, path: Path):
        self.db = sqlite3.connect(path)
        self.db.execute("CREATE TABLE IF NOT EXISTS inbox (id TEXT PRIMARY KEY, body TEXT, accepted INTEGER)")

    def accept(self, message: dict) -> None:
        key = delivery_key(message)
        message["executionId"] = execution_id(key)
        with self.db:
            self.db.execute("INSERT OR IGNORE INTO inbox VALUES (?,?,?)", (key, json.dumps(message), int(time.time())))

    def pending(self):
        rows = self.db.execute("SELECT id, body FROM inbox WHERE body IS NOT NULL ORDER BY rowid").fetchall()
        entries = [(key, json.loads(body)) for key, body in rows]
        return sorted(entries, key=lambda entry: not (entry[1].get("report") or entry[1]["kind"] == COMPACT))

    def update(self, key: str, message: dict) -> None:
        with self.db:
            self.db.execute("UPDATE inbox SET body=? WHERE id=?", (json.dumps(message), key))

    def finish(self, key: str) -> None:
        with self.db:
            self.db.execute("UPDATE inbox SET body=NULL WHERE id=?", (key,))
            self.db.execute("DELETE FROM inbox WHERE body IS NULL AND accepted < ?", (int(time.time()) - 7 * 86400,))


class AgentMemory:
    """Write hook files as the owner of the home, never as the supervisor."""

    def __init__(self, command, env):
        self.command, self.env = command, env

    def add_commentary(self, *values):
        subprocess.run(self.command + [sys.executable, __file__, "commentary"], env=self.env,
                       input=json.dumps(values), text=True, check=True, timeout=15)


class Agent:
    def __init__(self, server, kb, agent_id, workspace, model, memory):
        self.id = agent_id
        self.kb = kb
        self.server = server
        self.codex = Supervisor(server, kb, None, workspace, model, memory)
        self.running: Dict[str, dict] = {}

    def dispatch(self, key, message, inbox):
        thread = message.get("threadId")
        if thread in self.running:
            return
        if message.get("report"):
            self._report(key, message, inbox)
            return
        if message["kind"] != COMPACT and (message.get("taskId") or (thread and not message.get("register"))):
            if not claim(self.kb, message):
                inbox.finish(key)
                return
            thread = message.get("threadId")
        if not thread:
            thread = self.codex._start_thread()
            message["threadId"] = thread
            message["register"] = True
            inbox.update(key, message)
        if message.get("register"):
            if message.get("taskId"):
                if not self.kb.supervisor("tasks/bind", **dispatch_for(message)):
                    raise AppServerError("KB refused a conflicting task assignment")
            else:
                self.kb.supervisor("threads", agentId=self.id, threadId=thread)
        self.codex._resume(thread)
        if message["kind"] == COMPACT:
            self.server.request("thread/compact/start", {"threadId": thread})
        else:
            result = self.server.request("turn/start", {
                "threadId": thread, "input": [{"type": "text", "text": prompt(message)}],
            }) or {}
            message["turnId"] = (result.get("turn") or {}).get("id")
        self.running[thread] = message
        inbox.finish(key)

    def _report(self, key, message, inbox):
        if self.kb.supervisor("tasks/complete", **message["report"]) is True:
            message["kind"] = COMPACT
            message.pop("report")
            inbox.update(key, message)
            self.dispatch(key, message, inbox)
        else:
            inbox.finish(key)

    def failure(self, key, message, inbox, error):
        if message.get("taskId") and message["kind"] != COMPACT:
            message["report"] = turn_report(message, {"status": "failed", "error": {"message": str(error)}}, False)
            inbox.update(key, message)
        else:
            inbox.finish(key)

    def event(self, event, inbox):
        params = event.get("params") or {}
        method = event.get("method")
        thread = params.get("threadId")
        work = self.running.get(thread)
        if method == "turn/completed" and work and work["kind"] != COMPACT:
            turn = params.get("turn") or {}
            if work.get("turnId") and work["turnId"] != turn.get("id"):
                return
            pending = any(item.get("threadId") == thread and item["kind"] == "message"
                          for _, item in inbox.pending())
            inbox.accept({"kind": "outcome", "messageId": "outcome/" + work["executionId"],
                          "agentId": self.id, "threadId": thread,
                          "report": turn_report(work, turn, pending)})
            self.running.pop(thread)
        elif method == "thread/compacted" and work and work["kind"] == COMPACT:
            self.running.pop(thread)
        elif method != "supervisor/appServerExited":
            if method == "item/completed" and work:
                record_item(work, params)
            self.codex.handle_event(event)


def prepare_workspace(workspace: Path) -> None:
    # Linux bind mounts retain host ownership. Restrict extra access to the workspace group.
    if "KB_HOST_UID" in os.environ:
        host = int(os.environ["KB_HOST_UID"])
        common = "g:kb-workspace:rwX"
        subprocess.run(["find", str(workspace), "-xdev", "-name", ".git", "-prune", "-o", "-type", "d",
                        "-exec", "setfacl", "-m", f"{common},d:g:kb-workspace:rwx,d:u:{host}:rwx", "{}", "+"],
                       check=True)
        subprocess.run(["find", str(workspace), "-xdev", "-name", ".git", "-prune", "-o", "-type", "f",
                        "-exec", "setfacl", "-m", common, "{}", "+"], check=True)


def launch(agent_id: str, key: str, kb, workspace: Path, login: bytes, prepare: bool):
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
    if prepare:
        subprocess.run(command + ["bash", "-c",
                       'umask 077; mkdir -p "$CODEX_HOME" && cat > "$CODEX_HOME/auth.json"'],
                       input=login, env=env, check=True)
        subprocess.run(command + ["/opt/kb-sandbox/entrypoint.sh", "prepare"], cwd=home, env=env, check=True)
    server = AppServer(command + ["codex", "app-server"], str(workspace), env=env)
    worker = Agent(server, kb, agent_id, str(workspace), os.environ.get("CODEX_MODEL"), AgentMemory(command, env))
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
    workers = {aid: launch(aid, key, kb, workspace, login, True) for aid, key in keys.items()}
    kb.supervisor("ready", agentIds=list(workers))
    for key, message in inbox.pending():
        if message.get("report"):
            workers[message["agentId"]].dispatch(key, message, inbox)
    kb.supervisor("tasks/recover", agentId=None)
    while True:
        try:
            for aid, worker in workers.items():
                while True:
                    event = worker.server.next_event(0)
                    if event is None:
                        break
                    worker.event(event, inbox)
                if not worker.server.alive:
                    LOGGER.warning("Restarting app-server for %s", aid)
                    for key, message in inbox.pending():
                        if message.get("report") and message["agentId"] == aid:
                            worker.dispatch(key, message, inbox)
                    kb.supervisor("tasks/recover", agentId=aid)
                    workers[aid] = launch(aid, keys[aid], kb, workspace, login, False)
            for key, message in inbox.pending():
                worker = workers.get(message["agentId"])
                if worker is None:
                    LOGGER.warning("Agent %s is no longer provisioned", message["agentId"])
                    continue
                try:
                    worker.dispatch(key, message, inbox)
                except AppServerError as error:
                    LOGGER.error("Dispatch failed: %s", error)
                    if worker.server.alive:
                        worker.failure(key, message, inbox, error)
            for message in kb.pull(1 if any(agent.running for agent in workers.values()) else 10):
                inbox.accept(message)
                if message["kind"] == "task":
                    # Persist the attempt before acknowledging this delivery. Repeated claims are idempotent.
                    if not claim(kb, message):
                        inbox.finish(delivery_key(message))
                kb.ack(message["deliveryId"])
        except (OSError, AppServerError, subprocess.SubprocessError) as error:
            LOGGER.warning("Supervisor operation failed: %s", error)
            time.sleep(2)


if __name__ == "__main__":
    main()
