#!/usr/bin/env python3
"""Add the text of a UTF-8 file to the start of a skill's content.

Reads the skill's current content from the Knowledge Base, puts the file's
text at the start with exactly one blank line between them, and saves it with
the MCP tool skill_update. Name, description, tags, references and attachments
stay as they are. The file is added as it is, frontmatter included.

Example:
    python scripts/skill/prepend.py <skillId> intro.md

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
    parser.add_argument("skill_id", type=kb_mcp.uuid_argument, help="ID of the skill to change")
    parser.add_argument("markdown_file", type=Path, help="UTF-8 file whose text is added")
    return parser.parse_args(argv)


def prepend_content(args: argparse.Namespace) -> object:
    addition = kb_mcp.read_text(args.markdown_file)
    current = kb_mcp.rest_get(f"/api/skills/{args.skill_id}")
    return kb_mcp.call_tool(
        "skill_update",
        {"skillId": args.skill_id, "name": current["name"], "description": current["description"],
         "content": kb_mcp.join_texts(addition, current["content"]), "tags": current["tags"]},
    )


if __name__ == "__main__":
    arguments = parse_args()
    kb_mcp.run(lambda: prepend_content(arguments))
