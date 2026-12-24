#!/usr/bin/env python3
"""Gets every record of a feature with its content, newest first."""

import sys
from pathlib import Path

sys.path.insert(0, str(Path(__file__).resolve().parents[2]))
from kb_read import read


if __name__ == "__main__":
    read("feature_record_list", __doc__, ["featureId"], ["orderNumber", "type"])
