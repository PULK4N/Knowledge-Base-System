from __future__ import annotations

import importlib.util
import json
import sys
import tempfile
import unittest
from pathlib import Path
from typing import Any, Dict, List, Optional

sys.path.insert(0, str(Path(__file__).resolve().parents[1]))

import supervisor  # noqa: E402

FIXTURES = Path(__file__).resolve().parent / "fixtures"
PLUGIN_HOOK = (Path(__file__).resolve().parents[2]
               / "codex" / "plugins" / "mcp-knowledge-base" / "hooks" / "write_memory.py")

THREAD = "11111111-1111-1111-1111-111111111111"
OTHER = "22222222-2222-2222-2222-222222222222"


class FakeServer:
    """Records requests like `codex app-server` would receive them."""

    def __init__(self, hooks: Optional[List[Dict[str, Any]]] = None):
        self.requests: List[tuple] = []
        self.errors: List[Any] = []
        self.hooks = hooks or []
        self.failing: set = set()
        self.alive = True
        self._threads = 0

    def request(self, method: str, params: Dict[str, Any], timeout: float = 120) -> Any:
        self.requests.append((method, params))
        if method in self.failing:
            raise supervisor.AppServerError(f"{method} failed")
        if method == "thread/start":
            self._threads += 1
            return {"thread": {"id": f"new-{self._threads}"}}
        if method == "hooks/list":
            return {"data": [{"cwd": "/workspace", "hooks": self.hooks, "errors": [], "warnings": []}]}
        return {}

    def notify(self, method: str, params: Optional[Dict[str, Any]] = None) -> None:
        self.requests.append((method, params))

    def respond_error(self, request_id: Any, message: str) -> None:
        self.errors.append(request_id)

    def methods(self) -> List[str]:
        return [method for method, _ in self.requests]


class FakeKb:
    def __init__(self) -> None:
        self.messages: List[Dict[str, Any]] = []
        self.acked: List[str] = []

    def send(self, kind: str, thread: Optional[str] = None, text: Optional[str] = None) -> None:
        self.messages.append({"deliveryId": f"d{len(self.messages) + len(self.acked)}",
                              "kind": kind, "threadId": thread, "text": text})

    def pull(self, wait_seconds: int) -> List[Dict[str, Any]]:
        return [self.messages.pop(0)] if self.messages else []

    def ack(self, delivery_id: str) -> None:
        self.acked.append(delivery_id)


class FakeMemory:
    def __init__(self, error: Optional[Exception] = None) -> None:
        self.commentary: List[tuple] = []
        self.error = error

    def add_commentary(self, thread_id: str, turn_id: str, item_id: str, text: str) -> None:
        if self.error:
            raise self.error
        self.commentary.append((thread_id, turn_id, item_id, text))


def commentary_event() -> Dict[str, Any]:
    """item/completed as codex-cli 0.174.0's app-server protocol defines it (generate-ts)."""
    return json.loads((FIXTURES / "item_completed_commentary.json").read_text(encoding="utf-8"))


