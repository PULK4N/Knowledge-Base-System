#!/usr/bin/env python3
"""Gets requirements by ID in one call: label, type, number, description, externalId, source, comment and, for feature copies, the origin plan and item ID."""

import sys
from pathlib import Path

sys.path.insert(0, str(Path(__file__).resolve().parents[2]))
from kb_read import read


if __name__ == "__main__":
    read("feature_requirement_get", __doc__, ["featureId", "requirementIds"], ["planId"])
