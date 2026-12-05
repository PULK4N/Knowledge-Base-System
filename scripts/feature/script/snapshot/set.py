#!/usr/bin/env python3
"""Save or remove the code snapshot of a script.

Calls the Knowledge Base MCP tool feature_script_snapshot_set. The snapshot is the unchanged text of a
UTF-8 file, stamped with the save time; --clear removes it. Without --plan-id the feature-wide
specification changes.

Examples:
    python scripts/feature/script/snapshot/set.py <featureId> <scriptId> scripts/tests/test_x.py --plan-id <planId>
    python scripts/feature/script/snapshot/set.py <featureId> <scriptId> --clear --plan-id <planId>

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
    content = parser.add_mutually_exclusive_group(required=True)
    content.add_argument("snapshot_file", type=Path, nargs="?", help="UTF-8 file with the script code")
    content.add_argument("--clear", action="store_true", help="remove the snapshot")
    parser.add_argument("--plan-id", type=kb_mcp.uuid_argument, help="plan whose specification changes; omit for the feature-wide specification")
    return parser.parse_args(argv)


def set_snapshot(args: argparse.Namespace) -> object:
    return kb_mcp.call_tool("feature_script_snapshot_set", {
        "featureId": args.feature_id, "planId": args.plan_id,
        "snapshots": [{"id": args.script_id, "content": None if args.clear else kb_mcp.read_text(args.snapshot_file)}],
    })


if __name__ == "__main__":
    arguments = parse_args()
    kb_mcp.run(lambda: set_snapshot(arguments))
