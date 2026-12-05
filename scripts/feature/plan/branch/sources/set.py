#!/usr/bin/env python3
"""Replace the branches a plan's base branch was created from.

Calls the Knowledge Base MCP tool feature_plan_branch_sources_set. Each --source is [PLANID:]BRANCH (no
plan ID: the feature branch); repeat for more. --default goes back to the
default (the previous plan's first base branch, or the feature branch).

Examples:
    python scripts/feature/plan/branch/sources/set.py <featureId> <planId> feature/y --source <planId>:feature/x-api --source <planId>:feature/x-web
    python scripts/feature/plan/branch/sources/set.py <featureId> <planId> feature/y --default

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
    parser.add_argument("plan_id", type=kb_mcp.uuid_argument, help="ID of the plan")
    parser.add_argument("branch_name", help="the plan's base branch")
    sources = parser.add_mutually_exclusive_group(required=True)
    sources.add_argument("--source", dest="sources", action="append", metavar="[PLANID:]BRANCH", help="branch it was created from; repeat for more")
    sources.add_argument("--default", action="store_true", help="go back to the default source")
    return parser.parse_args(argv)


def branch_reference(value: str) -> dict:
    """[PLANID:]BRANCH: a branch of another plan, or the feature branch when no plan ID is given."""
    plan_id, separator, branch = value.partition(":")
    if not separator:
        return {"planId": None, "branchName": value}
    return {"planId": kb_mcp.uuid_argument(plan_id), "branchName": branch}


def set_sources(args: argparse.Namespace) -> object:
    return kb_mcp.call_tool("feature_plan_branch_sources_set", {
        "featureId": args.feature_id, "planId": args.plan_id, "branchName": args.branch_name,
        "sources": [] if args.default else [branch_reference(value) for value in args.sources],
    })


if __name__ == "__main__":
    arguments = parse_args()
    kb_mcp.run(lambda: set_sources(arguments))
