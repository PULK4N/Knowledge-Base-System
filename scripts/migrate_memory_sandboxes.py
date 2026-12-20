"""Assign historical sandbox IDs using the administrator's KB_API_KEY. Safe to rerun."""

from __future__ import annotations

import argparse
import json
import os
import sys
import urllib.request


def migrate(url: str, key: str, batch_size: int, endpoint: str = "/api/memory/sandbox-migrations") -> int:
    cursor = None
    totals = dict.fromkeys(("scanned", "assigned", "alreadySet", "skipped", "failed"), 0)
    while True:
        request = urllib.request.Request(
            url.rstrip("/") + endpoint,
            data=json.dumps({"batchSize": batch_size, "cursor": cursor}).encode("utf-8"),
            headers={"Authorization": f"Bearer {key}", "Content-Type": "application/json"},
            method="POST",
        )
        with urllib.request.urlopen(request, timeout=180) as response:
            page = json.load(response)
        print(json.dumps(page), flush=True)
        for field in totals:
            totals[field] += page[field]
        previous, cursor = cursor, page.get("nextCursor")
        if not cursor:
            break
        if cursor == previous:
            raise ValueError("The migration cursor did not advance.")
    print(json.dumps({"totals": totals}))
    return 1 if totals["failed"] else 0


def main() -> int:
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--url", default="http://localhost:5231")
    parser.add_argument("--batch-size", type=int, default=50)
    args = parser.parse_args()
    key = os.environ.get("KB_API_KEY", "").strip()
    if not key:
        parser.error("Set KB_API_KEY to an administrator session key.")
    if not 1 <= args.batch_size <= 500:
        parser.error("--batch-size must be between 1 and 500.")
    try:
        return migrate(args.url, key, args.batch_size)
    except (OSError, ValueError, KeyError) as error:
        print(f"Sandbox migration stopped. Rerun to resume safely. {error}", file=sys.stderr)
        return 1


if __name__ == "__main__":
    raise SystemExit(main())
