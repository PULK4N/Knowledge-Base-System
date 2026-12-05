#!/usr/bin/env python3
"""Create a project and map its repository folders to it.

Calls the Knowledge Base MCP tool project_create. Repository paths must be
absolute; repeat --repository for several.

Example:
    python scripts/project/create.py KnowledgeBaseSystem --description "Knowledge Base System project." \\
        --repository /home/me/github/Knowledge-base-system

Prints the tool result (with the new projectId) as JSON.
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
    parser.add_argument("project_name", help="name of the project")
    parser.add_argument("--description", required=True, help="short description of the project")
    parser.add_argument("--repository", dest="repositories", action="append", default=[], help="absolute repository path; repeat for more")
    return parser.parse_args(argv)


def create(args: argparse.Namespace) -> object:
    return kb_mcp.call_tool("project_create", {
        "projectName": args.project_name, "projectDescription": args.description,
        "repositoryPaths": args.repositories,
    })


if __name__ == "__main__":
    arguments = parse_args()
    kb_mcp.run(lambda: create(arguments))
