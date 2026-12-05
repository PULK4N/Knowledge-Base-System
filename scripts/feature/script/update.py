#!/usr/bin/env python3
"""Change a script's path or definition-of-done links; keep what is not given.

Calls the Knowledge Base MCP tool feature_script_update. --dod-id replaces the links (repeat
for more); --no-dods removes them. Snapshots change only with
feature/script/snapshot/set.py. Without --plan-id the feature-wide
specification changes.

Example:
    python scripts/feature/script/update.py <featureId> <scriptId> --path scripts/tests/test_y.py --plan-id <planId>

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
    parser.add_argument("script_id", type=kb_mcp.uuid_argument, help="ID of the script")
    parser.add_argument("--path", help="new path")
    links = parser.add_mutually_exclusive_group()
    links.add_argument("--dod-id", dest="dod_ids", action="append", type=kb_mcp.uuid_argument, help="definition of done to link, replacing the links; repeat for more")
    links.add_argument("--no-dods", action="store_true", help="remove every definition-of-done link")
    parser.add_argument("--plan-id", type=kb_mcp.uuid_argument, help="plan whose specification changes; omit for the feature-wide specification")
    return parser.parse_args(argv)


def update(args: argparse.Namespace) -> object:
    if args.path is None and args.dod_ids is None and not args.no_dods:
        raise kb_mcp.KbMcpError("Nothing to change: pass --path, --dod-id or --no-dods.")
    return kb_mcp.call_tool("feature_script_update", {
        "featureId": args.feature_id, "planId": args.plan_id,
        "scripts": [{"id": args.script_id, "path": args.path, "definitionOfDoneIds": [] if args.no_dods else args.dod_ids}],
    })


if __name__ == "__main__":
    arguments = parse_args()
    kb_mcp.run(lambda: update(arguments))
