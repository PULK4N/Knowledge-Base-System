#!/usr/bin/env python3
"""Change the description of a agent family.

Calls the Knowledge Base MCP tool policy_agent_family_update.

Example:
    python scripts/policy/agent_family/update.py claude --description "Shared policies for ..."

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
    parser.add_argument("agent_family_name", help="name of the agent family")
    parser.add_argument("--description", required=True, help="short description of the agent family")
    return parser.parse_args(argv)


def update(args: argparse.Namespace) -> object:
    return kb_mcp.call_tool("policy_agent_family_update", {"agentFamilyName": args.agent_family_name, "description": args.description})


if __name__ == "__main__":
    arguments = parse_args()
    kb_mcp.run(lambda: update(arguments))
