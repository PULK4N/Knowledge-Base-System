#!/usr/bin/env python3
"""Gets one feature plan with its content by feature ID and plan ID, plus the ID, title, and type of each record it links; load those records with feature_record_get when needed."""

import sys
from pathlib import Path

sys.path.insert(0, str(Path(__file__).resolve().parents[2]))
from kb_read import read


if __name__ == "__main__":
    read("feature_plan_get", __doc__, ["featureId", "planId"], ["orderNumber"])
