"""Give sessions without a project the project of the mapped repository their hooks ran in.

Uses the administrator's KB_API_KEY. Run it after migrate_memory_sandboxes.py, so sandbox
sessions get their sandbox and project together. Safe to rerun: sessions that already have a
project are skipped.

    python scripts/migrate_memory_projects.py [--url http://localhost:5231] [--batch-size 50]
"""

from __future__ import annotations

import argparse
import os
import sys
from pathlib import Path

sys.path.insert(0, str(Path(__file__).resolve().parent))

from migrate_memory_sandboxes import migrate  # noqa: E402

ENDPOINT = "/api/memory/project-migrations"


def main() -> int:
    parser = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    parser.add_argument("--url", default="http://localhost:5231")
    parser.add_argument("--batch-size", type=int, default=50)
    args = parser.parse_args()
    key = os.environ.get("KB_API_KEY", "").strip()
    if not key:
        parser.error("Set KB_API_KEY to an administrator session key.")
    if not 1 <= args.batch_size <= 500:
        parser.error("--batch-size must be between 1 and 500.")
    try:
        return migrate(args.url, key, args.batch_size, ENDPOINT)
    except (OSError, ValueError, KeyError) as error:
        print(f"Project migration stopped. Rerun to resume safely. {error}", file=sys.stderr)
        return 1


if __name__ == "__main__":
    raise SystemExit(main())