class SupervisorTests(unittest.TestCase):
    def setUp(self) -> None:
        self._temp = tempfile.TemporaryDirectory()
        self.state = Path(self._temp.name)
        self.server = FakeServer()
        self.kb = FakeKb()
        self.memory = FakeMemory()
        self.supervisor = self.create()

    def tearDown(self) -> None:
        self._temp.cleanup()

    def create(self, model: Optional[str] = "gpt-6.1-sol") -> supervisor.Supervisor:
        return supervisor.Supervisor(
            self.server, self.kb, supervisor.WaitingList(self.state / "waiting.json"), "/workspace", model,
            self.memory)

    def pull_all(self) -> None:
        while self.kb.messages:
            self.supervisor.poll_kb()

    def turns(self) -> List[tuple]:
        return [(params["threadId"], params["input"][0]["text"])
                for method, params in self.server.requests if method == "turn/start"]

    def complete(self, thread: str) -> None:
        self.supervisor.handle_event({"method": "turn/completed", "params": {"threadId": thread, "turn": {}}})

    def test_a_message_without_a_thread_starts_one(self) -> None:
        self.kb.send("message", text="Build the API")
        self.pull_all()
        self.supervisor.start_next()

        self.assertEqual(["thread/start", "turn/start"], self.server.methods())
        self.assertEqual([("new-1", "Build the API")], self.turns())
        self.assertEqual("never", self.server.requests[0][1]["approvalPolicy"])

    def test_work_waits_while_a_turn_runs_and_starts_in_order_after_it(self) -> None:
        self.kb.send("message", THREAD, "first")
        self.kb.send("result", OTHER, "build succeeded")
        self.kb.send("message", THREAD, "second")
        self.pull_all()

        self.supervisor.start_next()
        self.supervisor.start_next()
        self.assertEqual([(THREAD, "first")], self.turns())

        self.complete(OTHER)
        self.supervisor.start_next()
        self.assertEqual(1, len(self.turns()), "a completion of another thread must not end the running turn")

        self.complete(THREAD)
        self.supervisor.start_next()
        self.complete(OTHER)
        self.supervisor.start_next()
        self.assertEqual([(THREAD, "first"), (OTHER, "build succeeded"), (THREAD, "second")], self.turns())

    def test_existing_threads_are_resumed_once_before_their_first_turn(self) -> None:
        self.kb.send("message", THREAD, "one")
        self.kb.send("message", THREAD, "two")
        self.pull_all()

        self.supervisor.start_next()
        self.complete(THREAD)
        self.supervisor.start_next()

        self.assertEqual(["thread/resume", "turn/start", "turn/start"], self.server.methods())

    def test_threads_start_and_resume_on_the_configured_model(self) -> None:
        for model, expected in (("gpt-6.1-sol", "gpt-6.1-sol"), (None, None)):
            with self.subTest(model=model):
                self.server.requests.clear()
                self.supervisor = self.create(model)
                self.kb.send("message", text="new")
                self.kb.send("message", THREAD, "existing")
                self.pull_all()

                self.supervisor.start_next()
                self.complete("new-" + str(self.server._threads))
                self.supervisor.start_next()

                settings = [params for method, params in self.server.requests
                            if method in ("thread/start", "thread/resume")]
                self.assertEqual(2, len(settings))
                self.assertEqual([expected, expected], [params.get("model") for params in settings])

    def test_compact_runs_only_when_nothing_else_waits_for_that_thread(self) -> None:
        self.kb.send("compact", THREAD)
        self.kb.send("result", THREAD, "done")
        self.kb.send("compact", OTHER)
        self.pull_all()

        self.supervisor.start_next()
        self.complete(THREAD)
        self.supervisor.start_next()

        compacts = [params["threadId"] for method, params in self.server.requests if method == "thread/compact/start"]
        self.assertEqual([OTHER], compacts)
        self.assertEqual([(THREAD, "done")], self.turns())
        self.assertEqual(OTHER, self.supervisor.running_thread)
        self.supervisor.handle_event({"method": "thread/compacted", "params": {"threadId": OTHER, "turnId": "t"}})
        self.assertIsNone(self.supervisor.running_thread)

    def test_messages_are_acknowledged_once_saved_and_survive_a_restart(self) -> None:
        self.kb.send("message", THREAD, "keep me")
        self.supervisor.poll_kb()

        self.assertEqual(["d0"], self.kb.acked)
        restarted = self.create()
        self.assertEqual([supervisor.Work("message", THREAD, "keep me")], restarted.waiting.items)

    def test_work_for_a_thread_codex_refuses_is_dropped_not_retried(self) -> None:
        self.server.failing.add("thread/resume")
        self.kb.send("message", THREAD, "lost")
        self.kb.send("message", None, "fresh")
        self.pull_all()

        self.supervisor.start_next()

        self.assertEqual([("new-1", "fresh")], self.turns())
        self.assertEqual([], self.supervisor.waiting.items)

    def test_server_requests_are_answered_with_an_error(self) -> None:
        self.supervisor.handle_event({"id": 7, "method": "item/commandExecution/requestApproval", "params": {}})

        self.assertEqual([7], self.server.errors)

    def test_untrusted_kb_hooks_are_trusted_at_start(self) -> None:
        self.server.hooks = [
            {"key": "kb:hooks.json:session_start:0:0", "currentHash": "sha256:aa", "trustStatus": "untrusted"},
            {"key": "kb:hooks.json:stop:0:0", "currentHash": "sha256:bb", "trustStatus": "trusted"},
        ]

        self.supervisor.start()

        method, params = self.server.requests[-1]
        self.assertEqual("config/batchWrite", method)
        self.assertEqual(
            {"kb:hooks.json:session_start:0:0": {"trusted_hash": "sha256:aa", "enabled": True}},
            params["edits"][0]["value"])
        self.assertEqual(["initialize", "initialized", "hooks/list", "config/batchWrite"], self.server.methods())


