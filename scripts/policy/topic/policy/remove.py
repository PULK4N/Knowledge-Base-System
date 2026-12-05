#!/usr/bin/env python3
"""Remove a topic policy.

Calls the Knowledge Base MCP tool policy_topic_policy_remove.

Example:
    python scripts/policy/topic/policy/remove.py ".NET development" <policyId>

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
    parser.add_argument("topic_name", help="name of the topic, e.g. .NET development")
    parser.add_argument("policy_id", type=kb_mcp.uuid_argument, help="ID of the policy")
    return parser.parse_args(argv)


def remove_policy(args: argparse.Namespace) -> object:
    return kb_mcp.call_tool("policy_topic_policy_remove", {"topicName": args.topic_name, "policyId": args.policy_id})


if __name__ == "__main__":
    arguments = parse_args()
    kb_mcp.run(lambda: remove_policy(arguments))
