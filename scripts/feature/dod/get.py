#!/usr/bin/env python3
"""Gets definitions of done by ID in one call: label, description, linked requirement IDs, state with its description and check time, and origin."""

import sys
from pathlib import Path

sys.path.insert(0, str(Path(__file__).resolve().parents[2]))
from kb_read import read


if __name__ == "__main__":
    read("feature_dod_get", __doc__, ["featureId", "definitionOfDoneIds"], ["planId"])
