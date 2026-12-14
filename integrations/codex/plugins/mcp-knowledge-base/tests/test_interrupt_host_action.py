from __future__ import annotations

import importlib.util
import json
import sys
import unittest
from pathlib import Path


SCRIPT = Path(__file__).parents[1] / "hooks" / "interrupt_host_action.py"
sys.path.insert(0, str(SCRIPT.parent))
SPEC = importlib.util.spec_from_file_location("interrupt_host_action", SCRIPT)
interrupt_host_action = importlib.util.module_from_spec(SPEC)
SPEC.loader.exec_module(interrupt_host_action)
FALLBACK_REASON = interrupt_host_action.FALLBACK_REASON
MemoryHookError = interrupt_host_action.MemoryHookError


def process_hook(event, record=lambda event: None):
    return interrupt_host_action.process_hook(event, record)


def text_result(value: object) -> list[dict[str, str]]:
    return [{"type": "text", "text": json.dumps(value)}]


STOP = {"continue": False, "stopReason": "build queued"}


class InterruptHostActionTests(unittest.TestCase):
    def test_stops_the_turn_only_when_the_result_says_interrupt(self):
        cases = [
            ({"content": text_result({"accepted": True, "message": "build queued", "interrupt": True})}, STOP),
            (text_result({"accepted": True, "message": "build queued", "interrupt": True}), STOP),
            ({"structuredContent": {"message": "build queued", "interrupt": True}, "content": []}, STOP),
            ({"content": text_result({"accepted": True, "message": "build queued", "interrupt": False})}, None),
            ({"content": text_result({"accepted": True, "message": "build queued"})}, None),
            ({"content": text_result({"message": "build queued", "interrupt": "true"})}, None),
            ({"content": [{"type": "text", "text": "not json"}]}, None),
            ("Host action failed", None),
            (None, None),
        ]
        for response, expected in cases:
            with self.subTest(response=response):
                self.assertEqual(expected, process_hook({"tool_response": response}))

    def test_an_empty_message_gets_the_fixed_reason(self):
        output = process_hook({"tool_response": text_result({"message": " ", "interrupt": True})})

        self.assertEqual({"continue": False, "stopReason": FALLBACK_REASON}, output)

    def test_records_the_call_before_it_answers(self):
        steps = []
        event = {"tool_response": text_result({"message": "build queued", "interrupt": True})}

        def record(recorded):
            steps.append(recorded)

        output = interrupt_host_action.process_hook(event, record)

        self.assertEqual([event], steps)
        self.assertEqual(STOP, output)

    def test_a_failed_record_is_reported_and_still_stops_the_turn(self):
        def fail(event):
            raise MemoryHookError("no session_id")

        cases = [
            (True, {"continue": False, "stopReason": "build queued"}),
            (False, {}),
        ]
        for interrupt, expected in cases:
            with self.subTest(interrupt=interrupt):
                output = interrupt_host_action.process_hook(
                    {"tool_response": text_result({"message": "build queued", "interrupt": interrupt})}, fail)

                self.assertLessEqual(expected.items(), output.items())
                self.assertIn("no session_id", output["systemMessage"])


if __name__ == "__main__":
    unittest.main()
