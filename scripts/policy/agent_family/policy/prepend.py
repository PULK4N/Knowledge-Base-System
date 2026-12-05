#!/usr/bin/env python3
"""Add the text of a UTF-8 file to the start of a agent family policy's description.

Reads the policy from the Knowledge Base, puts the file's text at the start
with exactly one blank line between them, and saves it with the MCP tool
policy_agent_family_policy_update. The title stays as it is.

Example:
    python scripts/policy/agent_family/policy/prepend.py claude <policyId> intro.md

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
    parser.add_argument("agent_family_name", help="name of the agent family, e.g. claude")
    parser.add_argument("policy_id", type=kb_mcp.uuid_argument, help="ID of the policy")
    parser.add_argument("markdown_file", type=Path, help="UTF-8 file whose text is added")
    return parser.parse_args(argv)


def current_policy(args: argparse.Namespace) -> dict:
    return kb_mcp.rest_get(f"/api/policies/agent-families/{kb_mcp.path_segment(args.agent_family_name)}/policies/{args.policy_id}")


def prepend_policy(args: argparse.Namespace) -> object:
    addition = kb_mcp.read_text(args.markdown_file)
    current = current_policy(args)
    return kb_mcp.call_tool(
        "policy_agent_family_policy_update",
        {"agentFamilyName": args.agent_family_name, "policyId": args.policy_id, "title": current["title"], "description": kb_mcp.join_texts(addition, current["description"])},
    )


if __name__ == "__main__":
    arguments = parse_args()
    kb_mcp.run(lambda: prepend_policy(arguments))
