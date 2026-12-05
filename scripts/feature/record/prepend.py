#!/usr/bin/env python3
"""Add the text of a UTF-8 file to the start of a feature record's content.

Reads it from the Knowledge Base, puts the file's text at the start with
exactly one blank line between them, and saves it with the MCP tool
feature_record_update. Title, type, source and plan links stay as they are.

Example:
    python scripts/feature/record/prepend.py <featureId> <recordId> intro.md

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
    parser.add_argument("markdown_file", type=Path, help="UTF-8 file whose text is added")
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


def prepend(args: argparse.Namespace) -> object:
    addition = kb_mcp.read_text(args.markdown_file)
    record = current_record(args.feature_id, args.record_id)
    return kb_mcp.call_tool("feature_record_update", {
        "featureId": args.feature_id, "recordId": args.record_id, "type": record["type"], "title": record["title"],
        "content": kb_mcp.join_texts(addition, record["content"]),
        "sourceType": record.get("sourceType"), "sourceReference": record.get("sourceReference") or "",
    })


if __name__ == "__main__":
    arguments = parse_args()
    kb_mcp.run(lambda: prepend(arguments))
