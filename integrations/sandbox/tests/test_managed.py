from __future__ import annotations

import sys
import tempfile
import threading
import unittest
from pathlib import Path
from unittest.mock import Mock, patch

sys.path.insert(0, str(Path(__file__).resolve().parents[1]))
from managed import Agent, Inbox, Refused, agent_settings
from supervisor import AppServerError
from test_supervisor import FakeMemory, FakeServer


class CodexServer(FakeServer):
    """Answers which threads are active. Status checks are not recorded, so tests list only the real work."""

    def __init__(self):
        super().__init__()
        self.active = set()
        self.errors_by_method = {}
        self.on_request = None

    def request(self, method, params, timeout=120):
        if method == "thread/read":
            return {"thread": {"status": {"type": "active" if params["threadId"] in self.active else "idle"}}}
        if method in self.errors_by_method:
            self.requests.append((method, params))
            raise AppServerError(self.errors_by_method[method])
        answer = super().request(method, params, timeout)
        if self.on_request:
            self.on_request(method, params)
        return answer


class ManagedAgentTests(unittest.TestCase):
    def setUp(self):
        folder = tempfile.TemporaryDirectory()
        self.addCleanup(folder.cleanup)
        self.path = Path(folder.name) / "inbox.db"
        self.inbox = Inbox(self.path)
        self.addCleanup(self.inbox.db.close)
        self.kb = Mock()
        self.server = CodexServer()
        self.now = 0.0
        self.agent = Agent(self.server, self.kb, "dev", "/workspace", None, None, FakeMemory(), lambda: self.now)

    def turn(self, method, thread, turn):
        self.agent.observe({"method": method, "params": {"threadId": thread, "turn": {"id": turn}}})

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
        self.assertEqual(1, len(self.inbox.pending()), "Codex may still call a thread idle right after a start")
        self.now, self.server.active = 5.0, {"new-1"}
        self.dispatch()
        self.assertEqual(1, len(self.inbox.pending()))
        self.server.active = set()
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
        self.now += 5
        self.inbox.accept(self.message("compact", "existing", "compact"))
        self.dispatch()
        self.assertEqual(["thread/resume", "turn/start", "thread/compact/start"], self.server.methods())
        self.kb.supervisor.assert_not_called()
        self.inbox.accept(self.message("later", "existing"))
        self.dispatch()
        self.assertEqual(1, len(self.inbox.pending()))
        self.now += 5
        self.dispatch()
        self.assertEqual([], self.inbox.pending())

    def test_turns_carry_the_agents_reasoning_effort_only_when_it_has_one(self):
        for effort, expected in (("high", "high"), (None, None)):
            with self.subTest(effort=effort):
                self.server = CodexServer()
                self.agent = Agent(self.server, self.kb, "dev", "/workspace", "gpt-6.1-sol", effort, FakeMemory())
                self.inbox.accept(self.message("effort-" + str(effort)))
                self.dispatch()
                turns = [params for method, params in self.server.requests if method == "turn/start"]
                self.assertEqual([expected], [params.get("effort") for params in turns])
                self.assertEqual("gpt-6.1-sol", next(
                    params for method, params in self.server.requests if method == "thread/start").get("model"))

    def test_an_agents_own_model_and_reasoning_replace_the_container_defaults(self):
        config = {"agentModels": {"dev": {"model": " gpt-6.1-luna ", "reasoning": "high"},
                                  "blank": {"model": "", "reasoning": ""}}}
        cases = (("dev", "gpt-6.1-sol", ("gpt-6.1-luna", "high")),
                 ("blank", "gpt-6.1-sol", ("gpt-6.1-sol", None)),
                 ("missing", "gpt-6.1-sol", ("gpt-6.1-sol", None)),
                 ("blank", "", (None, None)))
        for agent_id, container_model, expected in cases:
            with self.subTest(agent=agent_id, container=container_model):
                with patch.dict("os.environ", {"CODEX_MODEL": container_model}):
                    self.assertEqual(expected, agent_settings(config, agent_id))

    def test_a_missed_end_of_turn_does_not_block_queued_work(self):
        self.turn("turn/started", "t", "turn-1")
        self.inbox.accept(self.message("later", "t"))
        self.dispatch()
        self.assertEqual([], self.inbox.pending())
        self.assertFalse(self.agent.has_turns)

    def test_a_message_goes_to_codex_at_once_and_removes_only_its_threads_waiting_compact(self):
        self.server.active = {"t"}
        self.turn("turn/started", "t", "turn-1")
        for key, thread, kind in (("c1", "t", "compact"), ("c2", "u", "compact"), ("r1", "t", "result")):
            self.inbox.accept(self.message(key, thread, kind))
        self.agent.send("t", "hello", False, self.inbox)
        self.assertEqual(["thread/resume", "turn/start"], self.server.methods())
        self.assertEqual(["c2", "r1"], [key for key, _ in self.inbox.pending()])

    def test_a_compact_removed_while_the_loop_reads_the_inbox_is_not_started(self):
        self.inbox.accept(self.message("c1", "t", "compact"))
        pending = self.inbox.pending()
        self.inbox.drop_compacts("dev", "t")
        for key, work in pending:
            self.agent.dispatch(key, work, self.inbox)
        self.assertEqual([], self.server.methods())

    def test_stop_and_send_starts_the_new_turn_after_the_old_one_ended(self):
        self.server.active = {"t"}
        self.turn("turn/started", "t", "turn-1")
        order = []

        def on_request(method, params):
            order.append(method)
            if method == "turn/interrupt":
                self.assertEqual("turn-1", params["turnId"])

                def end():
                    order.append("ended")
                    self.turn("turn/completed", "t", "turn-1")
                threading.Timer(0.05, end).start()

        self.server.on_request = on_request
        self.agent.send("t", "hello", True, self.inbox)
        self.assertEqual(["turn/interrupt", "ended", "thread/resume", "turn/start"], order)

    def test_the_late_end_of_an_old_turn_keeps_the_new_one_stoppable(self):
        self.turn("turn/started", "t", "turn-2")
        self.turn("turn/completed", "t", "turn-1")
        self.assertEqual("turn-2", self.agent.turns["t"].id)

    def test_stopping_an_idle_thread_is_refused(self):
        actions = (lambda: self.agent.stop("t"), lambda: self.agent.send("t", "hello", True, self.inbox))
        for known_turn in (False, True):
            for action in actions:
                with self.subTest(known_turn=known_turn):
                    if known_turn:
                        self.turn("turn/started", "t", "turn-1")
                        self.server.errors_by_method = {"turn/interrupt": "no active turn to interrupt"}
                    with self.assertRaises(Refused) as refused:
                        action()
                    self.assertEqual("NothingRunning", refused.exception.code)
        self.assertNotIn("turn/start", self.server.methods())

    def test_everything_is_refused_while_compacting_and_works_again_when_it_ended_unnoticed(self):
        self.inbox.accept(self.message("c1", "t", "compact"))
        self.dispatch()
        self.now, self.server.active = 5.0, {"t"}
        actions = (lambda: self.agent.stop("t"), lambda: self.agent.send("t", "hello", False, self.inbox),
                   lambda: self.agent.send("t", "hello", True, self.inbox))
        for turn_seen in (False, True):
            if turn_seen:
                self.turn("turn/started", "t", "compact-turn")
            for action in actions:
                with self.subTest(turn_seen=turn_seen), self.assertRaises(Refused) as refused:
                    action()
                self.assertEqual("Compacting", refused.exception.code)
        self.server.active = set()
        self.agent.send("t", "hello", False, self.inbox)
        self.assertEqual("turn/start", self.server.methods()[-1])

    def test_a_compact_only_codex_knows_about_is_refused_too(self):
        self.server.errors_by_method = {"turn/start": "failed: ActiveTurnNotSteerable { turn_kind: Compact }"}
        with self.assertRaises(Refused) as refused:
            self.agent.send("t", "hello", False, self.inbox)
        self.assertEqual("Compacting", refused.exception.code)

    def test_a_redelivered_message_is_accepted_once(self):
        self.inbox.accept(self.message("a"))
        self.dispatch()
        inbox = Inbox(self.path)
        self.addCleanup(inbox.db.close)
        inbox.accept(self.message("a"))
        self.assertEqual([], inbox.pending())


if __name__ == "__main__":
    unittest.main()
