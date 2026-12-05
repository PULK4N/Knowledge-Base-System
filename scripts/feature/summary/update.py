#!/usr/bin/env python3
"""Replace a feature's overview with the unchanged content of a UTF-8 Markdown file.

Calls the Knowledge Base MCP tool feature_summary_update. The file's content is
sent as it is and never passes through the agent's context. Needs KB_API_KEY and
must run from Claude Code or Codex. Session lookup uses the first nonblank value
from CLAUDE_CODE_SESSION_ID, CODEX_THREAD_ID, then CODEX_SESSION_ID.

Example:
    python scripts/feature/summary/update.py <featureId> overview.md

Prints the tool result as JSON. On failure prints one line to stderr and exits 1.
Use --verbose to also print HTTP response status and body to stderr.
HTTP failure status and body are always printed, even without --verbose.
"""

from __future__ import annotations

import argparse
import sys
from pathlib import Path

sys.path.insert(0, str(next(p for p in Path(__file__).resolve().parents if (p / "kb_mcp.py").is_file())))
import kb_mcp  # noqa: E402


def parse_args(argv: list[str] | None = None) -> argparse.Namespace:
    parser = argparse.ArgumentParser(
        description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter
    )
    parser.add_argument("feature_id", type=kb_mcp.uuid_argument, help="ID of the feature to update")
    parser.add_argument("markdown_file", type=Path, help="UTF-8 Markdown file with the new overview")
    parser.add_argument(
        "--verbose", action="store_true",
        help="Print MCP HTTP response status and body to stderr (API key redacted)",
    )
    return parser.parse_args(argv)


def update_summary(args: argparse.Namespace) -> object:
    try:
        summary = args.markdown_file.read_text(encoding="utf-8")
    except OSError as error:
        raise kb_mcp.KbMcpError(f"Cannot read {args.markdown_file}: {error.strerror}") from None
    return kb_mcp.call_tool(
        "feature_summary_update",
        {"featureId": args.feature_id, "summary": summary},
        verbose=args.verbose,
    )


if __name__ == "__main__":
    arguments = parse_args()
    kb_mcp.run(lambda: update_summary(arguments))
