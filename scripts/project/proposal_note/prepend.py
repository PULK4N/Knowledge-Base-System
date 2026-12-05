#!/usr/bin/env python3
"""Add the text of a UTF-8 file to the start of a proposal note.

Reads the note from the Knowledge Base, puts the file's text at the start with
exactly one blank line between them, and saves it with the MCP tool
project_proposal_note_update. The title stays as it is.

Example:
    python scripts/project/proposal_note/prepend.py <projectId> <noteId> intro.md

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
    parser.add_argument("markdown_file", type=Path, help="UTF-8 file whose text is added")
    return parser.parse_args(argv)


def current_note(project_id: str, note_id: str) -> dict:
    notes = kb_mcp.rest_get(f"/api/policies/projects/{project_id}").get("proposalNotes") or []
    for note in notes:
        if str(note.get("noteId")) == note_id:
            return note
    raise kb_mcp.KbMcpError(f"Project {project_id} has no proposal note {note_id}.")


def prepend(args: argparse.Namespace) -> object:
    addition = kb_mcp.read_text(args.markdown_file)
    current = current_note(args.project_id, args.note_id)
    return kb_mcp.call_tool("project_proposal_note_update", {
        "projectId": args.project_id, "noteId": args.note_id, "title": current["title"], "content": kb_mcp.join_texts(addition, current["content"]),
    })


if __name__ == "__main__":
    arguments = parse_args()
    kb_mcp.run(lambda: prepend(arguments))
