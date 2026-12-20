from __future__ import annotations

import io
import json
import sys
import unittest
from pathlib import Path
from unittest.mock import patch

sys.path.insert(0, str(Path(__file__).resolve().parents[1]))

import migrate_memory_projects as migration  # noqa: E402


class ProjectMigrationTests(unittest.TestCase):
    def test_pages_through_the_project_endpoint(self) -> None:
        page = {"scanned": 2, "assigned": 1, "alreadySet": 1, "skipped": 0, "failed": 0}
        responses = [io.BytesIO(json.dumps(body).encode()) for body in
                     [dict(page, nextCursor="next"), dict(page, nextCursor=None)]]
        with patch.dict("os.environ", {"KB_API_KEY": "admin"}), \
                patch("sys.argv", ["migrate_memory_projects.py", "--url", "http://kb/", "--batch-size", "2"]), \
                patch("urllib.request.urlopen", side_effect=responses) as send, \
                patch("sys.stdout", new=io.StringIO()) as output:
            status = migration.main()

        self.assertEqual(0, status)
        requests = [call.args[0] for call in send.call_args_list]
        self.assertEqual(["http://kb/api/memory/project-migrations"] * 2, [req.full_url for req in requests])
        self.assertEqual([None, "next"], [json.loads(req.data)["cursor"] for req in requests])
        self.assertEqual(2, json.loads(requests[0].data)["batchSize"])
        self.assertEqual(4, json.loads(output.getvalue().splitlines()[-1])["totals"]["scanned"])


if __name__ == "__main__":
    unittest.main()
