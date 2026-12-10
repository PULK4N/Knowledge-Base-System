#!/usr/bin/env python3
"""Stop the agent's turn after host_action_request when the Knowledge Base asks for it.

The KB decides: it returns ``interrupt: true`` only for an accepted request of an action
with Interrupt on, from an agent without ``message.prevent-interrupt``. This hook only
reads that field from the tool result and answers ``continue: false`` with the tool's
``message`` as the stop reason. Anything it cannot read lets the turn go on.
"""

from __future__ import annotations

import json
import sys
from typing import Any

FALLBACK_REASON = "Stopped: waiting for host action result"


def process_hook(event: dict[str, Any]) -> dict[str, Any] | None:
    result = _tool_result(event.get("tool_response"))
    if result is None or result.get("interrupt") is not True:
        return None

    message = result.get("message")
    reason = message.strip() if isinstance(message, str) and message.strip() else FALLBACK_REASON
    return {"continue": False, "stopReason": reason}


def _tool_result(response: Any) -> dict[str, Any] | None:
    """The tool's JSON object, from structured content or from a text block."""
    if isinstance(response, dict):
        structured = response.get("structuredContent")
        if isinstance(structured, dict):
            return structured
        response = response.get("content")
    if isinstance(response, str):
        return _parse_object(response)
    if not isinstance(response, list):
        return None

    for block in response:
        if isinstance(block, dict) and block.get("type") == "text":
            parsed = _parse_object(block.get("text"))
            if parsed is not None:
                return parsed
    return None


def _parse_object(text: Any) -> dict[str, Any] | None:
    if not isinstance(text, str):
        return None
    try:
        parsed = json.loads(text)
    except json.JSONDecodeError:
        return None
    return parsed if isinstance(parsed, dict) else None


def main() -> int:
    try:
        event = json.loads(sys.stdin.buffer.read().decode("utf-8"))
    except (UnicodeDecodeError, json.JSONDecodeError):
        return 0
    output = process_hook(event) if isinstance(event, dict) else None
    if output is not None:
        sys.stdout.write(json.dumps(output))
    return 0


if __name__ == "__main__":
    sys.exit(main())
