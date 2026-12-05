#!/usr/bin/env python3
"""Remove one or more requirements from a feature or plan specification.

Calls the Knowledge Base MCP tool feature_requirement_remove. Their definition-of-done links go too; numbers are never reused.
Without --plan-id the feature-wide
specification changes.

Example:
    python scripts/feature/requirement/remove.py <featureId> <id> <id> --plan-id <planId>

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
    parser.add_argument("requirement_ids", nargs="+", type=kb_mcp.uuid_argument, metavar="ID", help="ID of a requirement")
    parser.add_argument("--plan-id", type=kb_mcp.uuid_argument, help="plan whose specification changes; omit for the feature-wide specification")
    return parser.parse_args(argv)


def remove(args: argparse.Namespace) -> object:
    return kb_mcp.call_tool("feature_requirement_remove", {"featureId": args.feature_id, "planId": args.plan_id, "requirementIds": args.requirement_ids})


if __name__ == "__main__":
    arguments = parse_args()
    kb_mcp.run(lambda: remove(arguments))
