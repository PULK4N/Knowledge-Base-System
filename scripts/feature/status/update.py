#!/usr/bin/env python3
"""Replace a feature's free-form progress text.

Calls the Knowledge Base MCP tool feature_status_update. --composite-branch also sets the branch for
checking all functionality together; without it the branch is kept.

Example:
    python scripts/feature/status/update.py <featureId> "Plan 2 in progress"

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
    parser.add_argument("status", help="new progress text")
    parser.add_argument("--composite-branch", help="also set the composite branch; an empty value clears it")
    return parser.parse_args(argv)


def update(args: argparse.Namespace) -> object:
    return kb_mcp.call_tool("feature_status_update", {
        "featureId": args.feature_id, "status": args.status, "compositeBranchName": args.composite_branch,
    })


if __name__ == "__main__":
    arguments = parse_args()
    kb_mcp.run(lambda: update(arguments))
