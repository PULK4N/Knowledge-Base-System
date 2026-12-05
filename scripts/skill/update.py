#!/usr/bin/env python3
"""Change a skill's content, name, description or tags; keep everything else.

Calls the Knowledge Base MCP tool skill_update. With a Markdown file, the
content becomes the file without its frontmatter, and the frontmatter's name,
description and tags are used when present. --name, --description and --tag
override the file. Every field not given keeps its current value, read from
the Knowledge Base first. References and attachments are not touched.

Examples:
    python scripts/skill/update.py <skillId> SKILL.md
    python scripts/skill/update.py <skillId> --description "New description"
    python scripts/skill/update.py <skillId> --tag api --tag scripts

Prints the tool result as JSON.
The shared MCP client prints HTTP response status and body to stderr with the
API key redacted. On failure exits 1. With no file and no option it
prints an error and exits 1.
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
    parser.add_argument("markdown_file", type=Path, nargs="?", help="optional UTF-8 Markdown file with the new content and optional frontmatter")
    parser.add_argument("--name", help="new skill name")
    parser.add_argument("--description", help="new skill description")
    parser.add_argument("--tag", dest="tags", action="append", help="new skill tag; repeat for more; replaces all current tags")
    return parser.parse_args(argv)


def tags_from(metadata_tags: str | list[str]) -> list[str]:
    items = metadata_tags.split(",") if isinstance(metadata_tags, str) else metadata_tags
    return [tag.strip() for tag in items if tag.strip()]


def update_skill(args: argparse.Namespace) -> object:
    if args.markdown_file is None and args.name is None and args.description is None and args.tags is None:
        raise kb_mcp.KbMcpError("Nothing to change: pass a Markdown file, --name, --description or --tag.")
    current = kb_mcp.rest_get(f"/api/skills/{args.skill_id}")
    metadata: dict[str, str | list[str]] = {}
    content = current["content"]
    if args.markdown_file is not None:
        metadata, content = kb_mcp.split_frontmatter(kb_mcp.read_text(args.markdown_file))
    name = args.name or metadata.get("name") or current["name"]
    description = args.description or metadata.get("description") or current["description"]
    if args.tags is not None:
        tags = [tag.strip() for tag in args.tags if tag.strip()]
    elif "tags" in metadata:
        tags = tags_from(metadata["tags"])
    else:
        tags = current["tags"]
    return kb_mcp.call_tool(
        "skill_update",
        {"skillId": args.skill_id, "name": str(name).strip(), "description": str(description).strip(),
         "content": content, "tags": tags},
    )


if __name__ == "__main__":
    arguments = parse_args()
    kb_mcp.run(lambda: update_skill(arguments))
