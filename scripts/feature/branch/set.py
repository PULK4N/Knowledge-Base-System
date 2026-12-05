#!/usr/bin/env python3
"""Set or replace a feature's source-control branch.

Calls the Knowledge Base MCP tool feature_branch_set. Plans without a previous plan check out
their base branch from it.

Example:
    python scripts/feature/branch/set.py <featureId> feature/scripts-through-mcp --description "Feature branch"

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
    parser.add_argument("feature_id", type=kb_mcp.uuid_argument, help="ID of the feature")
    parser.add_argument("branch_name", help="name of the branch")
    parser.add_argument("--description", default="", help="what the branch is for")
    return parser.parse_args(argv)


def set_branch(args: argparse.Namespace) -> object:
    return kb_mcp.call_tool("feature_branch_set", {
        "featureId": args.feature_id, "branchName": args.branch_name, "description": args.description,
    })


if __name__ == "__main__":
    arguments = parse_args()
    kb_mcp.run(lambda: set_branch(arguments))
