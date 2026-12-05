#!/usr/bin/env python3
"""Set the plan done before this plan, or none.

Calls the Knowledge Base MCP tool feature_plan_previous_set. Without a previous plan, base branches
without their own sources come from the feature branch.

Examples:
    python scripts/feature/plan/previous/set.py <featureId> <planId> <previousPlanId>
    python scripts/feature/plan/previous/set.py <featureId> <planId>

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
    parser.add_argument("plan_id", type=kb_mcp.uuid_argument, help="ID of the plan")
    parser.add_argument("previous_plan_id", type=kb_mcp.uuid_argument, nargs="?", help="the plan done before; omit for none")
    return parser.parse_args(argv)


def set_previous(args: argparse.Namespace) -> object:
    return kb_mcp.call_tool("feature_plan_previous_set", {
        "featureId": args.feature_id, "planId": args.plan_id, "previousPlanId": args.previous_plan_id,
    })


if __name__ == "__main__":
    arguments = parse_args()
    kb_mcp.run(lambda: set_previous(arguments))
