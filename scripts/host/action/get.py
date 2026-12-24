#!/usr/bin/env python3
"""Gets one host action you may run: its name, full description and the JSON Schema of its arguments."""

import sys
from pathlib import Path

sys.path.insert(0, str(Path(__file__).resolve().parents[2]))
from kb_read import read


if __name__ == "__main__":
    read("host_action_get", __doc__, ["action"], [])
