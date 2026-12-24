from __future__ import annotations

import contextlib
import io
import sys
import unittest
import urllib.error
from pathlib import Path
from unittest.mock import MagicMock, patch

sys.path.insert(0, str(Path(__file__).resolve().parents[1]))

import kb_mcp  # noqa: E402


class McpDiagnosticsTests(unittest.TestCase):
    @patch.dict(kb_mcp.os.environ, {"KB_MCP_DEBUG": ""})
    def test_successful_response_is_not_echoed_by_default(self):
        response = MagicMock()
        response.__enter__.return_value = response
        response.read.return_value = b'{"result":"once"}'
        with patch.object(kb_mcp.urllib.request, "urlopen", return_value=response), \
                contextlib.redirect_stderr(io.StringIO()) as stderr:
            body = kb_mcp._McpSession("test-key")._send({"method": "tools/call"})
        self.assertIn("once", body)
        self.assertEqual("", stderr.getvalue())

    @patch.dict(kb_mcp.os.environ, {"KB_MCP_DEBUG": "1"})
    def test_response_keeps_body_and_redacts_key_on_stderr(self) -> None:
        response = MagicMock()
        response.__enter__.return_value = response
        response.status = 200
        response.read.return_value = b'{"result":"test-key"}'
        stdout, stderr = io.StringIO(), io.StringIO()
        with patch.object(kb_mcp.urllib.request, "urlopen", return_value=response), \
                contextlib.redirect_stdout(stdout), contextlib.redirect_stderr(stderr):
            body = kb_mcp._McpSession("test-key")._send({"method": "initialize"})
        self.assertEqual('{"result":"test-key"}', body)
        self.assertEqual("", stdout.getvalue())
        self.assertNotIn("test-key", stderr.getvalue())
        self.assertIn("initialize", stderr.getvalue())
        self.assertIn("HTTP 200", stderr.getvalue())
        self.assertIn('{"result":"[REDACTED]"}', stderr.getvalue())

    def test_http_error_includes_response_without_exposing_key(self) -> None:
        for status, body in ((401, b"Rejected test-key"), (500, b"")):
            with self.subTest(status=status):
                error = urllib.error.HTTPError(
                    kb_mcp.MCP_URL, status, "Request failed", {}, io.BytesIO(body)
                )
                stdout, stderr = io.StringIO(), io.StringIO()
                with patch.object(kb_mcp.urllib.request, "urlopen", side_effect=error), \
                        contextlib.redirect_stdout(stdout), contextlib.redirect_stderr(stderr), \
                        self.assertRaises(kb_mcp.KbMcpError) as caught:
                    kb_mcp._McpSession("test-key")._send({"method": "initialize"})
                self.assertEqual("", stdout.getvalue())
                self.assertIn(f"HTTP {status}", str(caught.exception))
                self.assertIn(f"HTTP {status}", stderr.getvalue())
                self.assertIn("initialize", stderr.getvalue())
                self.assertIn(
                    "Rejected [REDACTED]" if body else "(empty body)", stderr.getvalue()
                )
                self.assertNotIn("test-key", str(caught.exception) + stderr.getvalue())

    def test_connection_error_reports_underlying_cause_without_a_response(self) -> None:
        error = urllib.error.URLError(PermissionError(1, "Operation not permitted"))
        stderr = io.StringIO()
        with patch.object(kb_mcp.urllib.request, "urlopen", side_effect=error), \
                contextlib.redirect_stderr(stderr), self.assertRaises(kb_mcp.KbMcpError) as caught:
            kb_mcp._McpSession("test-key")._send({"method": "initialize"})
        self.assertIn("URLError", str(caught.exception))
        self.assertIn("Operation not permitted", str(caught.exception))
        self.assertEqual("", stderr.getvalue())


if __name__ == "__main__":
    unittest.main()
