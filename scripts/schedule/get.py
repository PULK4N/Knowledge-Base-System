#!/usr/bin/env python3
"""Gets one schedule with its steps, revision, next times and last run."""

import sys
from pathlib import Path

sys.path.insert(0, str(Path(__file__).resolve().parents[1]))
from kb_read import read


if __name__ == "__main__":
    read("schedule_get", __doc__, ["scheduleId"], [])
