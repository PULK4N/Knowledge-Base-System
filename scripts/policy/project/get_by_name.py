#!/usr/bin/env python3
"""Gets an active policy project summary by its exact case-insensitive name."""

import sys
from pathlib import Path

sys.path.insert(0, str(Path(__file__).resolve().parents[2]))
from kb_read import read


if __name__ == "__main__":
    read("policy_project_get_by_name", __doc__, ["name"], [])
