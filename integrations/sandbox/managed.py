"""Managed container supervisor. One Codex process per agent; a SQLite inbox holds work for busy threads."""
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

from supervisor import (AppServer, AppServerError, COMPACT, DEFAULT_DRAIN_SCRIPT, KbMessages,
                        LOGGER, MemoryQueue, Supervisor, configure_logging)


def delivery_key(message: dict) -> str:
    return message.get("messageId") or message["kind"] + "/" + str(message.get("requestId") or message["deliveryId"])


class Inbox:
    """Work pulled from the KB that waits until its thread is free, kept across container restarts."""

    def __init__(self, path: Path):
        self.db = sqlite3.connect(path)
        self.db.execute("CREATE TABLE IF NOT EXISTS inbox (id TEXT PRIMARY KEY, body TEXT, accepted INTEGER)")

    def accept(self, message: dict) -> None:
        with self.db:
            self.db.execute("INSERT OR IGNORE INTO inbox VALUES (?,?,?)",
                            (delivery_key(message), json.dumps(message), int(time.time())))

    def pending(self):
        rows = self.db.execute("SELECT id, body FROM inbox WHERE body IS NOT NULL ORDER BY rowid").fetchall()
        return [(key, json.loads(body)) for key, body in rows]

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


def agent_settings(config: dict, agent_id: str):
    """The agent's model, or the container's CODEX_MODEL, and its reasoning effort; None leaves Codex's default."""
    chosen = (config.get("agentModels") or {}).get(agent_id) or {}
    model = (chosen.get("model") or "").strip() or os.environ.get("CODEX_MODEL", "").strip() or None
    return model, (chosen.get("reasoning") or "").strip() or None


class Agent:
    def __init__(self, server, kb, agent_id, workspace, model, effort, memory):
        self.id = agent_id
        self.kb = kb
        self.server = server
        self.effort = effort
        self.codex = Supervisor(server, kb, None, workspace, model, memory)
        self.running: Dict[str, dict] = {}

    def dispatch(self, key, message, inbox):
        thread = message.get("threadId")
        if thread in self.running:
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
            self.server.request("thread/compact/start", {"threadId": thread})
        else:
            turn = {"threadId": thread, "input": [{"type": "text", "text": message.get("text") or ""}]}
            if self.effort:
                turn["effort"] = self.effort
            self.server.request("turn/start", turn)
        self.running[thread] = message
        inbox.finish(key)

    def event(self, event):
        params = event.get("params") or {}
        method = event.get("method")
        if method in ("turn/completed", "thread/compacted"):
            self.running.pop(params.get("threadId"), None)
        elif method != "supervisor/appServerExited":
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
            for message in kb.pull(1 if any(agent.running for agent in workers.values()) else 10):
                inbox.accept(message)
                kb.ack(message["deliveryId"])
        except (OSError, AppServerError, subprocess.SubprocessError) as error:
            LOGGER.warning("Supervisor operation failed: %s", error)
            time.sleep(2)


if __name__ == "__main__":
    main()
