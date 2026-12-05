#!/usr/bin/env python3
"""Change a proposal note's title or content; keep what is not given.

Calls the Knowledge Base MCP tool project_proposal_note_update. With a note
file, title and content come from it; --title overrides the title. Whatever is
not given keeps its current value, read from the Knowledge Base first.
The note file's first `# ` line is the title; the rest is the Markdown content.

Examples:
    python scripts/project/proposal_note/update.py <projectId> <noteId> idea.md
    python scripts/project/proposal_note/update.py <projectId> <noteId> --title "New title"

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
    parser.add_argument("project_id", type=kb_mcp.uuid_argument, help="ID of the project")
    parser.add_argument("note_id", type=kb_mcp.uuid_argument, help="ID of the proposal note")
    parser.add_argument("markdown_file", type=Path, nargs="?", help="optional UTF-8 note file")
    parser.add_argument("--title", help="new title")
    return parser.parse_args(argv)


def current_note(project_id: str, note_id: str) -> dict:
    notes = kb_mcp.rest_get(f"/api/policies/projects/{project_id}").get("proposalNotes") or []
    for note in notes:
        if str(note.get("noteId")) == note_id:
            return note
    raise kb_mcp.KbMcpError(f"Project {project_id} has no proposal note {note_id}.")


def update(args: argparse.Namespace) -> object:
    if args.markdown_file is None and args.title is None:
        raise kb_mcp.KbMcpError("Nothing to change: pass a note file or --title.")
    current = current_note(args.project_id, args.note_id)
    title, content = current["title"], current["content"]
    if args.markdown_file is not None:
        title, content = kb_mcp.read_policy_file(args.markdown_file)
    return kb_mcp.call_tool("project_proposal_note_update", {
        "projectId": args.project_id, "noteId": args.note_id, "title": (args.title or title).strip(), "content": content,
    })


if __name__ == "__main__":
    arguments = parse_args()
    kb_mcp.run(lambda: update(arguments))
