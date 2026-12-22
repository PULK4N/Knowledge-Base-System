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

    def message(self, key, thread=None, kind="message"):
        return dict(messageId=key, agentId="dev", kind=kind, text="work", threadId=thread)

    def task(self, key, thread=None):
        return dict(self.message(key, thread, "task"), rootTaskId="root", taskId=key)

    def dispatch(self):
        for key, work in self.inbox.pending():
            self.agent.dispatch(key, work, self.inbox)

    def test_independent_threads_run_together_and_a_busy_thread_waits(self):
        self.inbox.accept(self.message("a"))
        self.inbox.accept(self.message("b"))
        self.dispatch()
        self.assertEqual(["thread/start", "turn/start"] * 2, self.server.methods())
        self.kb.supervisor.assert_not_called()
        self.inbox.accept(self.message("c", "new-1"))
        self.dispatch()
        self.assertEqual(1, len(self.inbox.pending()))
        self.agent.event({"method": "turn/completed", "params": {"threadId": "new-1"}})
        self.dispatch()
        self.assertEqual(3, self.server.methods().count("turn/start"))
        self.assertEqual([], self.inbox.pending())

    def test_a_new_task_thread_is_bound_before_its_prompt_and_a_lost_reply_does_not_restart_it(self):
        self.inbox.accept(self.task("api"))
        self.kb.supervisor.side_effect = [OSError("lost reply"), True]
        with self.assertRaises(OSError):
            self.dispatch()
        self.assertEqual(["thread/start"], self.server.methods())
        self.dispatch()
        self.assertEqual(["thread/start", "turn/start"], self.server.methods())
        self.kb.supervisor.assert_called_with("tasks/threads", rootTaskId="root", taskId="api", threadId="new-1")
        self.assertEqual(2, self.kb.supervisor.call_count)

    def test_a_follow_up_task_and_a_compact_reuse_their_thread_without_binding(self):
        self.inbox.accept(self.task("api", "existing"))
        self.dispatch()
        self.agent.event({"method": "turn/completed", "params": {"threadId": "existing"}})
        self.inbox.accept(self.message("compact", "existing", "compact"))
        self.dispatch()
        self.assertEqual(["thread/resume", "turn/start", "thread/compact/start"], self.server.methods())
        self.kb.supervisor.assert_not_called()
        self.inbox.accept(self.message("later", "existing"))
        self.dispatch()
        self.assertEqual(1, len(self.inbox.pending()))
        self.agent.event({"method": "thread/compacted", "params": {"threadId": "existing"}})
        self.dispatch()
        self.assertEqual([], self.inbox.pending())

    def test_a_redelivered_message_is_accepted_once(self):
        self.inbox.accept(self.message("a"))
        self.dispatch()
        inbox = Inbox(self.path)
        self.addCleanup(inbox.db.close)
        inbox.accept(self.message("a"))
        self.assertEqual([], inbox.pending())


if __name__ == "__main__":
    unittest.main()
