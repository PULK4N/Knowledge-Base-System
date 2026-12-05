#!/usr/bin/env python3
"""Add one definition of done (how to confirm work is done) to a feature or plan.

Calls the Knowledge Base MCP tool feature_dod_add. --requirement-id links a requirement it
fulfils; repeat for more. It starts NotConfirmed. Without --plan-id the feature-wide
specification changes.

Example:
    python scripts/feature/dod/add.py <featureId> "Flow test passes" --requirement-id <requirementId> --plan-id <planId>

Prints the tool result (with the new ID and label) as JSON.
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
    parser.add_argument("description", help="how to confirm the work is done")
    parser.add_argument("--requirement-id", dest="requirement_ids", action="append", type=kb_mcp.uuid_argument, help="requirement it fulfils; repeat for more")
    parser.add_argument("--plan-id", type=kb_mcp.uuid_argument, help="plan whose specification changes; omit for the feature-wide specification")
    return parser.parse_args(argv)


def add(args: argparse.Namespace) -> object:
    return kb_mcp.call_tool("feature_dod_add", {
        "featureId": args.feature_id, "planId": args.plan_id,
        "definitionsOfDone": [{"description": args.description, "requirementIds": args.requirement_ids}],
    })


if __name__ == "__main__":
    arguments = parse_args()
    kb_mcp.run(lambda: add(arguments))
