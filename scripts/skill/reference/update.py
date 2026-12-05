#!/usr/bin/env python3
"""Replace a skill reference's content with a UTF-8 file.

Calls the Knowledge Base MCP tool skill_reference_update with the file's
content as it is. The reference keeps its current auto-load setting.

Example:
    python scripts/skill/reference/update.py <skillId> references/setup.md guide.md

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
    parser.add_argument("skill_id", type=kb_mcp.uuid_argument, help="ID of the skill")
    parser.add_argument("relative_path", help="path of the reference as stored in the skill, e.g. references/setup.md")
    parser.add_argument("markdown_file", type=Path, help="UTF-8 file with the text to use")
    return parser.parse_args(argv)


def current_reference(skill_id: str, relative_path: str) -> dict[str, object]:
    references = kb_mcp.rest_get(f"/api/skills/{skill_id}").get("references") or {}
    if relative_path not in references:
        raise kb_mcp.KbMcpError(f"Skill {skill_id} has no reference {relative_path}.")
    return references[relative_path]


def update_reference(args: argparse.Namespace) -> object:
    current = current_reference(args.skill_id, args.relative_path)
    return kb_mcp.call_tool(
        "skill_reference_update",
        {"skillId": args.skill_id, "relativePath": args.relative_path,
         "content": kb_mcp.read_text(args.markdown_file), "loadAutomatically": bool(current.get("loadAutomatically"))},
    )


if __name__ == "__main__":
    arguments = parse_args()
    kb_mcp.run(lambda: update_reference(arguments))
