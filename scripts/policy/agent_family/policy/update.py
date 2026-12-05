#!/usr/bin/env python3
"""Change a agent family policy's title or description; keep what is not given.

Calls the Knowledge Base MCP tool policy_agent_family_policy_update. With a policy file, the
title and description come from it; --title overrides the title. Whatever is
not given keeps its current value, read from the Knowledge Base first.
The policy file's first `# ` line is the title; the rest is the description.

Examples:
    python scripts/policy/agent_family/policy/update.py claude <policyId> policy.md
    python scripts/policy/agent_family/policy/update.py claude <policyId> --title "New title"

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
    parser.add_argument("markdown_file", type=Path, nargs="?", help="optional UTF-8 policy file with the new title and description")
    parser.add_argument("--title", help="new title")
    return parser.parse_args(argv)


def current_policy(args: argparse.Namespace) -> dict:
    return kb_mcp.rest_get(f"/api/policies/agent-families/{kb_mcp.path_segment(args.agent_family_name)}/policies/{args.policy_id}")


def update_policy(args: argparse.Namespace) -> object:
    if args.markdown_file is None and args.title is None:
        raise kb_mcp.KbMcpError("Nothing to change: pass a policy file or --title.")
    current = current_policy(args)
    title, description = current["title"], current["description"]
    if args.markdown_file is not None:
        title, description = kb_mcp.read_policy_file(args.markdown_file)
    return kb_mcp.call_tool(
        "policy_agent_family_policy_update",
        {"agentFamilyName": args.agent_family_name, "policyId": args.policy_id, "title": (args.title or title).strip(), "description": description},
    )


if __name__ == "__main__":
    arguments = parse_args()
    kb_mcp.run(lambda: update_policy(arguments))
