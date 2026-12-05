#!/usr/bin/env python3
"""Remove a feature (its event history is kept).

Calls the Knowledge Base MCP tool feature_remove.

Example:
    python scripts/feature/remove.py <featureId>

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
    parser.add_argument("feature_id", type=kb_mcp.uuid_argument, help="ID of the feature")
    return parser.parse_args(argv)


def remove(args: argparse.Namespace) -> object:
    return kb_mcp.call_tool("feature_remove", {"featureId": args.feature_id})


if __name__ == "__main__":
    arguments = parse_args()
    kb_mcp.run(lambda: remove(arguments))
