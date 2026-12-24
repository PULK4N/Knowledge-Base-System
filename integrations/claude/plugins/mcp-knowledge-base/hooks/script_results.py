"""Apply post-call behavior to the script command already queued by the memory hook."""
from __future__ import annotations

import json
import re
from typing import Any

import load_policies


def after_script(event: dict[str, Any], recorded: dict | None) -> dict | None:
    if event.get("hook_event_name") != "PostToolUse":
        return recorded
    arguments = event.get("tool_input")
    if not isinstance(arguments, dict):
        return recorded
    command = arguments.get("command") or arguments.get("cmd")
    if isinstance(command, list):
        command = " ".join(map(str, command))
    if not isinstance(command, str):
        return recorded
    command = command.replace("\\", "/")
    match = re.search(
        r"""(?:^|[/\s"'])(project/create|policy/project/repository/add|host/action/request|task/agent_(?:spawn|send))\.py(?=$|[\s"'])""",
        command,
    )
    if not match:
        return recorded
    result = script_result(event.get("tool_response"))
    if result is None:
        return recorded
    if match[1] in ("project/create", "policy/project/repository/add"):
        if result.get("status") != "OK":
            return recorded
        try:
            output = load_policies.process_hook(event)
        except (load_policies.PolicyBootstrapError, OSError, json.JSONDecodeError) as error:
            output = load_policies._failure_output(str(error))
    elif result.get("interrupt") is True:
        output = {"continue": False, "stopReason": result.get("message") or "Waiting for the result."}
    else:
        return recorded
    return {**(recorded or {}), **output} if output else recorded


def script_result(response: Any) -> dict | None:
    """Only act on a successful script's final JSON output line."""
    if isinstance(response, dict):
        if response.get("exit_code", 0) or response.get("interrupted"):
            return None
        response = response.get("stdout") or response.get("output")
    if not isinstance(response, str) or not response.strip():
        return None
    try:
        value = json.loads(response.strip().splitlines()[-1])
    except json.JSONDecodeError:
        return None
    return value if isinstance(value, dict) else None
