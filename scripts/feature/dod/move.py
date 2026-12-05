#!/usr/bin/env python3
"""Move definitions of done from one plan to another plan of the same feature that is not completed.

Calls the Knowledge Base MCP tool feature_dod_move. The requirements they link and the
scripts that link them move too; moved items keep their IDs and get new numbers.

Example:
    python scripts/feature/dod/move.py <featureId> <planId> <targetPlanId> <dodId> <dodId>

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
    parser.add_argument("plan_id", type=kb_mcp.uuid_argument, help="plan the definitions of done are on now")
    parser.add_argument("target_plan_id", type=kb_mcp.uuid_argument, help="plan to move them to")
    parser.add_argument("dod_ids", nargs="+", type=kb_mcp.uuid_argument, metavar="DOD_ID", help="ID of a definition of done")
    return parser.parse_args(argv)


def move(args: argparse.Namespace) -> object:
    return kb_mcp.call_tool("feature_dod_move", {
        "featureId": args.feature_id, "planId": args.plan_id, "targetPlanId": args.target_plan_id,
        "definitionOfDoneIds": args.dod_ids,
    })


if __name__ == "__main__":
    arguments = parse_args()
    kb_mcp.run(lambda: move(arguments))
