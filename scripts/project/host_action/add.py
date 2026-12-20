#!/usr/bin/env python3
"""Add a host action to a project, with its Lua script and schema read from files.

Calls the Knowledge Base MCP tool project_host_action_add. The Lua script must
define build(args, ctx) and return { shell = "bash" or "pwsh", script = "..." };
the sandbox runner runs that script in the repository folder on the host.
--permission takes the project permission's key, such as build.run, or its ID.
Template files may use {actionName}, {actionId} and {outputDir}; the result
message also {status}, {exitCode} and {files}. Needs a key with sandbox.write.

Example:
    python scripts/project/host_action/add.py <projectId> build --lua build.lua \
        --permission build.run --description "Builds the API." --weight Heavy --timeout-minutes 15 \
        --interrupt on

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
    parser.add_argument("name", help="the action's name, which agents pass to host_action_request")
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
    arguments = parser.parse_args(argv)
    if arguments.lua is None or arguments.permission is None:
        parser.error("--lua and --permission are required")
    return arguments


def add(args: argparse.Namespace) -> object:
    return kb_mcp.call_tool("project_host_action_add", {
        "projectId": args.project_id,
        "name": args.name.strip(),
        "description": args.description or "",
        "luaScript": kb_mcp.read_text(args.lua),
        "permissionId": permission_id(sandbox(args.project_id), args.permission),
        "argsSchema": kb_mcp.read_text(args.schema) if args.schema else "",
        "weight": args.weight or "None",
        "timeoutMinutes": args.timeout_minutes or 0,
        "timeoutSeconds": args.timeout_seconds or 0,
        "autoCompact": args.auto_compact == "on",
        "interrupt": args.interrupt == "on",
        "toolResponse": kb_mcp.read_text(args.tool_response) if args.tool_response else "",
        "resultMessage": kb_mcp.read_text(args.result_message) if args.result_message else "",
    })


if __name__ == "__main__":
    arguments = parse_args()
    kb_mcp.run(lambda: add(arguments))
