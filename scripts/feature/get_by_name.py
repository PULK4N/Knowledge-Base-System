#!/usr/bin/env python3
"""Gets an active feature summary by its exact case-insensitive name."""

import sys
from pathlib import Path

sys.path.insert(0, str(Path(__file__).resolve().parents[1]))
from kb_read import read


if __name__ == "__main__":
    read("feature_get_by_name", __doc__, ["name"], [])
