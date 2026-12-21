import importlib.util
import json
import io
import tempfile
import unittest
import urllib.request
import urllib.error
import os
import uuid
from pathlib import Path
from unittest import mock


SCRIPT = Path(__file__).parents[1] / "hooks" / "write_memory.py"
SPEC = importlib.util.spec_from_file_location("write_memory", SCRIPT)
write_memory = importlib.util.module_from_spec(SPEC)
assert SPEC.loader is not None
SPEC.loader.exec_module(write_memory)


SESSION_ID = "019fb72e-e0c3-7452-b32b-5bbf65433c98"
OTHER_SESSION_ID = "019fb72e-e5c3-7452-b32b-5bbf65433c98"


class FakeClient:
    def __init__(self):
        self.payloads = []

    def record(self, payload):
        self.payloads.append(payload)


class FailingClient:
    def record(self, payload):
        raise write_memory.MemoryHookError("API offline")


class RejectingClient:
    """Answers like the Memory API does for a payload it can never accept."""

    def __init__(self, rejected_prompt):
        self._rejected_prompt = rejected_prompt
        self.payloads = []

    def record(self, payload):
        if payload.get("prompt") == self._rejected_prompt:
            raise write_memory.MemoryHookRejected(
                "Memory API returned HTTP 400: payload rejected"
            )
        self.payloads.append(payload)


