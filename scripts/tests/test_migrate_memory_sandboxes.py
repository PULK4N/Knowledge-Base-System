from __future__ import annotations

import io
import json
import sys
import unittest
from pathlib import Path
from unittest.mock import patch

sys.path.insert(0, str(Path(__file__).resolve().parents[1]))

import migrate_memory_sandboxes as migration  # noqa: E402


class MigrationTests(unittest.TestCase):
    def test_follows_the_cursor_and_reports_partial_failures(self) -> None:
        for failed in (0, 1):
            with self.subTest(failed=failed):
                page = {"scanned": 1, "assigned": 1, "alreadySet": 0, "skipped": 0, "failed": 0}
                second = dict(page, failed=failed, assigned=1 - failed)
                responses = [io.BytesIO(json.dumps(body).encode()) for body in
                             [dict(page, nextCursor="next"), dict(second, nextCursor=None)]]
                with patch("urllib.request.urlopen", side_effect=responses) as send, patch("sys.stdout", new=io.StringIO()) as output:
                    status = migration.migrate("http://kb/", "admin", 1)
                self.assertEqual(failed, status)
                requests = [call.args[0] for call in send.call_args_list]
                self.assertEqual([None, "next"], [json.loads(req.data)["cursor"] for req in requests])
                self.assertEqual("http://kb/api/memory/sandbox-migrations", requests[0].full_url)
                self.assertEqual("Bearer admin", requests[0].get_header("Authorization"))
                self.assertEqual(2, json.loads(output.getvalue().splitlines()[-1])["totals"]["scanned"])
