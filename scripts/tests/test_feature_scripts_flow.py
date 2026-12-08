"""Full-flow test of every feature write script against the local Knowledge Base MCP.

Creates a temporary project and feature and runs every script under
scripts/feature/ on them the way an agent runs them: summary, status and
branches; records; plans with their branches; review notes and reviewers on
the feature and a plan; and the specification. Every step is checked with an
authenticated REST read, and the cleanup removes whatever a failed step leaves
behind. Needs the API on localhost:5231, KB_API_KEY, and a Claude Code or Codex
session.

Run from the repository root:
    python -m unittest -f scripts/tests/test_feature_scripts_flow.py
"""

from __future__ import annotations

import json
import os
import subprocess
import sys
import tempfile
import time
import unittest
import uuid
from pathlib import Path

SCRIPTS_DIRECTORY = Path(__file__).resolve().parents[1]
sys.path.insert(0, str(SCRIPTS_DIRECTORY))

import kb_mcp  # noqa: E402

FEATURE_SCRIPTS = SCRIPTS_DIRECTORY / "feature"
SESSION_VARIABLES = ("CLAUDE_CODE_SESSION_ID", "CODEX_THREAD_ID", "CODEX_SESSION_ID")
EVENTUAL_SECONDS = 15.0


class FeatureScriptsFlowTests(unittest.TestCase):
    def setUp(self) -> None:
        if not os.environ.get("KB_API_KEY", "").strip():
            self.fail("KB_API_KEY must be set to run the full-flow test.")
        if not any(os.environ.get(name, "").strip() for name in SESSION_VARIABLES):
            self.fail("A Claude Code or Codex session must be set to run the full-flow test.")
        directory = tempfile.TemporaryDirectory()
        self.addCleanup(directory.cleanup)
        self.directory = Path(directory.name)
        self.suffix = uuid.uuid4().hex[:10]
        self.files = 0

    def write(self, text: str) -> str:
        self.files += 1
        path = self.directory / f"file-{self.files}.md"
        path.write_text(text, encoding="utf-8")
        return str(path)

    def run_script(self, script: str, *arguments: str) -> dict:
        completed = subprocess.run(
            [sys.executable, str(FEATURE_SCRIPTS / script), *arguments],
            capture_output=True, text=True, encoding="utf-8", timeout=120,
        )
        self.assertEqual(0, completed.returncode, f"{script} failed: {completed.stderr}")
        return json.loads(completed.stdout)

    def remove_quietly(self, tool: str, arguments: dict[str, object]) -> None:
        try:
            kb_mcp.call_tool(tool, arguments)
        except kb_mcp.KbMcpError:
            pass

    def feature(self) -> dict:
        return kb_mcp.rest_get(f"/api/features/{self.feature_id}")

    def plan(self, plan_id: str) -> dict:
        return next(plan for plan in self.feature()["plans"] if plan["id"] == plan_id)

    def eventually(self, check) -> None:
        """Retries a check until it passes or EVENTUAL_SECONDS run out, in case a read lags behind a write."""
        deadline = time.monotonic() + EVENTUAL_SECONDS
        while True:
            try:
                check()
                return
            except (AssertionError, StopIteration, KeyError):
                if time.monotonic() > deadline:
                    raise
                time.sleep(0.5)

    def test_every_feature_script_against_one_feature(self) -> None:
        project = kb_mcp.call_tool("project_create", {
            "projectName": f"kb-scripts flow project {self.suffix}",
            "projectDescription": "Temporary project created by test_feature_scripts_flow.py.",
            "repositoryPaths": [],
        })
        self.addCleanup(self.remove_quietly, "policy_project_delete", {"projectId": project["projectId"]})
        created = self.run_script("add.py", project["projectId"], f"kb-scripts flow feature {self.suffix}",
                                  self.write("Overview.\n"), "--status", "Started")
        self.feature_id = created["featureId"]
        self.addCleanup(self.remove_quietly, "feature_remove", {"featureId": self.feature_id})

        self.check_feature_fields()
        record_id = self.check_records()
        first_plan, second_plan = self.check_plans(record_id)
        self.check_branches(first_plan, second_plan)
        self.check_notes_and_reviewers(first_plan)
        self.check_specification(first_plan, second_plan)

        self.run_script("record/remove.py", self.feature_id, record_id)
        self.run_script("plan/remove.py", self.feature_id, second_plan)
        self.run_script("plan/remove.py", self.feature_id, first_plan)
        self.eventually(lambda: self.assertEqual(([], []), (self.feature()["records"], self.feature()["plans"])))
        self.run_script("remove.py", self.feature_id)
        try:
            self.assertTrue(self.feature()["isDeleted"])
        except kb_mcp.KbMcpError as error:
            self.assertIn("HTTP 404", str(error))

    def check_feature_fields(self) -> None:
        self.eventually(lambda: self.assertEqual(("Overview.\n", "Started"), (self.feature()["summary"], self.feature()["status"])))
        self.run_script("summary/append.py", self.feature_id, self.write("Tail.\n"))
        self.run_script("summary/prepend.py", self.feature_id, self.write("Head.\n"))
        self.eventually(lambda: self.assertEqual("Head.\n\nOverview.\n\nTail.\n", self.feature()["summary"]))

        self.run_script("status/update.py", self.feature_id, "Plan 1 in progress", "--composite-branch", "composite/x")
        self.eventually(lambda: self.assertEqual(("Plan 1 in progress", "composite/x"),
                                                 (self.feature()["status"], self.feature()["compositeBranchName"])))
        self.run_script("composite_branch/set.py", self.feature_id, "composite/y")
        self.eventually(lambda: self.assertEqual("composite/y", self.feature()["compositeBranchName"]))
        self.run_script("composite_branch/set.py", self.feature_id, "--clear")
        self.eventually(lambda: self.assertFalse(self.feature()["compositeBranchName"]))
        self.run_script("branch/set.py", self.feature_id, "feature/flow", "--description", "Flow branch")
        self.eventually(lambda: self.assertEqual(("feature/flow", "Flow branch"),
                                                 (self.feature()["branch"]["name"], self.feature()["branch"]["description"])))

    def check_records(self) -> str:
        record_id = self.run_script("record/add.py", self.feature_id, self.write("First answer.\n"), "--title", "Q&A")["recordId"]

        def record() -> tuple:
            item = next(item for item in self.feature()["records"] if item["id"] == record_id)
            return item["type"], item["title"], item["content"], item["sourceType"], item["sourceReference"]

        self.eventually(lambda: self.assertEqual(("conversation", "Q&A", "First answer.\n", None, ""), record()))
        self.run_script("record/update.py", self.feature_id, record_id, self.write("Second answer.\n"))
        self.run_script("record/update.py", self.feature_id, record_id, "--title", "Final Q&A", "--type", "research",
                        "--source-type", "Code", "--source-reference", "scripts/kb_mcp.py")
        self.run_script("record/append.py", self.feature_id, record_id, self.write("Tail.\n"))
        self.run_script("record/prepend.py", self.feature_id, record_id, self.write("Head.\n"))
        self.eventually(lambda: self.assertEqual(
            ("research", "Final Q&A", "Head.\n\nSecond answer.\n\nTail.\n", "Code", "scripts/kb_mcp.py"), record()))
        return record_id

    def check_plans(self, record_id: str) -> tuple[str, str]:
        first = self.run_script("plan/add.py", self.feature_id, self.write("Plan one.\n"), "--title", "Plan 1",
                                "--branch", "flow/a", "--branch-description", "Base A", "--status", "InProgress",
                                "--record-id", record_id, "--additional-info", "Flow")["planId"]
        second = self.run_script("plan/add.py", self.feature_id, self.write("Plan two.\n"), "--title", "Plan 2",
                                 "--branch", "flow/b", "--previous-plan-id", first)["planId"]

        def fields(plan_id: str) -> tuple:
            plan = self.plan(plan_id)
            return plan["title"], plan["content"], plan["status"], plan["additionalInfo"], plan["recordIds"], plan["previousPlanId"]

        self.eventually(lambda: self.assertEqual(("Plan 1", "Plan one.\n", "InProgress", "Flow", [record_id], None), fields(first)))
        self.eventually(lambda: self.assertEqual(first, self.plan(second)["previousPlanId"]))

        self.run_script("plan/update.py", self.feature_id, first, self.write("Plan one, again.\n"))
        self.run_script("plan/update.py", self.feature_id, first, "--title", "Plan 1b")
        self.run_script("plan/append.py", self.feature_id, first, self.write("Tail.\n"))
        self.run_script("plan/prepend.py", self.feature_id, first, self.write("Head.\n"))
        self.eventually(lambda: self.assertEqual(
            ("Plan 1b", "Head.\n\nPlan one, again.\n\nTail.\n", "InProgress", "Flow", [record_id], None), fields(first)))
        self.run_script("plan/update.py", self.feature_id, first, "--no-records", "--additional-info", "Changed")
        self.eventually(lambda: self.assertEqual(("Changed", []), fields(first)[3:5]))

        self.run_script("plan/status/update.py", self.feature_id, first, "Delayed")
        self.eventually(lambda: self.assertEqual("Delayed", fields(first)[2]))
        self.run_script("plan/previous/set.py", self.feature_id, second)
        self.eventually(lambda: self.assertIsNone(self.plan(second)["previousPlanId"]))
        self.run_script("plan/previous/set.py", self.feature_id, second, first)
        self.eventually(lambda: self.assertEqual(first, self.plan(second)["previousPlanId"]))
        return first, second

    def check_branches(self, first: str, second: str) -> None:
        def branches(plan_id: str) -> list:
            return self.plan(plan_id)["branches"]

        self.run_script("plan/branch/add.py", self.feature_id, first, "flow/a-api", "--parent", "flow/a", "--description", "API")
        self.eventually(lambda: self.assertEqual([("flow/a-api", "API")],
                                                 [(b["name"], b["description"]) for b in branches(first)[0]["subBranches"]]))
        self.run_script("plan/branch/update.py", self.feature_id, first, "flow/a-api", "--new-name", "flow/a-api2")
        self.eventually(lambda: self.assertEqual([("flow/a-api2", "API")],
                                                 [(b["name"], b["description"]) for b in branches(first)[0]["subBranches"]]))
        self.run_script("plan/branch/update.py", self.feature_id, first, "flow/a-api2", "--description", "Changed API")
        self.eventually(lambda: self.assertEqual("Changed API", branches(first)[0]["subBranches"][0]["description"]))

        self.run_script("plan/branch/add.py", self.feature_id, second, "flow/c", "--source", f"{first}:flow/a")
        self.eventually(lambda: self.assertEqual(["flow/b", "flow/c"], sorted(b["name"] for b in branches(second))))
        self.run_script("plan/branch/sources/set.py", self.feature_id, second, "flow/b", "--source", f"{first}:flow/a-api2")
        self.eventually(lambda: self.assertEqual(
            [(first, "flow/a-api2")],
            [(s["planId"], s["branchName"]) for s in next(b for b in branches(second) if b["name"] == "flow/b")["sources"]]))
        self.run_script("plan/branch/sources/set.py", self.feature_id, second, "flow/b", "--default")
        self.eventually(lambda: self.assertEqual([], next(b for b in branches(second) if b["name"] == "flow/b")["sources"]))

        self.run_script("plan/branch/remove.py", self.feature_id, first, "flow/a-api2")
        self.run_script("plan/branch/remove.py", self.feature_id, second, "flow/c")
        self.eventually(lambda: self.assertEqual(([], ["flow/b"]),
                                                 (branches(first)[0]["subBranches"], [b["name"] for b in branches(second)])))

    def check_notes_and_reviewers(self, plan_id: str) -> None:
        # The API trims feature review notes but not plan ones, so trailing newlines are ignored.
        for folder, scope, items in (("review_note", [], lambda: self.feature()["reviewNotes"]),
                                     ("plan/review_note", [plan_id], lambda: self.plan(plan_id)["reviewNotes"])):
            note_id = self.run_script(f"{folder}/add.py", self.feature_id, *scope, self.write("# Note\nFirst.\n"))["reviewNoteId"]

            def note() -> tuple:
                item = next(item for item in items() if item["id"] == note_id)
                return item["title"], item["content"].rstrip("\n")

            self.eventually(lambda: self.assertEqual(("Note", "First."), note()))
            self.run_script(f"{folder}/update.py", self.feature_id, *scope, note_id, self.write("# Better note\nSecond.\n"))
            self.run_script(f"{folder}/update.py", self.feature_id, *scope, note_id, "--title", "Final note")
            self.run_script(f"{folder}/append.py", self.feature_id, *scope, note_id, self.write("Tail.\n"))
            self.run_script(f"{folder}/prepend.py", self.feature_id, *scope, note_id, self.write("Head.\n"))
            self.eventually(lambda: self.assertEqual(("Final note", "Head.\n\nSecond.\n\nTail."), note()))
            self.run_script(f"{folder}/remove.py", self.feature_id, *scope, note_id)
            self.eventually(lambda: self.assertEqual([], items()))

        for folder, scope, items in (("reviewer", [], lambda: self.feature()["reviewers"]),
                                     ("plan/reviewer", [plan_id], lambda: self.plan(plan_id)["reviewers"])):
            reviewer_id = self.run_script(f"{folder}/add.py", self.feature_id, *scope, self.write("# Reviewer\nCheck names.\n"),
                                          "--level", "Easy")["reviewerId"]

            def reviewer() -> tuple:
                item = next(item for item in items() if item["id"] == reviewer_id)
                return item["title"], item["description"].rstrip("\n"), item["reviewLevel"]

            self.eventually(lambda: self.assertEqual(("Reviewer", "Check names.", "Easy"), reviewer()))
            self.run_script(f"{folder}/update.py", self.feature_id, *scope, reviewer_id, "--level", "Heavy", "--title", "Final reviewer")
            self.run_script(f"{folder}/append.py", self.feature_id, *scope, reviewer_id, self.write("Check tests.\n"))
            self.run_script(f"{folder}/prepend.py", self.feature_id, *scope, reviewer_id, self.write("Read the plan.\n"))
            self.eventually(lambda: self.assertEqual(
                ("Final reviewer", "Read the plan.\n\nCheck names.\n\nCheck tests.", "Heavy"), reviewer()))
            self.run_script(f"{folder}/update.py", self.feature_id, *scope, reviewer_id, self.write("# Rewritten\nNew text.\n"))
            self.eventually(lambda: self.assertEqual(("Rewritten", "New text.", "Heavy"), reviewer()))
            self.run_script(f"{folder}/remove.py", self.feature_id, *scope, reviewer_id)
            self.eventually(lambda: self.assertEqual([], items()))

    def check_specification(self, first: str, second: str) -> None:
        def spec(plan_id: str | None = None) -> dict:
            return self.plan(plan_id)["specification"] if plan_id else self.feature()["specification"]

        wide = self.run_script("requirement/add.py", self.feature_id, "Business", "Feature-wide need",
                               "--external-id", "BR7")["items"][0]
        self.eventually(lambda: self.assertEqual([("BR7", "Feature-wide need")],
                                                 [(r["label"], r["description"]) for r in spec()["requirements"]]))
        self.run_script("requirement/remove.py", self.feature_id, wide["id"])
        self.eventually(lambda: self.assertEqual([], spec()["requirements"]))

        plan = ["--plan-id", first]
        requirement = self.run_script("requirement/add.py", self.feature_id, "Functional", "Scripts call the MCP",
                                      "--external-id", "EXT-1", *plan)["items"][0]["id"]
        self.run_script("requirement/update.py", self.feature_id, requirement, "--description", "Scripts use MCP",
                        "--comment", "Means every script", *plan)
        self.eventually(lambda: self.assertEqual([("EXT-1", "Scripts use MCP", "EXT-1", "Means every script")],
                                                 [(r["label"], r["description"], r["externalId"], r["comment"])
                                                  for r in spec(first)["requirements"]]))

        dod = self.run_script("dod/add.py", self.feature_id, "Flow test passes", "--requirement-id", requirement, *plan)["items"][0]["id"]
        self.run_script("dod/update.py", self.feature_id, dod, "--description", "Flow test is green", *plan)
        self.run_script("dod/state/set.py", self.feature_id, "Confirmed", dod, "--description", "Ran it", *plan)

        def dod_item(plan_id: str) -> dict:
            return next(item for item in spec(plan_id)["definitionsOfDone"] if item["id"] == dod)

        self.eventually(lambda: self.assertEqual(("Flow test is green", [requirement], "Confirmed", "Ran it"),
                                                 (dod_item(first)["description"], dod_item(first)["requirementIds"],
                                                  dod_item(first)["state"], dod_item(first)["stateDescription"])))
        self.run_script("dod/update.py", self.feature_id, dod, "--no-requirements", *plan)
        self.eventually(lambda: self.assertEqual([], dod_item(first)["requirementIds"]))
        self.run_script("dod/update.py", self.feature_id, dod, "--requirement-id", requirement, *plan)
        self.eventually(lambda: self.assertEqual([requirement], dod_item(first)["requirementIds"]))

        script = self.run_script("script/add.py", self.feature_id, "tests/flow.py", "--dod-id", dod,
                                 "--snapshot", self.write("print('one')\n"), *plan)["items"][0]["id"]
        self.run_script("script/update.py", self.feature_id, script, "--path", "tests/flow2.py", *plan)

        def script_item(plan_id: str) -> dict:
            return next(item for item in spec(plan_id)["scripts"] if item["id"] == script)

        self.eventually(lambda: self.assertEqual(("tests/flow2.py", [dod]),
                                                 (script_item(first)["path"], script_item(first)["definitionOfDoneIds"])))
        self.run_script("script/snapshot/set.py", self.feature_id, script, self.write("print('two')\n"), *plan)
        snapshot_path = f"/api/features/{self.feature_id}/plans/{first}/scripts/{script}/snapshot"
        self.eventually(lambda: self.assertIn("print('two')", json.dumps(kb_mcp.rest_get(snapshot_path))))
        self.run_script("script/snapshot/set.py", self.feature_id, script, "--clear", *plan)
        self.run_script("script/update.py", self.feature_id, script, "--no-dods", *plan)
        self.eventually(lambda: self.assertEqual([], script_item(first)["definitionOfDoneIds"]))
        self.run_script("script/update.py", self.feature_id, script, "--dod-id", dod, *plan)

        self.run_script("dod/move.py", self.feature_id, first, second, dod)
        self.eventually(lambda: self.assertEqual(([], [dod], [requirement], [script]), (
            spec(first)["definitionsOfDone"], [item["id"] for item in spec(second)["definitionsOfDone"]],
            [item["id"] for item in spec(second)["requirements"]], [item["id"] for item in spec(second)["scripts"]])))

        target = ["--plan-id", second]
        self.run_script("script/remove.py", self.feature_id, script, *target)
        self.run_script("dod/remove.py", self.feature_id, dod, *target)
        self.run_script("requirement/remove.py", self.feature_id, requirement, *target)
        self.eventually(lambda: self.assertEqual(([], [], []), (
            spec(second)["scripts"], spec(second)["definitionsOfDone"], spec(second)["requirements"])))


if __name__ == "__main__":
    unittest.main()
