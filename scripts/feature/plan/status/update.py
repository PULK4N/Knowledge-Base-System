#!/usr/bin/env python3
"""Change only a plan's status.

Calls the Knowledge Base MCP tool feature_plan_status_update. With Completed, --merged-into
BASE=[PLANID:]BRANCH names the branch each base branch was merged into (no plan
ID: the feature branch); unlisted base branches were merged into their own sources.

Examples:
    python scripts/feature/plan/status/update.py <featureId> <planId> InProgress
    python scripts/feature/plan/status/update.py <featureId> <planId> Completed --merged-into feature/x=master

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
    parser.add_argument("status", choices=["NotStarted", "InProgress", "Delayed", "Completed", "Cancelled"], help="new status")
    parser.add_argument("--merged-into", action="append", default=[], metavar="BASE=[PLANID:]BRANCH", help="with Completed: where a base branch was merged; repeat for more")
    return parser.parse_args(argv)


def branch_reference(value: str) -> dict:
    """[PLANID:]BRANCH: a branch of another plan, or the feature branch when no plan ID is given."""
    plan_id, separator, branch = value.partition(":")
    if not separator:
        return {"planId": None, "branchName": value}
    return {"planId": kb_mcp.uuid_argument(plan_id), "branchName": branch}


def merged_into(values: list[str]) -> list[dict] | None:
    """BASE=[PLANID:]BRANCH: the branch a base branch was merged into."""
    if not values:
        return None
    result = []
    for value in values:
        base, separator, target = value.partition("=")
        if not separator or not base or not target:
            raise kb_mcp.KbMcpError(f"--merged-into must be BASE=[PLANID:]BRANCH, got '{value}'.")
        into = branch_reference(target)
        result.append({"branchName": base, "intoPlanId": into["planId"], "intoBranchName": into["branchName"]})
    return result


def update(args: argparse.Namespace) -> object:
    return kb_mcp.call_tool("feature_plan_status_update", {
        "featureId": args.feature_id, "planId": args.plan_id, "status": args.status, "mergedInto": merged_into(args.merged_into),
    })


if __name__ == "__main__":
    arguments = parse_args()
    kb_mcp.run(lambda: update(arguments))
