#!/usr/bin/env python3
"""Create a feature in a project, with its overview read from a UTF-8 file.

Calls the Knowledge Base MCP tool feature_add. The overview file is sent unchanged.
--status is the free-form progress text; --composite-branch is the branch where
all functionality is merged for checking together.

Example:
    python scripts/feature/add.py <projectId> "Scripts through MCP" overview.md --status "Planning"

Prints the tool result (with the new featureId) as JSON.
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
    parser.add_argument("name", help="name of the feature")
    parser.add_argument("markdown_file", type=Path, help="UTF-8 file with the overview summary")
    parser.add_argument("--status", required=True, help="free-form progress text")
    parser.add_argument("--composite-branch", help="branch for checking all functionality together")
    return parser.parse_args(argv)


def add(args: argparse.Namespace) -> object:
    return kb_mcp.call_tool("feature_add", {
        "projectId": args.project_id, "name": args.name, "summary": kb_mcp.read_text(args.markdown_file),
        "status": args.status, "compositeBranchName": args.composite_branch,
    })


if __name__ == "__main__":
    arguments = parse_args()
    kb_mcp.run(lambda: add(arguments))
