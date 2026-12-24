#!/usr/bin/env python3
"""Lists requirements of the feature, or of a plan with planId: ID, label such as FR-3, type, the first line of the description, and warnings about missing links."""

import sys
from pathlib import Path

sys.path.insert(0, str(Path(__file__).resolve().parents[2]))
from kb_read import read


if __name__ == "__main__":
    read("feature_requirement_list", __doc__, ["featureId"], ["planId"])
