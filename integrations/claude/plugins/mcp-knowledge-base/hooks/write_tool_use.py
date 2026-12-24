#!/usr/bin/env python3
"""Queue Claude tool inputs and outputs for memory recording."""

from __future__ import annotations

import json
import os
import re
import subprocess
import sys
from pathlib import Path
from typing import Any, Callable

from load_policies import kb_repository_path
from script_results import after_script
from write_memory import (
    MemoryHookError,
    MemoryHookQueue,
    TurnRegistry,
    _backlog_warning,
    _detached_process_options,
    _queue_directory,
    _required_guid,
    _tool_use_hook_url as _shared_tool_use_hook_url,
    _turn_directory,
    drain_queue,
    read_event,
)


KNOWLEDGE_BASE_TOOL = re.compile(
    r"^mcp__.*mcp[-_]knowledge[-_]base__(?P<name>[a-z_]+)$"
)
"""Matches tools of the knowledge base MCP server and captures the tool name."""


HOST_ACTION_TOOL = "host_action_request"
"""Runs a host action; the KB needs the repository path the session works in."""


HOST_ACTION_READ_TOOLS = ("host_action_list", "host_action_get")
"""Read the host actions of the session's project; they get the repository path but no session."""


READ_TOOL_SUFFIXES = (
    "_get",
    "_get_by_name",
    "_list",
    "_search",
    "_search_by_time",
)
"""Knowledge base tools with these endings only read, so they get no session."""


def process_hook(
    event: dict[str, Any],
    *,
    queue: MemoryHookQueue | None = None,
    turns: TurnRegistry | None = None,
    worker_starter: Callable[[], None] | None = None,
) -> dict[str, Any] | None:
    event_name = str(event.get("hook_event_name", ""))
    if event_name == "PreToolUse":
        if _tool_name(str(event.get("tool_name", ""))) in HOST_ACTION_READ_TOOLS:
            return _inject_repository_path(event)
        return _inject_mutation_session(event)
    if event_name != "PostToolUse":
        return None

    session_id = _required_guid(event, "session_id")
    tool_queue = queue or MemoryHookQueue(_queue_directory())
    turn_registry = turns or TurnRegistry(_turn_directory())
    turn_id = turn_registry.current_turn(session_id)

    previous_failure = tool_queue.last_failure()
    tool_queue.enqueue({**event, "turn_id": turn_id})
    (worker_starter or _start_worker)()
    return _backlog_warning(previous_failure)


def _inject_skill_session(event: dict[str, Any]) -> dict[str, Any] | None:
    return _inject_mutation_session(event)


def _inject_mutation_session(event: dict[str, Any]) -> dict[str, Any] | None:
    """Adds the Claude session to a knowledge base change so the API can link it to memory.

    ``permissionDecision`` is left out on purpose: Claude Code applies
    ``updatedInput`` on its own, so the user's normal permission rules still
    decide whether the change may run.
    """
    if not _is_knowledge_base_mutation(str(event.get("tool_name", ""))):
        return None

    session_id = _required_guid(event, "session_id")
    tool_input = event.get("tool_input")
    if not isinstance(tool_input, dict):
        raise MemoryHookError("Claude PreToolUse input did not include tool_input.")

    updated_input = {**tool_input, "sessionId": session_id}
    if _tool_name(str(event.get("tool_name", ""))) == HOST_ACTION_TOOL:
        updated_input["repositoryPath"] = kb_repository_path(str(event.get("cwd", "")))

    return {
        "hookSpecificOutput": {
            "hookEventName": "PreToolUse",
            "updatedInput": updated_input,
        }
    }


def _inject_repository_path(event: dict[str, Any]) -> dict[str, Any]:
    """Adds the repository path the KB knows this session's folder by."""
    tool_input = event.get("tool_input")
    if not isinstance(tool_input, dict):
        raise MemoryHookError("Claude PreToolUse input did not include tool_input.")

    return {
        "hookSpecificOutput": {
            "hookEventName": "PreToolUse",
            "updatedInput": {
                **tool_input,
                "repositoryPath": kb_repository_path(str(event.get("cwd", ""))),
            },
        }
    }


def _tool_name(tool_name: str) -> str | None:
    match = KNOWLEDGE_BASE_TOOL.match(tool_name)
    return None if match is None else match.group("name")


def _is_knowledge_base_mutation(tool_name: str) -> bool:
    """Every knowledge base tool can change data unless its name marks it as a read."""
    match = KNOWLEDGE_BASE_TOOL.match(tool_name)
    return match is not None and not match.group("name").endswith(READ_TOOL_SUFFIXES)


def _start_worker() -> None:
    subprocess.Popen(
        [sys.executable, str(Path(__file__).resolve()), "--drain"],
        cwd=str(Path(__file__).resolve().parent),
        stdin=subprocess.DEVNULL,
        stdout=subprocess.DEVNULL,
        stderr=subprocess.DEVNULL,
        close_fds=True,
        **_detached_process_options(),
    )


def _tool_use_hook_url() -> str:
    return _shared_tool_use_hook_url()


def main() -> int:
    if len(sys.argv) == 2 and sys.argv[1] == "--drain":
        drain_queue()
        return 0

    try:
        event = {}
        event = read_event(sys.stdin.buffer)
        if not isinstance(event, dict):
            raise MemoryHookError("Claude hook input was not a JSON object.")
        output = process_hook(event)
    except (MemoryHookError, OSError, json.JSONDecodeError) as error:
        output = {
            "systemMessage": (
                "MCP Knowledge Base could not queue this tool-use hook. Normal "
                f"work can continue, but this record may be missing: {error}"
            )
        }

    if isinstance(event, dict):
        output = after_script(event, output)
    if output is not None:
        print(json.dumps(output))
    return 0


if __name__ == "__main__":
    raise SystemExit(main())
