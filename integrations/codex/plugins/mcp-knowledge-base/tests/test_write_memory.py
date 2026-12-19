import importlib.util
import io
import json
import tempfile
import unittest
import urllib.request
import urllib.error
import os
from pathlib import Path
from unittest import mock


SCRIPT = Path(__file__).parents[1] / "hooks" / "write_memory.py"
SPEC = importlib.util.spec_from_file_location("write_memory", SCRIPT)
write_memory = importlib.util.module_from_spec(SPEC)
assert SPEC.loader is not None
SPEC.loader.exec_module(write_memory)


SESSION_ID = "019fb72e-e0c3-7452-b32b-5bbf65433c98"
TURN_ID = "019fb72e-e3c3-7093-a89d-050d309ca4ac"


class FakeClient:
    def __init__(self):
        self.payloads = []

    def record(self, payload):
        self.payloads.append(payload)


class FailingClient:
    def record(self, payload):
        raise write_memory.MemoryHookError("API offline")


class WriteMemoryTests(unittest.TestCase):
    def test_hook_input_is_read_as_utf8_with_or_without_bom(self):
        event = {"cwd": "C:\\Users\\Đorđe Á", "prompt": "Zdravo 😀 ’"}
        encoded = json.dumps(event, ensure_ascii=False).encode("utf-8")
        for raw in (encoded, b"\xef\xbb\xbf" + encoded):
            with self.subTest(bom=raw != encoded):
                self.assertEqual(event, write_memory.read_event(io.BytesIO(raw)))
        with self.assertRaises(write_memory.MemoryHookError):
            write_memory.read_event(io.BytesIO(b'{"cwd": "\xff"}'))

    def test_delivery_filters_invalid_unicode_and_nul_including_existing_queue_records(self):
        cases = [
            ("before\udc9dafter", "beforeafter"),
            ("\ud800hello\udfff", "hello"),
            ("\ud800\ud83d\ude00\udc9d", "\U0001f600"),
            ("\U0001f600 caf\u00e9 \u4f60\u597d", "\U0001f600 caf\u00e9 \u4f60\u597d"),
            (r"literal \uDC9D", r"literal \uDC9D"),
            ("nul\x00 from\x00 windows", "nul from windows"),
        ]
        for original, expected in cases:
            with self.subTest(original=repr(original)), tempfile.TemporaryDirectory() as data:
                queue = write_memory.MemoryHookQueue(Path(data))
                event = self.event(
                    "Stop", nested=[{"text\udc9d": original}, None, True, 42]
                )
                queue.enqueue(event)
                with mock.patch.object(write_memory.urllib.request, "urlopen") as send:
                    queue.drain(write_memory.MemoryApiClient("http://localhost/memory"))

                request = send.call_args.args[0]
                sent = json.loads(request.data)
                self.assertEqual(
                    [{"text": expected}, None, True, 42], sent["nested"]
                )
                self.assertEqual(SESSION_ID, sent["session_id"])
                self.assertEqual([], list(Path(data).glob("*.json")))

    def test_filter_does_not_silently_overwrite_colliding_keys(self):
        with mock.patch.object(write_memory.urllib.request, "urlopen") as send:
            with self.assertRaisesRegex(write_memory.MemoryHookError, "duplicate"):
                write_memory.MemoryApiClient("http://localhost/memory").record(
                    {"text": "first", "text\udc9d": "second"}
                )
            send.assert_not_called()

    def test_memory_hook_url_uses_knowledge_base_override(self):
        with mock.patch.dict(
            write_memory.os.environ,
            {
                "MCP_KNOWLEDGE_BASE_MEMORY_HOOK_URL": (
                    "http://knowledge-base/memory-hooks"
                )
            },
            clear=True,
        ):
            self.assertEqual(
                "http://knowledge-base/memory-hooks",
                write_memory._memory_hook_url(),
            )

    def test_memory_hook_url_uses_knowledge_base_mcp_url(self):
        with mock.patch.dict(
            write_memory.os.environ,
            {"MCP_KNOWLEDGE_BASE_URL": "http://knowledge-base/mcp"},
            clear=True,
        ):
            self.assertEqual(
                "http://knowledge-base/api/memory/codex/prompt-hooks",
                write_memory._memory_hook_url(),
            )

    def test_queue_directory_prefers_the_shared_queue_variable(self):
        with tempfile.TemporaryDirectory() as data:
            shared = str(Path(data) / "shared-queue")
            for environment, expected in (
                ({"PLUGIN_DATA": data}, Path(data) / "memory-queue"),
                (
                    {"PLUGIN_DATA": data, "MCP_KNOWLEDGE_BASE_MEMORY_QUEUE": shared},
                    Path(shared),
                ),
            ):
                with self.subTest(environment=environment), mock.patch.dict(
                    write_memory.os.environ, environment, clear=True
                ):
                    self.assertEqual(expected, write_memory._queue_directory())

    def test_commentary_url_uses_override_or_knowledge_base_mcp_url(self):
        for environment, expected in (
            (
                {"MCP_KNOWLEDGE_BASE_URL": "http://knowledge-base/mcp"},
                "http://knowledge-base/api/memory/codex/commentary",
            ),
            (
                {"MCP_KNOWLEDGE_BASE_COMMENTARY_URL": "http://knowledge-base/custom"},
                "http://knowledge-base/custom",
            ),
        ):
            with self.subTest(environment=environment), mock.patch.dict(
                write_memory.os.environ, environment, clear=True
            ):
                self.assertEqual(expected, write_memory._commentary_url())

    def test_commentary_records_are_sent_to_the_commentary_endpoint(self):
        commentary = {
            "hook_event_name": "Commentary",
            "session_id": SESSION_ID,
            "turn_id": TURN_ID,
            "item_id": "item-2",
            "text": "Checking the log",
        }
        stop = self.event("Stop", last_assistant_message="Done")
        with mock.patch.dict(
            write_memory.os.environ,
            {
                "MCP_KNOWLEDGE_BASE_MEMORY_HOOK_URL": "http://knowledge-base/prompts",
                "MCP_KNOWLEDGE_BASE_COMMENTARY_URL": "http://knowledge-base/commentary",
            },
            clear=True,
        ), mock.patch.object(write_memory.urllib.request, "urlopen") as deliver:
            client = write_memory.RoutedMemoryApiClient()
            client.record(commentary)
            client.record(stop)

        self.assertEqual(
            [
                ("http://knowledge-base/commentary", commentary),
                ("http://knowledge-base/prompts", stop),
            ],
            [
                (call.args[0].full_url, json.loads(call.args[0].data))
                for call in deliver.call_args_list
            ],
        )

    def test_user_prompt_is_queued_and_worker_is_started(self):
        with tempfile.TemporaryDirectory() as data:
            queue = write_memory.MemoryHookQueue(Path(data))
            starts = []
            event = self.event("UserPromptSubmit", prompt="Remember this")

            output = write_memory.process_hook(
                event,
                queue=queue,
                worker_starter=lambda: starts.append(True),
            )

            self.assertIsNone(output)
            self.assertEqual([True], starts)
            queued = list(Path(data).glob("*.json"))
            self.assertEqual(1, len(queued))
            self.assertIn("Remember this", queued[0].read_text(encoding="utf-8"))

    def test_recorded_payload_carries_the_sandbox_id_only_inside_a_sandbox(self):
        for sandbox_id, expected in (("s1", "s1"), ("", None)):
            with self.subTest(sandbox_id=sandbox_id), tempfile.TemporaryDirectory() as data:
                queue = write_memory.MemoryHookQueue(Path(data))
                with mock.patch.dict(os.environ, {"KB_SANDBOX_ID": sandbox_id}):
                    write_memory.process_hook(
                        self.event("UserPromptSubmit", prompt="Hi"),
                        queue=queue,
                        worker_starter=lambda: None,
                    )

                queued = json.loads(next(Path(data).glob("*.json")).read_text(encoding="utf-8"))
                self.assertEqual(expected, queued.get("kb_sandbox_id"))

    def test_stop_payload_is_forwarded_by_queue_drain(self):
        with tempfile.TemporaryDirectory() as data:
            queue = write_memory.MemoryHookQueue(Path(data))
            event = self.event("Stop", last_assistant_message="Implemented it.")
            queue.enqueue(event)
            client = FakeClient()

            queue.drain(client)

            self.assertEqual([event], client.payloads)
            self.assertEqual([], list(Path(data).glob("*.json")))

    def test_failed_delivery_remains_queued_for_a_later_retry(self):
        with tempfile.TemporaryDirectory() as data:
            queue = write_memory.MemoryHookQueue(Path(data))
            event = self.event("UserPromptSubmit", prompt="Keep me")
            queue.enqueue(event)

            write_memory.drain_queue(queue=queue, client=FailingClient())

            self.assertEqual(1, len(list(Path(data).glob("*.json"))))
            self.assertEqual("API offline", queue.last_failure())

            client = FakeClient()
            queue.drain(client)
            self.assertEqual([event], client.payloads)
            self.assertIsNone(queue.last_failure())

    def test_compaction_requests_a_summary_for_the_current_thread(self):
        output = write_memory.process_hook(
            {
                "hook_event_name": "SessionStart",
                "source": "compact",
                "session_id": SESSION_ID,
            }
        )

        context = output["hookSpecificOutput"]["additionalContext"]
        self.assertIn("memory_summary_add", context)
        self.assertNotIn(SESSION_ID, context)
        self.assertIn("two-to-four paragraph", context)

    def test_tool_payloads_are_not_recorded(self):
        with tempfile.TemporaryDirectory() as data:
            queue = write_memory.MemoryHookQueue(Path(data))
            output = write_memory.process_hook(
                self.event("PostToolUse", tool_response="large output"),
                queue=queue,
                worker_starter=lambda: self.fail("worker should not start"),
            )

            self.assertIsNone(output)
            self.assertEqual([], list(Path(data).glob("*.json")))

    @staticmethod
    def event(event_name, **values):
        return {
            "hook_event_name": event_name,
            "session_id": SESSION_ID,
            "turn_id": TURN_ID,
            **values,
        }


class ApiKeyTests(unittest.TestCase):
    def test_sends_kb_api_key_as_a_bearer_token(self):
        request = urllib.request.Request("http://localhost:5231/api")

        with mock.patch.dict(os.environ, {"KB_API_KEY": " CfDJ8key "}):
            write_memory._add_api_key(request)

        self.assertEqual("Bearer CfDJ8key", request.get_header("Authorization"))

    def test_without_kb_api_key_sends_no_authorization_header(self):
        for value in (None, "", "   "):
            with self.subTest(value=value):
                request = urllib.request.Request("http://localhost:5231/api")
                environment = {} if value is None else {"KB_API_KEY": value}

                with mock.patch.dict(os.environ, environment):
                    if value is None:
                        os.environ.pop("KB_API_KEY", None)
                    write_memory._add_api_key(request)

                self.assertIsNone(request.get_header("Authorization"))


if __name__ == "__main__":
    unittest.main()
