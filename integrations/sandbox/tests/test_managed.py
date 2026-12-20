from __future__ import annotations

import sys
import tempfile
import unittest
from pathlib import Path
from unittest.mock import Mock

sys.path.insert(0, str(Path(__file__).resolve().parents[1]))
from managed import Agent, Inbox
from supervisor import AppServerError
from test_supervisor import FakeMemory, FakeServer


class ManagedAgentTests(unittest.TestCase):
    def setUp(self):
        folder = tempfile.TemporaryDirectory()
        self.addCleanup(folder.cleanup)
        self.path = Path(folder.name) / "inbox.db"
        self.inbox = Inbox(self.path)
        self.addCleanup(self.inbox.db.close)
        self.kb = Mock()
        self.kb.supervisor.return_value = {"accepted": True}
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
        self.kb.supervisor.side_effect = None
        self.agent.event({"method": "turn/completed", "params": {"threadId": "new-1"}}, self.inbox)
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

    def task(self, name, thread=None):
        return dict(self.message(name, thread), kind="task", taskId=name, attempt=1)

    def test_claim_and_bind_before_first_prompt_and_retry_a_lost_binding_reply(self):
        self.inbox.accept(self.task("api"))
        self.inbox.accept(self.task("api"))
        calls = []

        def handle(action, **values):
            calls.append(action)
            if action == "tasks/claim":
                return {"accepted": True, "taskId": "api", "attempt": 1, "input": "Build API"}
            self.assertEqual(["thread/start"], self.server.methods())
            if calls.count("tasks/bind") == 1:
                raise OSError("lost reply")
            return True

        self.kb.supervisor.side_effect = handle
        with self.assertRaises(OSError):
            self.dispatch()
        self.dispatch()
        self.assertEqual(["tasks/claim", "tasks/bind"] * 2, calls)
        self.assertEqual(["thread/start", "turn/start"], self.server.methods())
        self.assertEqual("Your task ID is api.\n\nBuild API", self.server.requests[-1][1]["input"][0]["text"])

    def test_completed_turn_reports_only_the_matching_final_answer_and_serializes_compaction(self):
        self.inbox.accept(self.message("start"))
        self.dispatch()
        self.agent.running["new-1"]["turnId"] = "first"
        for turn, phase, text in [("first", "commentary", "progress"), ("first", "final_answer", "answer"),
                                  ("old", "final_answer", "stale")]:
            self.agent.event({"method": "item/completed", "params": {
                "threadId": "new-1", "turnId": turn,
                "item": {"id": "item", "type": "agentMessage", "phase": phase, "text": text}
            }}, self.inbox)
        self.inbox.accept(self.message("follow", "new-1"))
        self.agent.event({"method": "turn/completed", "params": {
            "threadId": "new-1", "turn": {"status": "completed", "id": "first"}
        }}, self.inbox)
        self.kb.supervisor.side_effect = [OSError("lost reply"), True, {"accepted": True}]
        with self.assertRaises(OSError):
            self.dispatch()
        self.dispatch()
        report = self.kb.supervisor.call_args.kwargs
        self.assertEqual("answer", report["answer"])
        self.assertTrue(report["pending"])
        self.assertEqual("thread/compact/start", self.server.methods()[-1])
        self.assertEqual(1, self.server.methods().count("turn/start"))
        self.agent.event({"method": "thread/compacted", "params": {"threadId": "new-1"}}, self.inbox)
        self.dispatch()
        self.assertEqual(2, self.server.methods().count("turn/start"))
        self.assertEqual([], self.inbox.pending())

    def test_failed_resume_reports_failure_and_a_stale_attempt_does_not_start(self):
        self.inbox.accept(self.task("api", "existing"))
        self.kb.supervisor.side_effect = [
            {"accepted": True, "taskId": "api", "threadId": "existing", "attempt": 1}, False,
            {"accepted": False}]
        self.server.failing.add("thread/resume")
        for key, work in self.inbox.pending():
            with self.assertRaises(AppServerError) as error:
                self.agent.dispatch(key, work, self.inbox)
            self.agent.failure(key, work, self.inbox, error.exception)
        self.dispatch()
        self.assertIn("thread/resume", self.kb.supervisor.call_args.kwargs["failure"])
        self.inbox.accept(self.task("stale"))
        self.dispatch()
        self.assertNotIn("turn/start", self.server.methods())
        self.assertEqual([], self.inbox.pending())