class CommentaryTests(unittest.TestCase):
    def setUp(self) -> None:
        self.memory = FakeMemory()
        state = tempfile.TemporaryDirectory()
        self.addCleanup(state.cleanup)
        self.supervisor = supervisor.Supervisor(
            FakeServer(), FakeKb(), supervisor.WaitingList(Path(state.name) / "waiting.json"),
            "/workspace", None, self.memory)

    def test_completed_commentary_is_queued(self) -> None:
        self.supervisor.handle_event(commentary_event())

        self.assertEqual(
            [("019fb72e-e0c3-7452-b32b-5bbf65433c98", "019fb72e-e3c3-7093-a89d-050d309ca4ac", "msg_0abc",
              "I'll check the build log first, then fix the missing using in SandboxModule.")],
            self.memory.commentary)

    def test_other_agent_messages_and_events_are_not_queued(self) -> None:
        events = []
        for phase, text in (("final_answer", "Done"), ("partial_answer", "Do"), (None, "Done"),
                            ("commentary", "  ")):
            event = commentary_event()
            event["params"]["item"].update(phase=phase, text=text)
            events.append(event)
        started = commentary_event()
        started["method"] = "item/started"
        delta = {"method": "item/agentMessage/delta",
                 "params": {"threadId": THREAD, "turnId": OTHER, "itemId": "msg_0abc", "delta": "I'll"}}
        command = commentary_event()
        command["params"]["item"] = {"type": "commandExecution", "id": "call-1"}

        for event in events + [started, delta, command]:
            self.supervisor.handle_event(event)

        self.assertEqual([], self.memory.commentary)

    def test_a_queue_failure_is_logged_and_does_not_stop_the_supervisor(self) -> None:
        self.memory.error = OSError("disk full")

        with self.assertLogs(supervisor.LOGGER, "WARNING"):
            self.supervisor.handle_event(commentary_event())


class MemoryQueueTests(unittest.TestCase):
    def test_commentary_is_written_for_the_plugin_drain_worker_and_the_worker_started(self) -> None:
        started = []
        with tempfile.TemporaryDirectory() as folder:
            root = Path(folder) / "kb-memory-queue"
            queue = supervisor.MemoryQueue(root, PLUGIN_HOOK, start=lambda *args, **kwargs: started.append(args[0]))

            queue.add_commentary(THREAD, OTHER, "msg_0abc", "Checking the log")

            self.assertEqual([[sys.executable, str(PLUGIN_HOOK), "--drain"]], started)
            self.assertEqual([], list(root.glob("*.tmp")))
            spec = importlib.util.spec_from_file_location("write_memory", PLUGIN_HOOK)
            write_memory = importlib.util.module_from_spec(spec)
            spec.loader.exec_module(write_memory)
            sent = []
            client = type("Client", (), {"record": lambda self, payload: sent.append(payload)})()
            write_memory.MemoryHookQueue(root).drain(client)

        self.assertEqual(
            [{"hook_event_name": "Commentary", "session_id": THREAD, "turn_id": OTHER,
              "item_id": "msg_0abc", "text": "Checking the log"}],
            sent)


if __name__ == "__main__":
    unittest.main()