class WriteMemoryTests(unittest.TestCase):
    def test_hook_input_is_read_as_utf8_with_or_without_bom(self):
        event = {"cwd": "C:\\Users\\Đorđe Á", "prompt": "Zdravo 😀 ’"}
        encoded = json.dumps(event, ensure_ascii=False).encode("utf-8")
        for raw in (encoded, b"\xef\xbb\xbf" + encoded):
            with self.subTest(bom=raw != encoded):
                self.assertEqual(event, write_memory.read_event(io.BytesIO(raw)))
        with self.assertRaises(write_memory.MemoryHookError):
            write_memory.read_event(io.BytesIO(b'{"cwd": "\xff"}'))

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

    def test_memory_hook_url_uses_the_claude_endpoint(self):
        with mock.patch.dict(
            write_memory.os.environ,
            {"MCP_KNOWLEDGE_BASE_URL": "http://knowledge-base/mcp"},
            clear=True,
        ):
            self.assertEqual(
                "http://knowledge-base/api/memory/claude/prompt-hooks",
                write_memory._memory_hook_url(),
            )

    def test_user_prompt_is_queued_with_a_generated_turn_id(self):
        with tempfile.TemporaryDirectory() as data:
            queue, turns = self.storage(data)
            starts = []

            output = write_memory.process_hook(
                self.event("UserPromptSubmit", prompt="Remember this"),
                queue=queue,
                turns=turns,
                worker_starter=lambda: starts.append(True),
            )

            self.assertIsNone(output)
            self.assertEqual([True], starts)
            payload = self.queued_payload(data)
            self.assertEqual("Remember this", payload["prompt"])
            self.assertEqual(SESSION_ID, payload["session_id"])
            uuid.UUID(payload["turn_id"])

    def test_pasted_images_are_queued_in_the_same_record_as_their_prompt(self):
        with tempfile.TemporaryDirectory() as data:
            queue, turns = self.storage(data)
            session = Path(data) / "session"
            (session / "scratchpad").mkdir(parents=True)
            (session / "images").mkdir()
            (session / "images" / "1.png").write_bytes(b"png")
            transcript = Path(data) / "transcript.jsonl"
            transcript.write_text(
                write_memory.json.dumps(
                    {
                        "type": "user",
                        "promptId": "prompt-1",
                        "imagePasteIds": [2],
                        "message": {
                            "content": [
                                {"type": "text", "text": "Look"},
                                {
                                    "type": "image",
                                    "source": {
                                        "type": "base64",
                                        "media_type": "image/jpeg",
                                        "data": "anBn",
                                    },
                                },
                            ]
                        },
                    }
                )
                + "\n",
                encoding="utf-8",
            )
            event = self.event(
                "UserPromptSubmit",
                prompt="Look at [Image #1] and [Image #2]",
                prompt_id="prompt-1",
                transcript_path=str(transcript),
                scratchpad_dir=str(session / "scratchpad"),
            )

            write_memory.process_hook(
                event, queue=queue, turns=turns, worker_starter=lambda: None
            )

            payload = self.queued_payload(data)
            self.assertEqual(
                {**event, "turn_id": payload["hook"]["turn_id"]},
                payload["hook"],
            )
            self.assertEqual(
                [
                    {
                        "name": "image-1.png",
                        "media_type": "image/png",
                        "content": "cG5n",
                        "placeholder": "[Image #1]",
                    },
                    {
                        "name": "image-2.jpg",
                        "media_type": "image/jpeg",
                        "content": "anBn",
                        "placeholder": "[Image #2]",
                    },
                ],
                payload["attachments"],
            )

    def test_images_listed_in_hook_attachments_are_read_from_their_files(self):
        with tempfile.TemporaryDirectory() as data:
            queue, turns = self.storage(data)
            first = Path(data) / "image-a.png"
            second = Path(data) / "image-b.jpg"
            first.write_bytes(b"png")
            second.write_bytes(b"jpg")
            event = self.event(
                "UserPromptSubmit",
                prompt="Compare [Image #2] with [Image #1]",
                attachments=[
                    {
                        "type": "image",
                        "media_type": "image/png",
                        "file_path": str(first),
                    },
                    {
                        "type": "image",
                        "media_type": "image/jpeg",
                        "file_path": str(second),
                    },
                ],
            )

            write_memory.process_hook(
                event, queue=queue, turns=turns, worker_starter=lambda: None
            )

            payload = self.queued_payload(data)
            self.assertEqual(event["attachments"], payload["hook"]["attachments"])
            self.assertEqual(
                [
                    {
                        "name": "image-2.jpg",
                        "media_type": "image/jpeg",
                        "content": "anBn",
                        "placeholder": "[Image #2]",
                    },
                    {
                        "name": "image-1.png",
                        "media_type": "image/png",
                        "content": "cG5n",
                        "placeholder": "[Image #1]",
                    },
                ],
                payload["attachments"],
            )

    def test_a_placeholder_without_an_image_is_queued_as_a_plain_record(self):
        with tempfile.TemporaryDirectory() as data:
            queue, turns = self.storage(data)

            write_memory.process_hook(
                self.event("UserPromptSubmit", prompt="Look at [Image #1]"),
                queue=queue,
                turns=turns,
                worker_starter=lambda: None,
            )

            payload = self.queued_payload(data)
            self.assertEqual("Look at [Image #1]", payload["prompt"])
            self.assertNotIn("attachments", payload)

    def test_a_failure_to_read_images_still_queues_the_prompt(self):
        with tempfile.TemporaryDirectory() as data:
            queue, turns = self.storage(data)

            with mock.patch.object(
                write_memory, "prompt_images", side_effect=ValueError("changed")
            ):
                write_memory.process_hook(
                    self.event("UserPromptSubmit", prompt="Look at [Image #1]"),
                    queue=queue,
                    turns=turns,
                    worker_starter=lambda: None,
                )

            payload = self.queued_payload(data)
            self.assertEqual("Look at [Image #1]", payload["prompt"])
            self.assertNotIn("attachments", payload)

    def test_stop_reuses_the_turn_id_of_the_preceding_prompt(self):
        with tempfile.TemporaryDirectory() as data:
            queue, turns = self.storage(data)

            for event_name in ("UserPromptSubmit", "Stop"):
                write_memory.process_hook(
                    self.event(event_name),
                    queue=queue,
                    turns=turns,
                    worker_starter=lambda: None,
                )

            prompt_payload, stop_payload = self.queued_payloads(data)
            self.assertEqual(
                prompt_payload["turn_id"], stop_payload["turn_id"]
            )

    def test_each_prompt_starts_a_new_turn(self):
        with tempfile.TemporaryDirectory() as data:
            queue, turns = self.storage(data)

            for _ in range(2):
                write_memory.process_hook(
                    self.event("UserPromptSubmit"),
                    queue=queue,
                    turns=turns,
                    worker_starter=lambda: None,
                )

            first, second = self.queued_payloads(data)
            self.assertNotEqual(first["turn_id"], second["turn_id"])

    def test_turns_are_tracked_per_session(self):
        with tempfile.TemporaryDirectory() as data:
            _, turns = self.storage(data)

            first = turns.start_turn(SESSION_ID)
            other = turns.start_turn(OTHER_SESSION_ID)

            self.assertNotEqual(first, other)
            self.assertEqual(first, turns.current_turn(SESSION_ID))
            self.assertEqual(other, turns.current_turn(OTHER_SESSION_ID))

    def test_stop_without_a_prompt_still_records_a_turn(self):
        with tempfile.TemporaryDirectory() as data:
            queue, turns = self.storage(data)

            write_memory.process_hook(
                self.event("Stop"),
                queue=queue,
                turns=turns,
                worker_starter=lambda: None,
            )

            uuid.UUID(self.queued_payload(data)["turn_id"])

    def test_session_end_clears_the_tracked_turn(self):
        with tempfile.TemporaryDirectory() as data:
            queue, turns = self.storage(data)
            turns.start_turn(SESSION_ID)

            write_memory.process_hook(
                self.event("SessionEnd", reason="clear"),
                queue=queue,
                turns=turns,
                worker_starter=lambda: None,
            )

            self.assertEqual(
                [], list((Path(data) / "turns").glob("*.turn"))
            )

    def test_queued_payload_is_forwarded_by_queue_drain(self):
        with tempfile.TemporaryDirectory() as data:
            queue, _ = self.storage(data)
            event = self.event("Stop")
            queue.enqueue(event)
            client = FakeClient()

            queue.drain(client)

            self.assertEqual([event], client.payloads)
            self.assertEqual([], list((Path(data) / "queue").glob("*.json")))

    def test_failed_delivery_remains_queued_for_a_later_retry(self):
        with tempfile.TemporaryDirectory() as data:
            queue, _ = self.storage(data)
            event = self.event("UserPromptSubmit", prompt="Keep me")
            queue.enqueue(event)

            write_memory.drain_queue(queue=queue, client=FailingClient())

            self.assertEqual(
                1, len(list((Path(data) / "queue").glob("*.json")))
            )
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

    def test_session_start_without_compaction_records_nothing(self):
        with tempfile.TemporaryDirectory() as data:
            queue, turns = self.storage(data)

            output = write_memory.process_hook(
                {
                    "hook_event_name": "SessionStart",
                    "source": "startup",
                    "session_id": SESSION_ID,
                },
                queue=queue,
                turns=turns,
                worker_starter=lambda: self.fail("worker should not start"),
            )

            self.assertIsNone(output)
            self.assertEqual([], list((Path(data) / "queue").glob("*.json")))

    def test_tool_payloads_are_not_recorded(self):
        with tempfile.TemporaryDirectory() as data:
            queue, turns = self.storage(data)

            output = write_memory.process_hook(
                self.event("PostToolUse", tool_response="large output"),
                queue=queue,
                turns=turns,
                worker_starter=lambda: self.fail("worker should not start"),
            )

            self.assertIsNone(output)
            self.assertEqual([], list((Path(data) / "queue").glob("*.json")))

    def test_a_session_without_a_guid_is_reported_not_recorded(self):
        with tempfile.TemporaryDirectory() as data:
            queue, turns = self.storage(data)

            with self.assertRaises(write_memory.MemoryHookError):
                write_memory.process_hook(
                    {
                        "hook_event_name": "UserPromptSubmit",
                        "session_id": "not-a-guid",
                    },
                    queue=queue,
                    turns=turns,
                    worker_starter=lambda: None,
                )

            self.assertEqual([], list((Path(data) / "queue").glob("*.json")))

    def test_lone_surrogates_and_nul_are_cleaned_before_a_record_is_queued(self):
        with tempfile.TemporaryDirectory() as data:
            queue, turns = self.storage(data)

            write_memory.process_hook(
                self.event("UserPromptSubmit", prompt="caf\udc90 la\x00tte"),
                queue=queue,
                turns=turns,
                worker_starter=lambda: None,
            )

            self.assertEqual(
                "caf� latte", self.queued_payload(data)["prompt"]
            )

    def test_a_queued_lone_surrogate_and_nul_are_cleaned_before_delivery(self):
        with tempfile.TemporaryDirectory() as data:
            queue, _ = self.storage(data)
            self.queue_raw(
                data,
                '{"hook_event_name": "Stop", '
                '"last_assistant_message": "caf\\udc90\\u0000"}',
            )
            client = FakeClient()

            queue.drain(client)

            self.assertEqual(
                "caf�", client.payloads[0]["last_assistant_message"]
            )
            self.assertEqual([], list((Path(data) / "queue").glob("*.json")))

    def test_a_rejected_record_does_not_block_the_rest_of_the_queue(self):
        with tempfile.TemporaryDirectory() as data:
            queue, _ = self.storage(data)
            kept = self.event("UserPromptSubmit", prompt="Keep me")
            queue.enqueue(self.event("UserPromptSubmit", prompt="Reject me"))
            queue.enqueue(kept)
            client = RejectingClient("Reject me")

            queue.drain(client)

            self.assertEqual([kept], client.payloads)
            self.assertEqual([], list((Path(data) / "queue").glob("*.json")))
            self.assertEqual(
                1, len(list((Path(data) / "queue").glob("*.rejected")))
            )
            self.assertIn("HTTP 400", queue.last_failure())

    def test_an_unreadable_record_does_not_block_the_rest_of_the_queue(self):
        with tempfile.TemporaryDirectory() as data:
            queue, _ = self.storage(data)
            self.queue_raw(data, "not json at all")
            kept = self.event("Stop")
            queue.enqueue(kept)
            client = FakeClient()

            queue.drain(client)

            self.assertEqual([kept], client.payloads)
            self.assertEqual([], list((Path(data) / "queue").glob("*.json")))
            self.assertIn("not valid JSON", queue.last_failure())

    @staticmethod
    def queue_raw(data, content):
        (Path(data) / "queue" / "00000000000000000001-raw.json").write_text(
            content, encoding="utf-8"
        )

    @staticmethod
    def storage(data):
        return (
            write_memory.MemoryHookQueue(Path(data) / "queue"),
            write_memory.TurnRegistry(Path(data) / "turns"),
        )

    @classmethod
    def queued_payload(cls, data):
        return cls.queued_payloads(data)[0]

    @staticmethod
    def queued_payloads(data):
        return [
            write_memory.json.loads(path.read_text(encoding="utf-8"))
            for path in sorted((Path(data) / "queue").glob("*.json"))
        ]

    @staticmethod
    def event(event_name, **values):
        return {
            "hook_event_name": event_name,
            "session_id": SESSION_ID,
            "cwd": "/home/nikola/Documents/github/Knowledge-base-system",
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


class LoginFailureTests(unittest.TestCase):
    def test_unauthorized_records_stay_queued_instead_of_being_set_aside(self):
        for status in (401, 403):
            with self.subTest(status=status):
                error = urllib.error.HTTPError(
                    "http://localhost:5231/api", status, "denied", {}, io.BytesIO(b"")
                )
                client = write_memory.MemoryApiClient("http://localhost:5231/api")

                with mock.patch.object(
                    write_memory.urllib.request, "urlopen", side_effect=error
                ):
                    with self.assertRaises(write_memory.MemoryHookError) as raised:
                        client.record({})

                self.assertNotIsInstance(raised.exception, write_memory.MemoryHookRejected)


if __name__ == "__main__":
    unittest.main()
