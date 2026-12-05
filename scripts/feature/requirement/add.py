#!/usr/bin/env python3
"""Add one requirement to a feature or plan specification.

Calls the Knowledge Base MCP tool feature_requirement_add. It gets the next number of its type
(BR, FR, NFR or TR). Without --plan-id the feature-wide
specification changes.

Example:
    python scripts/feature/requirement/add.py <featureId> Functional "Scripts call the MCP" --plan-id <planId>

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
    parser.add_argument("type", choices=["Business", "Functional", "NonFunctional", "Technical"], help="requirement type")
    parser.add_argument("description", help="what is required")
    parser.add_argument("--external-id", help="ID in an outside system such as Confluence")
    parser.add_argument("--source", help="link or text the requirement comes from")
    parser.add_argument("--plan-id", type=kb_mcp.uuid_argument, help="plan whose specification changes; omit for the feature-wide specification")
    return parser.parse_args(argv)


def add(args: argparse.Namespace) -> object:
    return kb_mcp.call_tool("feature_requirement_add", {
        "featureId": args.feature_id, "planId": args.plan_id,
        "requirements": [{"type": args.type, "description": args.description, "externalId": args.external_id, "source": args.source}],
    })


if __name__ == "__main__":
    arguments = parse_args()
    kb_mcp.run(lambda: add(arguments))
