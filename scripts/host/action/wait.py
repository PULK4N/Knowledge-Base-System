#!/usr/bin/env python3
"""Wait for the result of a host action requested with host/action/request.py.

Calls GET /api/sandbox/requests/<requestId>/wait with KB_API_KEY. The call
blocks until the request completes or the Default Wait Time in the Knowledge
Base settings runs out; the caller cannot choose the wait. For agents outside a
sandbox container, which get no result message in their thread.

Examples:
    python scripts/host/action/wait.py 0193a1b2-c3d4-7e5f-8a9b-0c1d2e3f4a5b

Prints the rendered result message and exits 0 when the request completed.
Prints "still running (<status>), run wait again" and exits 2 when the wait
time ran out first. On failure (unknown request, API not reachable, no key)
prints the reason to stderr and exits 1.
"""

from __future__ import annotations

import argparse
import sys
from pathlib import Path

sys.path.insert(0, str(next(p for p in Path(__file__).resolve().parents if (p / "kb_mcp.py").is_file())))
import kb_mcp  # noqa: E402

# The longest Default Wait Time the settings allow (1440 minutes), plus a margin for the answer.
TIMEOUT_SECONDS = 1440 * 60 + 120
STILL_RUNNING_EXIT_CODE = 2


def parse_args(argv: list[str] | None = None) -> argparse.Namespace:
    parser = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    parser.add_argument("request_id", type=kb_mcp.uuid_argument, help="the request ID host_action_request returned")
    return parser.parse_args(argv)


def wait(args: argparse.Namespace) -> tuple[str, int]:
    """The text to print and the exit code."""
    result = kb_mcp.rest_get(f"/api/sandbox/requests/{args.request_id}/wait", timeout_seconds=TIMEOUT_SECONDS)
    if not isinstance(result, dict):
        raise kb_mcp.KbMcpError("The Knowledge Base answered the wait with something that is not a JSON object.")
    if result.get("completed") is True:
        return str(result.get("message") or ""), 0
    return f"still running ({result.get('status')}), run wait again", STILL_RUNNING_EXIT_CODE


def main() -> int:
    arguments = parse_args()
    try:
        text, exit_code = wait(arguments)
    except kb_mcp.KbMcpError as error:
        print(str(error), file=sys.stderr)
        return 1
    print(text)
    return exit_code


if __name__ == "__main__":
    sys.exit(main())
