#!/usr/bin/env python3
"""Create a skill from a UTF-8 Markdown file, optionally with references.

Calls the Knowledge Base MCP tool skill_add. Name, description and tags come
from the file's YAML frontmatter; --name, --description and --tag override
them. The skill content is the file without its frontmatter. Each --reference
adds a reference in the same call (not loaded automatically; change that with
skill/reference/auto_load_update.py).

Examples:
    python scripts/skill/add.py path/to/SKILL.md
    python scripts/skill/add.py notes.md --name example-skill \\
        --description "Use these project notes" --tag project --tag notes \\
        --reference references/setup.md=docs/setup.md

Prints the tool result (with the new skillId) as JSON.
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
    parser.add_argument("markdown_file", type=Path, help="UTF-8 Markdown file with the skill content and optional frontmatter")
    parser.add_argument("--name", help="skill name; overrides the frontmatter name")
    parser.add_argument("--description", help="skill description; overrides the frontmatter description")
    parser.add_argument("--tag", dest="tags", action="append", help="skill tag; repeat for more; replaces the frontmatter tags")
    parser.add_argument(
        "--reference", dest="references", action="append", default=[], metavar="STORED_PATH=LOCAL_FILE",
        help="add a reference: the path stored in the skill = the local UTF-8 file to read; repeat for more",
    )
    return parser.parse_args(argv)


def tags_from(metadata_tags: str | list[str] | None) -> list[str]:
    if metadata_tags is None:
        return []
    items = metadata_tags.split(",") if isinstance(metadata_tags, str) else metadata_tags
    return [tag.strip() for tag in items if tag.strip()]


def add_skill(args: argparse.Namespace) -> object:
    metadata, content = kb_mcp.split_frontmatter(kb_mcp.read_text(args.markdown_file))
    name = (args.name or str(metadata.get("name") or "")).strip()
    description = (args.description or str(metadata.get("description") or "")).strip()
    if not name:
        raise kb_mcp.KbMcpError("Skill name is required: add a frontmatter name or pass --name.")
    if not description:
        raise kb_mcp.KbMcpError("Skill description is required: add a frontmatter description or pass --description.")
    references: dict[str, dict[str, object]] = {}
    for item in args.references:
        stored, separator, local = item.partition("=")
        if not separator or not stored.strip() or not local.strip():
            raise kb_mcp.KbMcpError(f"--reference must be STORED_PATH=LOCAL_FILE, got '{item}'.")
        references[stored.strip()] = {"content": kb_mcp.read_text(Path(local.strip())), "loadAutomatically": False}
    tags = [tag.strip() for tag in args.tags if tag.strip()] if args.tags else tags_from(metadata.get("tags"))
    arguments: dict[str, object] = {"name": name, "description": description, "content": content, "tags": tags}
    if references:
        arguments["references"] = references
    return kb_mcp.call_tool("skill_add", arguments)


if __name__ == "__main__":
    arguments = parse_args()
    kb_mcp.run(lambda: add_skill(arguments))
