from __future__ import annotations

import socket
import sys
import tempfile
import threading
import time
import unittest
import urllib.error
import urllib.request
import uuid
from pathlib import Path
from unittest.mock import Mock

sys.path.insert(0, str(Path(__file__).resolve().parents[1]))
import uvicorn  # noqa: E402
from fastapi.testclient import TestClient  # noqa: E402
from managed import Agent, Inbox  # noqa: E402
from server import create_app, server_config  # noqa: E402
from test_managed import CodexServer  # noqa: E402
from test_supervisor import FakeMemory  # noqa: E402

AGENT = str(uuid.uuid4())
THREAD = str(uuid.uuid4())


class ServerTests(unittest.TestCase):
    def setUp(self):
        folder = tempfile.TemporaryDirectory()
        self.addCleanup(folder.cleanup)
        self.inbox = Inbox(Path(folder.name) / "inbox.db")
        self.addCleanup(self.inbox.db.close)
        self.codex = CodexServer()
        self.agent = Agent(self.codex, Mock(), AGENT, "/workspace", None, None, FakeMemory())
        self.workers = {AGENT: self.agent}
        self.kb_address = "testclient"
        self.app = create_app(self.workers, self.inbox, lambda address: address == self.kb_address)
        self.client = TestClient(self.app)

    def send(self, interrupt=False, agent=AGENT):
        return self.client.post(f"/threads/{THREAD}/messages",
                                json={"agentId": agent, "text": "hello", "interrupt": interrupt})

    def stop(self):
        return self.client.post(f"/threads/{THREAD}/stop", json={"agentId": AGENT})

    def test_a_new_thread_returns_its_id(self):
        answer = self.client.post("/threads", json={"agentId": AGENT})
        self.assertEqual((200, {"threadId": "new-1"}), (answer.status_code, answer.json()))

    def test_a_message_and_a_stop_reach_codex(self):
        self.assertEqual(204, self.send().status_code)
        self.agent.observe({"method": "turn/started", "params": {"threadId": THREAD, "turn": {"id": "turn-1"}}})
        self.codex.on_request = lambda method, _: self.agent.observe(
            {"method": "turn/completed", "params": {"threadId": THREAD, "turn": {"id": "turn-1"}}})
        self.assertEqual(204, self.stop().status_code)
        self.assertEqual(["thread/resume", "turn/start", "turn/interrupt"], self.codex.methods())

    def test_errors_carry_a_code_and_a_message(self):
        def compacting():
            self.agent.compact_requested.add(THREAD)
            self.codex.active = {THREAD}

        def codex_fails():
            self.codex.errors_by_method = {"turn/start": "turn/start failed"}

        def codex_is_gone():
            self.codex.alive = False

        cases = ((lambda: None, self.stop, 409, "NothingRunning"),
                 (lambda: None, lambda: self.send(interrupt=True), 409, "NothingRunning"),
                 (lambda: None, lambda: self.send(agent=str(uuid.uuid4())), 404, "UnknownAgent"),
                 (compacting, self.send, 409, "Compacting"),
                 (compacting, self.stop, 409, "Compacting"),
                 (codex_fails, self.send, 502, "CodexError"),
                 (codex_is_gone, self.send, 502, "CodexError"))
        for arrange, act, status, code in cases:
            with self.subTest(status=status, code=code):
                self.setUp()
                arrange()
                answer = act()
                self.assertEqual((status, code), (answer.status_code, answer.json()["code"]))
                self.assertTrue(answer.json()["message"])

    def test_a_replaced_agent_is_used_from_then_on(self):
        self.codex.alive = False
        replacement = CodexServer()
        self.workers[AGENT] = Agent(replacement, Mock(), AGENT, "/workspace", None, None, FakeMemory())
        self.assertEqual(204, self.send().status_code)
        self.assertIn("turn/start", replacement.methods())

    def test_other_callers_are_turned_away_even_when_they_claim_the_kbs_address(self):
        self.kb_address = "10.9.8.7"
        with socket.socket() as probe:
            probe.bind(("127.0.0.1", 0))
            port = probe.getsockname()[1]
        running = uvicorn.Server(server_config(self.app, "127.0.0.1", port))
        thread = threading.Thread(target=running.run, daemon=True)
        thread.start()
        self.addCleanup(thread.join, 5)
        self.addCleanup(setattr, running, "should_exit", True)
        deadline = time.time() + 5
        while not running.started and time.time() < deadline:
            time.sleep(0.02)
        request = urllib.request.Request(
            f"http://127.0.0.1:{port}/threads", b'{"agentId": "%s"}' % AGENT.encode(),
            {"Content-Type": "application/json", "X-Forwarded-For": "10.9.8.7"})
        with self.assertRaises(urllib.error.HTTPError) as error:
            urllib.request.urlopen(request, timeout=5)
        error.exception.close()
        self.assertEqual(403, error.exception.code)
        self.assertEqual([], self.codex.requests)


if __name__ == "__main__":
    unittest.main()
