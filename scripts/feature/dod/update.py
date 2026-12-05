#!/usr/bin/env python3
"""Change a definition of done's description or requirement links; keep what is not given.

Calls the Knowledge Base MCP tool feature_dod_update. --requirement-id replaces the
links (repeat for more); --no-requirements removes them. Without --plan-id the feature-wide
specification changes.

Example:
    python scripts/feature/dod/update.py <featureId> <dodId> --description "New text" --plan-id <planId>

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
    parser.add_argument("dod_id", type=kb_mcp.uuid_argument, help="ID of the definition of done")
    parser.add_argument("--description", help="new description")
    links = parser.add_mutually_exclusive_group()
    links.add_argument("--requirement-id", dest="requirement_ids", action="append", type=kb_mcp.uuid_argument, help="requirement to link, replacing the links; repeat for more")
    links.add_argument("--no-requirements", action="store_true", help="remove every requirement link")
    parser.add_argument("--plan-id", type=kb_mcp.uuid_argument, help="plan whose specification changes; omit for the feature-wide specification")
    return parser.parse_args(argv)


def update(args: argparse.Namespace) -> object:
    if args.description is None and args.requirement_ids is None and not args.no_requirements:
        raise kb_mcp.KbMcpError("Nothing to change: pass --description, --requirement-id or --no-requirements.")
    return kb_mcp.call_tool("feature_dod_update", {
        "featureId": args.feature_id, "planId": args.plan_id,
        "definitionsOfDone": [{"id": args.dod_id, "description": args.description,
                               "requirementIds": [] if args.no_requirements else args.requirement_ids}],
    })


if __name__ == "__main__":
    arguments = parse_args()
    kb_mcp.run(lambda: update(arguments))
