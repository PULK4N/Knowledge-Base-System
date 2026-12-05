#!/usr/bin/env python3
"""Set, replace or clear the branch where all of a feature's functionality is checked together.

Calls the Knowledge Base MCP tool feature_composite_branch_set.

Examples:
    python scripts/feature/composite_branch/set.py <featureId> composite/scripts
    python scripts/feature/composite_branch/set.py <featureId> --clear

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
    target = parser.add_mutually_exclusive_group(required=True)
    target.add_argument("branch_name", nargs="?", help="name of the composite branch")
    target.add_argument("--clear", action="store_true", help="remove the composite branch")
    return parser.parse_args(argv)


def set_branch(args: argparse.Namespace) -> object:
    return kb_mcp.call_tool("feature_composite_branch_set", {
        "featureId": args.feature_id, "branchName": "" if args.clear else args.branch_name,
    })


if __name__ == "__main__":
    arguments = parse_args()
    kb_mcp.run(lambda: set_branch(arguments))
