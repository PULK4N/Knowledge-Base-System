#!/usr/bin/env python3
"""Attach a file of any type to a skill.

Calls the Knowledge Base MCP tool skill_attachment_add. The file's bytes are
sent base64-encoded. --name defaults to the file name; --file-type defaults
to the content type guessed from the extension (application/octet-stream when
unknown).

Examples:
    python scripts/skill/attachment/add.py <skillId> diagram.png
    python scripts/skill/attachment/add.py <skillId> build/out.bin --name tool.bin --file-type application/octet-stream

Prints the tool result (with the new attachment ID) as JSON.
The shared MCP client prints HTTP response status and body to stderr with the
API key redacted. On failure exits 1.
"""

from __future__ import annotations

import argparse
import base64
import mimetypes
import sys
from pathlib import Path

sys.path.insert(0, str(next(p for p in Path(__file__).resolve().parents if (p / "kb_mcp.py").is_file())))
import kb_mcp  # noqa: E402


def parse_args(argv: list[str] | None = None) -> argparse.Namespace:
    parser = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    parser.add_argument("skill_id", type=kb_mcp.uuid_argument, help="ID of the skill")
    parser.add_argument("file", type=Path, help="file to attach")
    parser.add_argument("--name", help="attachment name; defaults to the file name")
    parser.add_argument("--file-type", help="content type such as image/png; defaults to a guess from the extension")
    return parser.parse_args(argv)


def add_attachment(args: argparse.Namespace) -> object:
    try:
        data = args.file.read_bytes()
    except OSError as error:
        raise kb_mcp.KbMcpError(f"Cannot read {args.file}: {error.strerror}") from None
    file_type = args.file_type or mimetypes.guess_type(args.file.name)[0] or "application/octet-stream"
    return kb_mcp.call_tool(
        "skill_attachment_add",
        {"skillId": args.skill_id, "name": args.name or args.file.name, "fileType": file_type,
         "content": base64.b64encode(data).decode("ascii")},
    )


if __name__ == "__main__":
    arguments = parse_args()
    kb_mcp.run(lambda: add_attachment(arguments))
