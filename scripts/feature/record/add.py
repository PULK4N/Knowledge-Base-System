#!/usr/bin/env python3
"""Add a titled Markdown record to a feature, with its content read from a UTF-8 file.

Calls the Knowledge Base MCP tool feature_record_add. The content is sent unchanged. --type is
free text (conversation for a user and AI exchange, research for a finding).
--plan-id links the record to a plan; repeat for more.

Examples:
    python scripts/feature/record/add.py <featureId> qa.md --title "Plan 2 Q&A" --plan-id <planId>
    python scripts/feature/record/add.py <featureId> finding.md --title "MCP sessions" --type research --source-type Code --source-reference API/Mcp

Prints the tool result (with the new recordId) as JSON.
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
    parser.add_argument("markdown_file", type=Path, help="UTF-8 file with the record content")
    parser.add_argument("--title", required=True, help="record title")
    parser.add_argument("--type", default="conversation", help="record type (default conversation)")
    parser.add_argument("--source-type", choices=["Other", "Code", "Web", "Mcp"], help="where the content comes from")
    parser.add_argument("--source-reference", default="", help="code path, URL or MCP tool name")
    parser.add_argument("--plan-id", dest="plan_ids", action="append", type=kb_mcp.uuid_argument, help="plan to link the record to; repeat for more")
    return parser.parse_args(argv)


def add(args: argparse.Namespace) -> object:
    return kb_mcp.call_tool("feature_record_add", {
        "featureId": args.feature_id, "type": args.type, "title": args.title, "content": kb_mcp.read_text(args.markdown_file),
        "sourceType": args.source_type, "sourceReference": args.source_reference, "planIds": args.plan_ids,
    })


if __name__ == "__main__":
    arguments = parse_args()
    kb_mcp.run(lambda: add(arguments))
