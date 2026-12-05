#!/usr/bin/env python3
"""Change a plan branch's description or rename it; keep what is not given.

Calls the Knowledge Base MCP tool feature_plan_branch_update. Sources that point to a renamed branch
follow the new name. The current description is read from the Knowledge Base
when --description is not given.

Examples:
    python scripts/feature/plan/branch/update.py <featureId> <planId> feature/x --description "New description"
    python scripts/feature/plan/branch/update.py <featureId> <planId> feature/x --new-name feature/x2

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
    parser.add_argument("--description", help="new description")
    parser.add_argument("--new-name", help="new branch name")
    return parser.parse_args(argv)


def current_feature(feature_id: str) -> dict:
    return kb_mcp.rest_get(f"/api/features/{feature_id}")


def find(items: list, item_id: str, what: str) -> dict:
    for item in items or []:
        if str(item.get("id")) == item_id:
            return item
    raise kb_mcp.KbMcpError(f"The feature has no {what} {item_id}.")


def current_plan(feature_id: str, plan_id: str) -> dict:
    return find(current_feature(feature_id).get("plans"), plan_id, "plan")


def find_branch(branches: list, name: str) -> dict | None:
    for branch in branches or []:
        if branch.get("name") == name:
            return branch
        found = find_branch(branch.get("subBranches"), name)
        if found is not None:
            return found
    return None


def update(args: argparse.Namespace) -> object:
    if args.description is None and args.new_name is None:
        raise kb_mcp.KbMcpError("Nothing to change: pass --description or --new-name.")
    description = args.description
    if description is None:
        branch = find_branch(current_plan(args.feature_id, args.plan_id).get("branches"), args.branch_name)
        if branch is None:
            raise kb_mcp.KbMcpError(f"The plan has no branch {args.branch_name}.")
        description = branch.get("description") or ""
    return kb_mcp.call_tool("feature_plan_branch_update", {
        "featureId": args.feature_id, "planId": args.plan_id, "branchName": args.branch_name,
        "description": description, "newBranchName": args.new_name,
    })


if __name__ == "__main__":
    arguments = parse_args()
    kb_mcp.run(lambda: update(arguments))
