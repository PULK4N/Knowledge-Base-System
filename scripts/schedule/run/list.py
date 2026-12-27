#!/usr/bin/env python3
"""Lists a schedule's runs, newest first: the task each one started, or why it was skipped."""

import sys
from pathlib import Path

sys.path.insert(0, str(Path(__file__).resolve().parents[2]))
from kb_read import read


if __name__ == "__main__":
    read("schedule_run_list", __doc__, ["scheduleId"], ["page", "pageSize"])
