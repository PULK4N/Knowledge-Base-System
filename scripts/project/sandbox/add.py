#!/usr/bin/env python3
"""Add a sandbox to a project: an agent account that runs in a container on a repository.

Calls the Knowledge Base MCP tool project_sandbox_add. The repository path is
the one the Knowledge Base knows, one of the project's repository paths. Never
give a sandbox an agent that holds sandbox.write or projects.write. Needs a key
with sandbox.write.

Example:
    python scripts/project/sandbox/add.py <projectId> <agentId> /home/me/github/repo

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


def parse_args(argv: list[str] | None = None) -> argparse.Namespace:
    parser = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    parser.add_argument("project_id", type=kb_mcp.uuid_argument, help="ID of the project")
    parser.add_argument("agent_id", type=kb_mcp.uuid_argument, help="ID of the agent account the sandbox runs as")
    parser.add_argument("repository_path", help="the repository path the sandbox works on")
    parser.add_argument("--cli", default="Codex", choices=["Codex"], help="agent CLI in the container (default Codex)")
    return parser.parse_args(argv)


def add(args: argparse.Namespace) -> object:
    return kb_mcp.call_tool("project_sandbox_add", {
        "projectId": args.project_id, "agentId": args.agent_id,
        "repositoryPath": args.repository_path.strip(), "agentCli": args.cli,
    })


if __name__ == "__main__":
    arguments = parse_args()
    kb_mcp.run(lambda: add(arguments))
