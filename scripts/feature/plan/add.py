#!/usr/bin/env python3
"""Add a plan to a feature, with its content read from a UTF-8 file.

Calls the Knowledge Base MCP tool feature_plan_add. The content is sent unchanged. --branch is the
plan's base branch; --branch-source lists the branches it was created from as
[PLANID:]BRANCH (no plan ID: the feature branch); repeat for more. --record-id
links existing records of the feature; repeat for more.

Examples:
    python scripts/feature/plan/add.py <featureId> plan.md --title "Plan 2: Codex" --branch master --status InProgress
    python scripts/feature/plan/add.py <featureId> plan.md --title "Plan 3" --branch feature/x --previous-plan-id <planId>

Prints the tool result (with the new planId) as JSON.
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
    parser.add_argument("markdown_file", type=Path, help="UTF-8 file with the plan content")
    parser.add_argument("--title", required=True, help="plan title")
    parser.add_argument("--branch", required=True, help="the plan's base branch")
    parser.add_argument("--branch-description", default="", help="what the base branch is for")
    parser.add_argument("--status", choices=["NotStarted", "InProgress", "Delayed", "Completed", "Cancelled"], default="NotStarted", help="plan status (default NotStarted)")
    parser.add_argument("--content-type", choices=["Markdown", "Html"], default="Markdown", help="content format (default Markdown)")
    parser.add_argument("--additional-info", default="", help="short text that says what the plan is for")
    parser.add_argument("--previous-plan-id", type=kb_mcp.uuid_argument, help="the plan done before this one")
    parser.add_argument("--record-id", dest="record_ids", action="append", type=kb_mcp.uuid_argument, help="record to link; repeat for more")
    parser.add_argument("--branch-source", dest="branch_sources", action="append", metavar="[PLANID:]BRANCH", help="branch the base branch was created from; repeat for more")
    return parser.parse_args(argv)


def branch_reference(value: str) -> dict:
    """[PLANID:]BRANCH: a branch of another plan, or the feature branch when no plan ID is given."""
    plan_id, separator, branch = value.partition(":")
    if not separator:
        return {"planId": None, "branchName": value}
    return {"planId": kb_mcp.uuid_argument(plan_id), "branchName": branch}


def add(args: argparse.Namespace) -> object:
    return kb_mcp.call_tool("feature_plan_add", {
        "featureId": args.feature_id, "title": args.title, "content": kb_mcp.read_text(args.markdown_file),
        "branchName": args.branch, "branchDescription": args.branch_description, "status": args.status,
        "contentType": args.content_type, "additionalInfo": args.additional_info,
        "previousPlanId": args.previous_plan_id, "recordIds": args.record_ids,
        "branchSources": [branch_reference(value) for value in args.branch_sources] if args.branch_sources else None,
    })


if __name__ == "__main__":
    arguments = parse_args()
    kb_mcp.run(lambda: add(arguments))
