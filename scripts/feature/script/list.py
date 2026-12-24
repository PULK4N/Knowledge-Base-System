#!/usr/bin/env python3
"""Lists scripts of the feature, or of a plan with planId: ID, path, and warnings about missing links."""

import sys
from pathlib import Path

sys.path.insert(0, str(Path(__file__).resolve().parents[2]))
from kb_read import read


if __name__ == "__main__":
    read("feature_script_list", __doc__, ["featureId"], ["planId"])
