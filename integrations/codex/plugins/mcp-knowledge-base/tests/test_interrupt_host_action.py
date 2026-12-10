from __future__ import annotations

import importlib.util
import json
import unittest
from pathlib import Path


SCRIPT = Path(__file__).parents[1] / "hooks" / "interrupt_host_action.py"
SPEC = importlib.util.spec_from_file_location("interrupt_host_action", SCRIPT)
interrupt_host_action = importlib.util.module_from_spec(SPEC)
SPEC.loader.exec_module(interrupt_host_action)
FALLBACK_REASON = interrupt_host_action.FALLBACK_REASON
process_hook = interrupt_host_action.process_hook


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


if __name__ == "__main__":
    unittest.main()
