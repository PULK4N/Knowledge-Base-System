#!/usr/bin/env python3
"""Change a requirement; keep what is not given.

Calls the Knowledge Base MCP tool feature_requirement_update. A new type gives it the next number of
that type. Without --plan-id the feature-wide
specification changes.

Example:
    python scripts/feature/requirement/update.py <featureId> <requirementId> --description "New text" --plan-id <planId>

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
    parser.add_argument("requirement_id", type=kb_mcp.uuid_argument, help="ID of the requirement")
    parser.add_argument("--type", choices=["Business", "Functional", "NonFunctional", "Technical"], help="new type")
    parser.add_argument("--description", help="new description")
    parser.add_argument("--external-id", help="new external ID")
    parser.add_argument("--source", help="new source")
    parser.add_argument("--plan-id", type=kb_mcp.uuid_argument, help="plan whose specification changes; omit for the feature-wide specification")
    return parser.parse_args(argv)


def update(args: argparse.Namespace) -> object:
    if all(value is None for value in (args.type, args.description, args.external_id, args.source)):
        raise kb_mcp.KbMcpError("Nothing to change: pass --type, --description, --external-id or --source.")
    return kb_mcp.call_tool("feature_requirement_update", {
        "featureId": args.feature_id, "planId": args.plan_id,
        "requirements": [{"id": args.requirement_id, "type": args.type, "description": args.description,
                          "externalId": args.external_id, "source": args.source}],
    })


if __name__ == "__main__":
    arguments = parse_args()
    kb_mcp.run(lambda: update(arguments))
