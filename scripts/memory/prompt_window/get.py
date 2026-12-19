#!/usr/bin/env python3
"""Print the prompts around one prompt of a chat memory, such as a memory_search hit.

Calls the Knowledge Base MCP tool memory_prompt_window_get. Without --prompt-id the
anchor is the latest prompt. Prompts nearest the anchor are kept first when the text
goes over --max-tokens. --include-progress-comments adds the agent's progress comments.

Examples:
    python scripts/memory/prompt_window/get.py <memoryId> --prompt-id <promptId> --before 2 --after 2
    python scripts/memory/prompt_window/get.py <memoryId> --include-progress-comments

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
    parser.add_argument("memory_id", type=kb_mcp.uuid_argument, help="ID of the memory")
    parser.add_argument("--prompt-id", type=kb_mcp.uuid_argument, help="anchor prompt (default the latest prompt)")
    parser.add_argument("--before", type=int, default=1, help="prompts before the anchor, 0 to 10 (default 1)")
    parser.add_argument("--after", type=int, default=1, help="prompts after the anchor, 0 to 10 (default 1)")
    parser.add_argument("--max-tokens", type=int, default=2000, help="approximate token budget, 128 to 4000 (default 2000)")
    parser.add_argument("--include-progress-comments", action="store_true", help="also return the agent's progress comments")
    return parser.parse_args(argv)


def get(args: argparse.Namespace) -> object:
    return kb_mcp.call_tool("memory_prompt_window_get", {
        "memoryId": args.memory_id,
        "promptId": args.prompt_id,
        "before": args.before,
        "after": args.after,
        "maxTokens": args.max_tokens,
        "includeProgressComments": args.include_progress_comments,
    })


if __name__ == "__main__":
    arguments = parse_args()
    kb_mcp.run(lambda: get(arguments))
