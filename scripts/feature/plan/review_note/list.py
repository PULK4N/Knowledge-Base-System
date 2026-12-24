#!/usr/bin/env python3
"""Gets a plan's own review notes."""

import sys
from pathlib import Path

sys.path.insert(0, str(Path(__file__).resolve().parents[3]))
from kb_read import read


if __name__ == "__main__":
    read("feature_plan_review_note_list", __doc__, ["featureId", "planId"], [])
