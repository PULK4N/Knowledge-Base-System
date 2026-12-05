#!/usr/bin/env python3
"""Shared client that Knowledge Base scripts use to call MCP tools.

Every call is sent to the Knowledge Base MCP with the agent's KB_API_KEY and
carries the Claude Code or Codex session as sessionId, so the server links the
change to the chat that ran the script. Session lookup uses the first nonblank
value from CLAUDE_CODE_SESSION_ID, CODEX_THREAD_ID, then CODEX_SESSION_ID.

Scripts in subfolders import it with:

    sys.path.insert(0, str(next(p for p in Path(__file__).resolve().parents
                                if (p / "kb_mcp.py").is_file())))
    import kb_mcp
"""

from __future__ import annotations

import argparse
import json
import os
import sys
import urllib.error
import urllib.request
import uuid
from typing import Callable, NoReturn

MCP_URL = "http://localhost:5231/mcp"
PROTOCOL_VERSION = "2025-06-18"
TIMEOUT_SECONDS = 60.0


class KbMcpError(Exception):
    """A failure the script reports in one line before exiting with code 1."""


def call_tool(tool: str, arguments: dict[str, object], *, verbose: bool = False) -> object:
    """Calls one Knowledge Base MCP tool and returns its parsed result.

    sessionId always comes from the first nonblank Claude Code or Codex session
    variable. Raises KbMcpError when settings are missing or the call fails.
    """
    api_key = _required_environment(
        "KB_API_KEY", "KB_API_KEY is not set."
    )
    session_id = _agent_session_id()
    client = _McpSession(api_key, verbose=verbose)
    try:
        client.initialize()
        result = client.request(
            "tools/call",
            {"name": tool, "arguments": {**arguments, "sessionId": session_id}},
        )
    finally:
        client.close()
    return _tool_result(tool, result)


def run(main: Callable[[], object]) -> NoReturn:
    """Runs a script's main: prints its result as JSON and exits 0, or prints
    the KbMcpError message to stderr and exits 1."""
    try:
        result = main()
    except KbMcpError as error:
        print(str(error), file=sys.stderr)
        raise SystemExit(1) from None
    print(json.dumps(result, ensure_ascii=False))
    raise SystemExit(0)


def uuid_argument(value: str) -> str:
    """argparse type for IDs: accepts any UUID spelling, returns it normalized."""
    try:
        return str(uuid.UUID(value))
    except ValueError as error:
        raise argparse.ArgumentTypeError(
            f"Invalid ID '{value}'. Expected a UUID."
        ) from error


def _required_environment(name: str, message: str) -> str:
    value = os.environ.get(name, "").strip()
    if not value:
        raise KbMcpError(message)
    return value


def _agent_session_id() -> str:
    for name in ("CLAUDE_CODE_SESSION_ID", "CODEX_THREAD_ID", "CODEX_SESSION_ID"):
        value = os.environ.get(name, "").strip()
        if value:
            return value
    raise KbMcpError(
        "No agent session ID is set; run the script from Claude Code or Codex "
        "(CLAUDE_CODE_SESSION_ID, CODEX_THREAD_ID, or CODEX_SESSION_ID)."
    )


def _tool_result(tool: str, result: object) -> object:
    if not isinstance(result, dict):
        raise KbMcpError(f"{tool}: unexpected MCP result: {result!r}")
    text = "\n".join(
        item.get("text", "")
        for item in result.get("content", [])
        if isinstance(item, dict) and item.get("type") == "text"
    )
    if result.get("isError"):
        raise KbMcpError(f"{tool} failed: {text}")
    if "structuredContent" in result:
        return result["structuredContent"]
    try:
        return json.loads(text)
    except json.JSONDecodeError:
        return text


