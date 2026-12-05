#!/usr/bin/env python3
"""Replace the project's mapping from review level to model and reasoning.

Calls the Knowledge Base MCP tool project_review_level_models_set. Each --level
is LEVEL=MODEL:REASONING with LEVEL one of Easy, Medium, Heavy. The levels
given replace the whole mapping; levels left out have no model. --clear
removes every level.

Examples:
    python scripts/project/review_level_models/set.py <projectId> --level Easy=gpt-6-luna:low --level Heavy=gpt-6.1-sol:high
    python scripts/project/review_level_models/set.py <projectId> --clear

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
    parser.add_argument("--level", dest="levels", action="append", default=[], metavar="LEVEL=MODEL:REASONING",
                        help="model and reasoning for one review level; repeat for more")
    parser.add_argument("--clear", action="store_true", help="remove every level")
    return parser.parse_args(argv)


def level_models(levels: list[str], clear: bool) -> dict[str, dict[str, str]]:
    if clear == bool(levels):
        raise kb_mcp.KbMcpError("Pass either --level entries or --clear.")
    result: dict[str, dict[str, str]] = {}
    for item in levels:
        level, _, setting = item.partition("=")
        model, _, reasoning = setting.partition(":")
        if level not in ["Easy", "Medium", "Heavy"] or not model.strip() or not reasoning.strip():
            raise kb_mcp.KbMcpError(f"--level must be LEVEL=MODEL:REASONING with LEVEL Easy, Medium or Heavy, got '{item}'.")
        result[level] = {"model": model.strip(), "reasoning": reasoning.strip()}
    return result


def set_models(args: argparse.Namespace) -> object:
    return kb_mcp.call_tool("project_review_level_models_set", {
        "projectId": args.project_id, "levelModels": level_models(args.levels, args.clear),
    })


if __name__ == "__main__":
    arguments = parse_args()
    kb_mcp.run(lambda: set_models(arguments))
