#!/usr/bin/env python3
"""Add one script path to a feature or plan specification.

Calls the Knowledge Base MCP tool feature_script_add. --dod-id links a definition of done it
confirms; repeat for more. --snapshot saves the code of a UTF-8 file with it.
Without --plan-id the feature-wide
specification changes.

Example:
    python scripts/feature/script/add.py <featureId> scripts/tests/test_x.py --dod-id <dodId> --snapshot scripts/tests/test_x.py --plan-id <planId>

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
    parser.add_argument("path", help="path of the script")
    parser.add_argument("--dod-id", dest="dod_ids", action="append", type=kb_mcp.uuid_argument, help="definition of done it confirms; repeat for more")
    parser.add_argument("--snapshot", type=Path, help="UTF-8 file whose code is saved with the script")
    parser.add_argument("--plan-id", type=kb_mcp.uuid_argument, help="plan whose specification changes; omit for the feature-wide specification")
    return parser.parse_args(argv)


def add(args: argparse.Namespace) -> object:
    return kb_mcp.call_tool("feature_script_add", {
        "featureId": args.feature_id, "planId": args.plan_id,
        "scripts": [{"path": args.path, "definitionOfDoneIds": args.dod_ids,
                     "snapshotContent": kb_mcp.read_text(args.snapshot) if args.snapshot else None}],
    })


if __name__ == "__main__":
    arguments = parse_args()
    kb_mcp.run(lambda: add(arguments))
