#!/usr/bin/env python3
"""Add a UTF-8 Markdown file to a skill as a reference.

Calls the Knowledge Base MCP tool skill_reference_add. The file's content is
sent as it is. The reference is stored at --relative-path, by default
references/<file name>.

Examples:
    python scripts/skill/reference/add.py <skillId> path/to/guide.md
    python scripts/skill/reference/add.py <skillId> path/to/guide.md \\
        --relative-path references/setup/guide.md --load-automatically

Prints the tool result as JSON.
The shared MCP client prints HTTP response status and body to stderr with the
API key redacted. On failure exits 1.
"""

from __future__ import annotations

import argparse
import sys
from pathlib import Path, PurePosixPath

sys.path.insert(0, str(next(p for p in Path(__file__).resolve().parents if (p / "kb_mcp.py").is_file())))
import kb_mcp  # noqa: E402


def parse_args(argv: list[str] | None = None) -> argparse.Namespace:
    parser = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    parser.add_argument("skill_id", type=kb_mcp.uuid_argument, help="ID of the skill")
    parser.add_argument("markdown_file", type=Path, help="UTF-8 file with the reference content")
    parser.add_argument("--relative-path", help="path stored in the skill; defaults to references/<file name>")
    parser.add_argument("--load-automatically", action="store_true", help="include this reference whenever the skill is loaded")
    return parser.parse_args(argv)


def stored_path(args: argparse.Namespace) -> str:
    value = (args.relative_path or f"references/{args.markdown_file.name}").replace("\\", "/").strip()
    path = PurePosixPath(value)
    if not value or path.is_absolute() or ".." in path.parts or value.endswith("/"):
        raise kb_mcp.KbMcpError(f"Reference path must be a relative file path inside the skill, got '{value}'.")
    return str(path)


def add_reference(args: argparse.Namespace) -> object:
    return kb_mcp.call_tool(
        "skill_reference_add",
        {"skillId": args.skill_id, "relativePath": stored_path(args),
         "content": kb_mcp.read_text(args.markdown_file), "loadAutomatically": args.load_automatically},
    )


if __name__ == "__main__":
    arguments = parse_args()
    kb_mcp.run(lambda: add_reference(arguments))
