#!/usr/bin/env python3
"""Gets all review notes for a feature."""

import sys
from pathlib import Path

sys.path.insert(0, str(Path(__file__).resolve().parents[2]))
from kb_read import read


if __name__ == "__main__":
    read("feature_review_note_list", __doc__, ["featureId"], ["orderNumber"])
