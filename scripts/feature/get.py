#!/usr/bin/env python3
"""Get a feature overview, branch information, plan summaries and record IDs. Use the plan and record scripts for content."""

import sys
from pathlib import Path

sys.path.insert(0, str(Path(__file__).resolve().parents[1]))
from kb_read import read


if __name__ == "__main__":
    read("feature_get", __doc__, ["featureId"], ["orderNumber"])