class _McpSession:
    """One MCP session over streamable HTTP: handshake, requests, close."""

    def __init__(self, api_key: str, *, verbose: bool = False) -> None:
        self._api_key = api_key
        self._verbose = verbose
        self._session_header: str | None = None
        self._next_id = 1

    def initialize(self) -> None:
        self.request(
            "initialize",
            {
                "protocolVersion": PROTOCOL_VERSION,
                "capabilities": {},
                "clientInfo": {"name": "kb-scripts", "version": "1"},
            },
        )
        self._send({"jsonrpc": "2.0", "method": "notifications/initialized"})

    def request(self, method: str, params: dict[str, object]) -> object:
        request_id = self._next_id
        self._next_id += 1
        body = self._send(
            {"jsonrpc": "2.0", "id": request_id, "method": method, "params": params}
        )
        message = _response_for(request_id, body)
        if "error" in message:
            error = message["error"]
            detail = error.get("message") if isinstance(error, dict) else error
            raise KbMcpError(f"{method} failed: {detail}")
        return message.get("result")

    def close(self) -> None:
        if self._session_header is None:
            return
        request = urllib.request.Request(
            MCP_URL, headers=self._headers(), method="DELETE"
        )
        try:
            urllib.request.urlopen(request, timeout=TIMEOUT_SECONDS).close()
        except (urllib.error.URLError, OSError):
            pass

    def _headers(self) -> dict[str, str]:
        headers = {
            "Authorization": f"Bearer {self._api_key}",
            "Content-Type": "application/json",
            "Accept": "application/json, text/event-stream",
        }
        if self._session_header is not None:
            headers["Mcp-Session-Id"] = self._session_header
        return headers

    def _send(self, payload: dict[str, object]) -> str:
        request = urllib.request.Request(
            MCP_URL,
            data=json.dumps(payload, ensure_ascii=False).encode("utf-8"),
            headers=self._headers(),
            method="POST",
        )
        try:
            with urllib.request.urlopen(request, timeout=TIMEOUT_SECONDS) as response:
                session_header = response.headers.get("Mcp-Session-Id")
                if session_header:
                    self._session_header = session_header
                body = response.read().decode("utf-8")
                self._print_response(payload, response.status, body)
                return body
        except urllib.error.HTTPError as error:
            detail = error.read().decode("utf-8", errors="replace").strip()
            self._print_response(payload, error.code, detail)
            raise KbMcpError(
                self._redact(
                    f"Knowledge Base MCP answered HTTP {error.code} {error.reason}"
                    + (f": {detail}" if detail else ".")
                )
            ) from None
        except (urllib.error.URLError, OSError) as error:
            raise KbMcpError(
                self._redact(
                    f"Knowledge Base MCP is not reachable at {MCP_URL}. "
                    f"{type(error).__name__}: {error}"
                )
            ) from None

    def _redact(self, text: str) -> str:
        return text.replace(self._api_key, "[REDACTED]") if self._api_key else text

    def _print_response(self, payload: dict[str, object], status: int, body: str) -> None:
        if self._verbose or status >= 400:
            print(
                self._redact(
                    f"[KB MCP] {payload.get('method')} at {MCP_URL}: HTTP {status}\n"
                    f"{body or '(empty body)'}"
                ),
                file=sys.stderr,
            )


def _response_for(request_id: int, body: str) -> dict[str, object]:
    """Finds the JSON-RPC answer to request_id in a JSON or SSE response body."""
    candidates: list[str] = []
    stripped = body.strip()
    if stripped.startswith("{") or stripped.startswith("["):
        candidates.append(stripped)
    else:
        candidates.extend(
            line[len("data:"):].strip()
            for line in body.splitlines()
            if line.startswith("data:")
        )
    for candidate in candidates:
        try:
            parsed = json.loads(candidate)
        except json.JSONDecodeError:
            continue
        for message in parsed if isinstance(parsed, list) else [parsed]:
            if isinstance(message, dict) and message.get("id") == request_id:
                return message
    raise KbMcpError(f"Knowledge Base MCP gave no answer to request {request_id}.")
