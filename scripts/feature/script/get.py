#!/usr/bin/env python3
"""Gets scripts by ID in one call: path, linked definition-of-done IDs, saved code and its save time (null without a snapshot), and origin."""

import sys
from pathlib import Path

sys.path.insert(0, str(Path(__file__).resolve().parents[2]))
from kb_read import read


if __name__ == "__main__":
    read("feature_script_get", __doc__, ["featureId", "scriptIds"], ["planId"])
