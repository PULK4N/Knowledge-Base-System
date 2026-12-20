#!/usr/bin/env python3
"""Change a project's host action; keep every field that is not given.

Calls the Knowledge Base MCP tool project_host_action_update, which replaces
the whole action, so the fields not given are read from the project's sandbox
setup first. The action is given by name or ID. --name renames it.
--permission takes the project permission's key, such as build.run, or its ID.
Needs a key with sandbox.write.

Examples:
    python scripts/project/host_action/update.py <projectId> build --lua build.lua
    python scripts/project/host_action/update.py <projectId> build --timeout-minutes 20 --auto-compact off
    python scripts/project/host_action/update.py <projectId> build --interrupt on

Prints the tool result as JSON.
The shared MCP client prints HTTP response status and body to stderr with the
API key redacted. On failure exits 1.
"""

from __future__ import annotations

import argparse
import sys
from pathlib import Path

sys.path.insert(0, str(next(p for p in Path(__file__).resolve().parents if (p / "kb_mcp.py").is_file())))
import kb_mcp  # noqa: E402


def sandbox(project_id: str) -> dict:
    return kb_mcp.rest_get(f"/api/projects/{project_id}/sandboxes")


def permission_id(configuration: dict, value: str) -> str:
    """The ID of a project permission given by ID or by key, such as build.run."""
    for permission in configuration.get("permissions") or []:
        if value in (str(permission.get("id")), permission.get("key")):
            return str(permission["id"])
    raise kb_mcp.KbMcpError(f"The project has no permission '{value}'.")


def parse_args(argv: list[str] | None = None) -> argparse.Namespace:
    parser = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    parser.add_argument("project_id", type=kb_mcp.uuid_argument, help="ID of the project")
    parser.add_argument("action", help="the action's name or ID")
    parser.add_argument("--name", help="new name")
    parser.add_argument("--description", help="what the action does; the first line is its short description in host_action_list")
    parser.add_argument("--lua", type=Path, help="UTF-8 file with the Lua script defining build(args, ctx)")
    parser.add_argument("--permission", help="project permission an agent needs, by key (build.run) or ID")
    parser.add_argument("--schema", type=Path, help="UTF-8 file with the JSON Schema of the arguments")
    parser.add_argument("--weight", choices=["None", "Heavy"], help="Heavy: one at a time on the host")
    parser.add_argument("--timeout-minutes", type=int, help="minutes of the timeout")
    parser.add_argument("--timeout-seconds", type=int, help="seconds added to the timeout")
    parser.add_argument("--auto-compact", choices=["on", "off"], help="compact the thread while the action runs")
    parser.add_argument("--interrupt", choices=["on", "off"],
                        help="stop the agent's turn as soon as it requests the action")
    parser.add_argument("--tool-response", type=Path, help="UTF-8 file with the reply template")
    parser.add_argument("--result-message", type=Path, help="UTF-8 file with the result message template")
    return parser.parse_args(argv)


def current_action(configuration: dict, action: str) -> dict:
    for candidate in configuration.get("actions") or []:
        if action in (str(candidate.get("id")), candidate.get("name")):
            return candidate
    raise kb_mcp.KbMcpError(f"The project has no host action '{action}'.")


def update(args: argparse.Namespace) -> object:
    configuration = sandbox(args.project_id)
    current = current_action(configuration, args.action)

    def keep(value: object, field: str) -> object:
        return current[field] if value is None else value

    return kb_mcp.call_tool("project_host_action_update", {
        "projectId": args.project_id,
        "actionId": str(current["id"]),
        "name": (args.name or current["name"]).strip(),
        "description": keep(args.description, "description"),
        "luaScript": kb_mcp.read_text(args.lua) if args.lua else current["luaScript"],
        "permissionId": permission_id(configuration, args.permission) if args.permission else str(current["permissionId"]),
        "argsSchema": kb_mcp.read_text(args.schema) if args.schema else current["argsSchema"],
        "weight": keep(args.weight, "weight"),
        "timeoutMinutes": keep(args.timeout_minutes, "timeoutMinutes"),
        "timeoutSeconds": keep(args.timeout_seconds, "timeoutSeconds"),
        "autoCompact": current["autoCompact"] if args.auto_compact is None else args.auto_compact == "on",
        "interrupt": current["interrupt"] if args.interrupt is None else args.interrupt == "on",
        "toolResponse": kb_mcp.read_text(args.tool_response) if args.tool_response else current["toolResponse"],
        "resultMessage": kb_mcp.read_text(args.result_message) if args.result_message else current["resultMessage"],
    })


if __name__ == "__main__":
    arguments = parse_args()
    kb_mcp.run(lambda: update(arguments))
