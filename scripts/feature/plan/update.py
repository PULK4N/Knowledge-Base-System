#!/usr/bin/env python3
"""Change a plan's content, title, status, type, info or record links; keep what is not given.

Calls the Knowledge Base MCP tool feature_plan_update. Whatever is not given keeps its current
value, read from the Knowledge Base first. A content file is sent unchanged.
--record-id replaces the linked records (repeat for more); --no-records removes
them. --merged-into BASE=[PLANID:]BRANCH (only with status Completed) names the
branch each base branch was merged into.

Examples:
    python scripts/feature/plan/update.py <featureId> <planId> plan.md
    python scripts/feature/plan/update.py <featureId> <planId> --status Completed --merged-into feature/x=master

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
    parser.add_argument("markdown_file", type=Path, nargs="?", help="optional UTF-8 file with the new content")
    parser.add_argument("--title", help="new title")
    parser.add_argument("--status", choices=["NotStarted", "InProgress", "Delayed", "Completed", "Cancelled"], help="new status")
    parser.add_argument("--content-type", choices=["Markdown", "Html"], help="new content format")
    parser.add_argument("--additional-info", help="new short text that says what the plan is for")
    records = parser.add_mutually_exclusive_group()
    records.add_argument("--record-id", dest="record_ids", action="append", type=kb_mcp.uuid_argument, help="record to link, replacing the links; repeat for more")
    records.add_argument("--no-records", action="store_true", help="remove every record link")
    parser.add_argument("--merged-into", action="append", default=[], metavar="BASE=[PLANID:]BRANCH", help="with Completed: where a base branch was merged; repeat for more")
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
    changes = (args.markdown_file, args.title, args.status, args.content_type, args.additional_info, args.record_ids)
    if all(value is None for value in changes) and not args.no_records and not args.merged_into:
        raise kb_mcp.KbMcpError("Nothing to change: pass a content file or an option.")
    plan = current_plan(args.feature_id, args.plan_id)
    return kb_mcp.call_tool("feature_plan_update", {
        "featureId": args.feature_id, "planId": args.plan_id,
        "title": args.title if args.title is not None else plan["title"],
        "content": kb_mcp.read_text(args.markdown_file) if args.markdown_file is not None else plan["content"],
        "contentType": args.content_type or plan.get("contentType") or "Markdown",
        "additionalInfo": args.additional_info if args.additional_info is not None else plan.get("additionalInfo") or "",
        "status": args.status or plan["status"],
        "recordIds": [] if args.no_records else args.record_ids,
        "mergedInto": merged_into(args.merged_into),
    })


if __name__ == "__main__":
    arguments = parse_args()
    kb_mcp.run(lambda: update(arguments))
