#!/usr/bin/env python3
"""Gives the next three times of a cron expression in a time zone such as Europe/Belgrade."""

import sys
from pathlib import Path

sys.path.insert(0, str(Path(__file__).resolve().parents[1]))
from kb_read import read


if __name__ == "__main__":
    read("schedule_preview", __doc__, ["cron", "timeZone"], [])
