#!/usr/bin/env python3
"""Lists schedules without their steps, last changed first. Status is Enabled, Paused, Cancelled or Finished."""

import sys
from pathlib import Path

sys.path.insert(0, str(Path(__file__).resolve().parents[1]))
from kb_read import read


if __name__ == "__main__":
    read("schedule_list", __doc__, [], ["projectId", "status", "search", "page", "pageSize"])
