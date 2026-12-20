from __future__ import annotations

import sys
import tempfile
import unittest
from pathlib import Path
from unittest.mock import Mock

sys.path.insert(0, str(Path(__file__).resolve().parents[1]))
from managed import Agent, Inbox
from test_supervisor import FakeMemory, FakeServer


class ManagedAgentTests(unittest.TestCase):
    def setUp(self):
        folder = tempfile.TemporaryDirectory()
        self.addCleanup(folder.cleanup)
        self.path = Path(folder.name) / "inbox.db"
        self.inbox = Inbox(self.path)
        self.addCleanup(self.inbox.db.close)
        self.kb = Mock()
        self.server = FakeServer()
        self.agent = Agent(self.server, self.kb, "dev", "/workspace", None, FakeMemory())

    def message(self, key, thread=None):
        return dict(messageId=key, agentId="dev", kind="message", text="work", threadId=thread)

    def dispatch(self):
        for key, work in self.inbox.pending():
            self.agent.dispatch(key, work, self.inbox)

    def test_registers_threads_before_prompt_and_runs_independent_turns_concurrently(self):
        self.inbox.accept(self.message("a"))
        self.inbox.accept(self.message("b"))
        self.kb.supervisor.side_effect = lambda *a, **kw: self.assertEqual("thread/start", self.server.methods()[-1])
        self.dispatch()
        self.assertEqual(2, self.kb.supervisor.call_count)
        self.assertEqual(["thread/start", "turn/start"] * 2, self.server.methods())
        self.assertEqual({"new-1", "new-2"}, set(self.agent.running))
        self.inbox.accept(self.message("c", "new-1"))
        self.dispatch()
        self.assertEqual(1, len(self.inbox.pending()))
        self.agent.event({"method": "turn/completed", "params": {"threadId": "new-1"}})
        self.dispatch()
        self.assertEqual(3, self.server.methods().count("turn/start"))
        self.assertEqual([], self.inbox.pending())

    def test_retries_binding_without_restarting_thread_or_replaying_delivery(self):
        self.inbox.accept(self.message("a"))
        self.kb.supervisor.side_effect = [OSError("offline"), True]
        with self.assertRaises(OSError):
            self.dispatch()
        self.assertNotIn("turn/start", self.server.methods())
        self.dispatch()
        inbox = Inbox(self.path)
        self.addCleanup(inbox.db.close)
        inbox.accept(self.message("a"))
        self.assertEqual([], inbox.pending())
        self.assertEqual(["thread/start", "turn/start"], self.server.methods())
