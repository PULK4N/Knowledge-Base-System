"""Reads the JSON file that describes a schedule for schedule/create.py and schedule/update.py."""

from __future__ import annotations

import json
from pathlib import Path

import kb_mcp

FILE_FORMAT = """The file is JSON:

    {
      "name": "Nightly check",
      "projectId": "<projectId>",
      "cron": "0 7 * * 1-5",
      "timeZone": "Europe/Belgrade",
      "steps": [
        {"scripts": [{"repositoryPath": "/home/me/repo", "scriptFile": "build.sh"}]},
        {"agents": [{"sandboxId": "<sandboxId>", "agentId": "<agentId>",
                     "prompt": "Review the build.", "includeEarlierResults": true}]}
      ]
    }

Give either "cron" (minute, hour, day of month, month, day of week) or "runAt", an
ISO 8601 time with an offset, for a single run. Steps run one after another; the
agents and scripts of one step run at the same time. Scripts run on the host, outside
any sandbox, in one of the project's repository folders.

A script has "script" or "scriptFile", and optionally "shell" (bash or pwsh, default
bash) and "timeoutMinutes" (default 60). An agent has "prompt" or "promptFile", and
optionally "includeEarlierResults" (default false). Text files are found relative to
the JSON file. project/sandbox/get.py lists a project's folders and its sandboxes with their agents."""

FIELDS = {"name", "projectId", "cron", "timeZone", "runAt", "steps"}
# What schedule/get.py adds, so its output can be edited and sent back.
READ_ONLY_FIELDS = {"id", "revision", "status", "upcoming", "updatedAt", "lastRun", "lastTaskId"}
STEP_FIELDS = {"agents", "scripts"}
AGENT_FIELDS = {"sandboxId", "agentId", "prompt", "promptFile", "includeEarlierResults"}
SCRIPT_FIELDS = {"repositoryPath", "shell", "script", "scriptFile", "timeoutMinutes"}


def read_schedule(path: Path) -> dict[str, object]:
    """The schedule as the tools take it. A misspelled field is refused instead of ignored."""
    try:
        source = json.loads(kb_mcp.read_text(path))
    except json.JSONDecodeError as error:
        raise kb_mcp.KbMcpError(f"{path} is not valid JSON: {error}") from None
    _check(source, FIELDS | READ_ONLY_FIELDS, "The schedule")
    return {
        "name": source.get("name"),
        "projectId": source.get("projectId"),
        "cron": source.get("cron") or None,
        "timeZone": source.get("timeZone"),
        "runAt": source.get("runAt"),
        "steps": [_step(step, number, path.parent) for number, step in enumerate(_list(source, "steps"), 1)],
    }


def _step(step: object, number: int, folder: Path) -> dict[str, object]:
    _check(step, STEP_FIELDS, f"Step {number}")
    agents, scripts = _list(step, "agents"), _list(step, "scripts")
    for agent in agents:
        _check(agent, AGENT_FIELDS, f"An agent of step {number}")
    for script in scripts:
        _check(script, SCRIPT_FIELDS, f"A script of step {number}")
    return {
        "agents": [{
            "sandboxId": agent.get("sandboxId"),
            "agentId": agent.get("agentId"),
            "prompt": _text(agent, "prompt", number, folder),
            "includeEarlierResults": agent.get("includeEarlierResults", False),
        } for agent in agents],
        "scripts": [{
            "repositoryPath": script.get("repositoryPath"),
            "shell": script.get("shell", "bash"),
            "script": _text(script, "script", number, folder),
            "timeoutMinutes": script.get("timeoutMinutes", 60),
        } for script in scripts],
    }


def _list(source: dict, field: str) -> list:
    value = source.get(field) or []
    if not isinstance(value, list):
        raise kb_mcp.KbMcpError(f'"{field}" must be a list.')
    return value


def _check(value: object, fields: set[str], name: str) -> None:
    if not isinstance(value, dict):
        raise kb_mcp.KbMcpError(f"{name} must be a JSON object.")
    unknown = sorted(set(value) - fields)
    if unknown:
        raise kb_mcp.KbMcpError(f"{name} has unknown fields: {', '.join(unknown)}.")


def _text(source: dict, field: str, number: int, folder: Path) -> object:
    file_field = field + "File"
    if (field in source) == (file_field in source):
        raise kb_mcp.KbMcpError(f'Give either "{field}" or "{file_field}" in step {number}.')
    return source[field] if field in source else kb_mcp.read_text(folder / str(source[file_field]))
