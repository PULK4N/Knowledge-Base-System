#!/usr/bin/env python3
"""Change a sandbox's agent, repository path or agent CLI; keep what is not given.

Calls the Knowledge Base MCP tool project_sandbox_update, which replaces the
whole sandbox, so the fields not given are read from the project's sandbox
setup first. The runner recreates the sandbox's container. Needs a key with
sandbox.write.

Examples:
    python scripts/project/sandbox/update.py <projectId> <sandboxId> --agent <agentId>
    python scripts/project/sandbox/update.py <projectId> <sandboxId> --repository /home/me/github/repo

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


def parse_args(argv: list[str] | None = None) -> argparse.Namespace:
    parser = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    parser.add_argument("project_id", type=kb_mcp.uuid_argument, help="ID of the project")
    parser.add_argument("sandbox_id", type=kb_mcp.uuid_argument, help="ID of the sandbox")
    parser.add_argument("--agent", type=kb_mcp.uuid_argument, help="ID of the agent account the sandbox runs as")
    parser.add_argument("--repository", help="the repository path the sandbox works on")
    parser.add_argument("--cli", choices=["Codex"], help="agent CLI in the container")
    return parser.parse_args(argv)


def current_sandbox(configuration: dict, sandbox_id: str) -> dict:
    for candidate in configuration.get("sandboxes") or []:
        if str(candidate.get("id")) == sandbox_id:
            return candidate
    raise kb_mcp.KbMcpError(f"The project has no sandbox {sandbox_id}.")


def update(args: argparse.Namespace) -> object:
    if args.agent is None and args.repository is None and args.cli is None:
        raise kb_mcp.KbMcpError("Nothing to change: pass --agent, --repository or --cli.")
    current = current_sandbox(sandbox(args.project_id), args.sandbox_id)
    return kb_mcp.call_tool("project_sandbox_update", {
        "projectId": args.project_id,
        "sandboxId": args.sandbox_id,
        "agentId": args.agent or str(current["agentId"]),
        "repositoryPath": (args.repository or current["repositoryPath"]).strip(),
        "agentCli": args.cli or str(current["agentCli"]),
    })


if __name__ == "__main__":
    arguments = parse_args()
    kb_mcp.run(lambda: update(arguments))
