#!/usr/bin/env python3
"""Record the state of one or more definitions of done after checking them.

Calls the Knowledge Base MCP tool feature_dod_state_set. --description says how it was checked, or
why it failed or could not be checked yet. The check time is recorded. Without --plan-id the feature-wide
specification changes.

Example:
    python scripts/feature/dod/state/set.py <featureId> Confirmed <dodId> --description "Flow test passed" --plan-id <planId>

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
    parser.add_argument("state", choices=["NotConfirmed", "Confirmed", "Failed", "Postponed"], help="state to record")
    parser.add_argument("dod_ids", nargs="+", type=kb_mcp.uuid_argument, metavar="DOD_ID", help="ID of a definition of done")
    parser.add_argument("--description", help="how it was checked, or why it failed or was postponed")
    parser.add_argument("--plan-id", type=kb_mcp.uuid_argument, help="plan whose specification changes; omit for the feature-wide specification")
    return parser.parse_args(argv)


def set_state(args: argparse.Namespace) -> object:
    return kb_mcp.call_tool("feature_dod_state_set", {
        "featureId": args.feature_id, "planId": args.plan_id,
        "states": [{"id": dod_id, "state": args.state, "stateDescription": args.description} for dod_id in args.dod_ids],
    })


if __name__ == "__main__":
    arguments = parse_args()
    kb_mcp.run(lambda: set_state(arguments))
