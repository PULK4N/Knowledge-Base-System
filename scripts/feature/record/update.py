#!/usr/bin/env python3
"""Change a record's content, title, type or source; keep what is not given.

Calls the Knowledge Base MCP tool feature_record_update. Whatever is not given keeps its
current value, read from the Knowledge Base first. A content file is sent
unchanged. Plan links are kept.

Examples:
    python scripts/feature/record/update.py <featureId> <recordId> qa.md
    python scripts/feature/record/update.py <featureId> <recordId> --title "New title"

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
    parser.add_argument("record_id", type=kb_mcp.uuid_argument, help="ID of the record")
    parser.add_argument("markdown_file", type=Path, nargs="?", help="optional UTF-8 file with the new content")
    parser.add_argument("--title", help="new title")
    parser.add_argument("--type", help="new record type")
    parser.add_argument("--source-type", choices=["Other", "Code", "Web", "Mcp"], help="new source type")
    parser.add_argument("--source-reference", help="new source reference")
    return parser.parse_args(argv)


def current_feature(feature_id: str) -> dict:
    return kb_mcp.rest_get(f"/api/features/{feature_id}")


def find(items: list, item_id: str, what: str) -> dict:
    for item in items or []:
        if str(item.get("id")) == item_id:
            return item
    raise kb_mcp.KbMcpError(f"The feature has no {what} {item_id}.")


def current_record(feature_id: str, record_id: str) -> dict:
    return find(current_feature(feature_id).get("records"), record_id, "record")


def update(args: argparse.Namespace) -> object:
    if all(value is None for value in (args.markdown_file, args.title, args.type, args.source_type, args.source_reference)):
        raise kb_mcp.KbMcpError("Nothing to change: pass a content file or an option.")
    record = current_record(args.feature_id, args.record_id)
    return kb_mcp.call_tool("feature_record_update", {
        "featureId": args.feature_id, "recordId": args.record_id,
        "type": args.type or record["type"], "title": args.title or record["title"],
        "content": kb_mcp.read_text(args.markdown_file) if args.markdown_file is not None else record["content"],
        "sourceType": args.source_type or record.get("sourceType"),
        "sourceReference": args.source_reference if args.source_reference is not None else record.get("sourceReference") or "",
    })


if __name__ == "__main__":
    arguments = parse_args()
    kb_mcp.run(lambda: update(arguments))
