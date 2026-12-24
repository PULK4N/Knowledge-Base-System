#!/usr/bin/env python3
"""Gets all feature reviewers with their title, Markdown description and review level."""

import sys
from pathlib import Path

sys.path.insert(0, str(Path(__file__).resolve().parents[2]))
from kb_read import read


if __name__ == "__main__":
    read("feature_reviewer_list", __doc__, ["featureId"], ["orderNumber"])
