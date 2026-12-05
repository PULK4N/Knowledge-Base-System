#!/usr/bin/env python3
"""Add a branch to a plan: a sub-branch under --parent, or another base branch.

Calls the Knowledge Base MCP tool feature_plan_branch_add. For a new base branch,
--source [PLANID:]BRANCH lists the branches it was created from (no plan ID: the
feature branch); repeat for more.

Examples:
    python scripts/feature/plan/branch/add.py <featureId> <planId> feature/x-api --parent feature/x --description "API part"
    python scripts/feature/plan/branch/add.py <featureId> <planId> feature/y --source <otherPlanId>:feature/x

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
    parser.add_argument("branch_name", help="name of the branch")
    parser.add_argument("--description", default="", help="what the branch is for")
    parser.add_argument("--parent", help="existing branch this one was created from; omit for a new base branch")
    parser.add_argument("--source", dest="sources", action="append", metavar="[PLANID:]BRANCH", help="new base branch only: branch it was created from; repeat for more")
    return parser.parse_args(argv)


def branch_reference(value: str) -> dict:
    """[PLANID:]BRANCH: a branch of another plan, or the feature branch when no plan ID is given."""
    plan_id, separator, branch = value.partition(":")
    if not separator:
        return {"planId": None, "branchName": value}
    return {"planId": kb_mcp.uuid_argument(plan_id), "branchName": branch}


def add(args: argparse.Namespace) -> object:
    return kb_mcp.call_tool("feature_plan_branch_add", {
        "featureId": args.feature_id, "planId": args.plan_id, "branchName": args.branch_name,
        "description": args.description, "parentBranchName": args.parent,
        "sources": [branch_reference(value) for value in args.sources] if args.sources else None,
    })


if __name__ == "__main__":
    arguments = parse_args()
    kb_mcp.run(lambda: add(arguments))
