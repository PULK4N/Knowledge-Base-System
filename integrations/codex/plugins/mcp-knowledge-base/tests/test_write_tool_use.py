import importlib.util
import json
import os
import re
import sys
import tempfile
import unittest
from pathlib import Path
from unittest import mock


SCRIPT = Path(__file__).parents[1] / "hooks" / "write_tool_use.py"
HOOKS_DIRECTORY = SCRIPT.parent
sys.path.insert(0, str(HOOKS_DIRECTORY))
SPEC = importlib.util.spec_from_file_location("write_tool_use", SCRIPT)
write_tool_use = importlib.util.module_from_spec(SPEC)
assert SPEC.loader is not None
SPEC.loader.exec_module(write_tool_use)


SESSION_ID = "019fb72e-e0c3-7452-b32b-5bbf65433c98"
TURN_ID = "019fb72e-e3c3-7093-a89d-050d309ca4ac"
TOOL_PREFIX = "mcp__mcp_knowledge_base__"

API_MODULES = SCRIPT.parents[5] / "API" / "DomainsModules"
READ_TOOLS = {
    "feature_get",
    "feature_get_by_name",
    "feature_list",
    "feature_plan_get",
    "feature_record_search",
    "feature_script_get",
    "memory_search_by_time",
    "policy_project_get_by_name",
    "skill_reference_get",
}
MUTATION_TOOLS = {
    "feature_dod_add",
    "feature_plan_reviewer_add",
    "feature_requirement_add",
    "feature_script_snapshot_set",
    "memory_summary_add",
    "policy_general_add",
    "project_create",
    "skill_add",
}


def knowledge_base_tools():
    return {
        name
        for source in API_MODULES.glob("*/MCP/*McpFunctions.cs")
        for name in re.findall(
            r'^\s*"([a-z]+(?:_[a-z]+)+)",\s*$',
            source.read_text(encoding="utf-8"),
            re.MULTILINE,
        )
    }


class WriteToolUseTests(unittest.TestCase):
    def test_delegations_inject_context_and_use_one_interrupt_hook(self):
        hooks = json.loads((HOOKS_DIRECTORY / "hooks.json").read_text())["hooks"]["PostToolUse"]
        for tool in ("agent_spawn", "agent_send", "task_note_add", "task_notes_read"):
            with self.subTest(tool=tool):
                name = TOOL_PREFIX + tool
                event = self.event(hook_event_name="PreToolUse", tool_name=name, tool_input={})
                updated = write_tool_use.process_hook(event)["hookSpecificOutput"]["updatedInput"]
                expected = {"sessionId": SESSION_ID}
                if tool == "agent_spawn":
                    expected["turnId"] = TURN_ID
                self.assertEqual(expected, updated)
                stops = [entry for entry in hooks if re.search(entry.get("matcher", ""), name)
                         and "interrupt_host_action.py" in entry["hooks"][0]["command"]]
                self.assertEqual(1 if tool.startswith("agent_") else 0, len(stops))

    def test_host_action_reads_get_only_the_repository_path(self):
        with tempfile.TemporaryDirectory() as folder:
            for tool in write_tool_use.HOST_ACTION_READ_TOOLS:
                with self.subTest(tool=tool), mock.patch.dict(os.environ, {"KB_REPOSITORY_PATH": "/host/repo"}):
                    output = write_tool_use.process_hook(self.event(hook_event_name="PreToolUse", tool_name=TOOL_PREFIX + tool, tool_input={"action": "build"}, cwd=folder))

                    self.assertEqual(
                        {
                            "hookSpecificOutput": {
                                "hookEventName": "PreToolUse",
                                "permissionDecision": "allow",
                                "updatedInput": {"action": "build", "repositoryPath": "/host/repo"},
                            }
                        },
                        output,
                    )

    def test_host_action_requests_get_the_repository_path(self):
        with tempfile.TemporaryDirectory() as folder:
            for override in (None, "/host/repo"):
                with self.subTest(override=override):
                    environment = {"KB_REPOSITORY_PATH": override or ""}
                    with mock.patch.dict(os.environ, environment):
                        output = write_tool_use.process_hook(self.event(hook_event_name="PreToolUse", tool_name=TOOL_PREFIX + "host_action_request", tool_input={"action": "build"}, cwd=folder))

                    updated = output["hookSpecificOutput"]["updatedInput"]
                    self.assertEqual("build", updated["action"])
                    self.assertEqual(SESSION_ID, updated["sessionId"])
                    self.assertEqual(override or os.path.normpath(folder), updated["repositoryPath"])

    def test_pre_tool_use_adds_the_session_to_every_knowledge_base_mutation(self):
        hooks = json.loads((HOOKS_DIRECTORY / "hooks.json").read_text(encoding="utf-8"))
        matcher = hooks["hooks"]["PreToolUse"][0]["matcher"]
        tools = knowledge_base_tools()
        reads = {tool for tool in tools if tool.endswith(write_tool_use.READ_TOOL_SUFFIXES)}
        mutations = tools - reads
        self.assertTrue("knowledge_search".endswith(write_tool_use.READ_TOOL_SUFFIXES))
        self.assertLessEqual(READ_TOOLS, reads)
        self.assertLessEqual(MUTATION_TOOLS, mutations)
        for tool in mutations:
            with self.subTest(tool=tool):
                event = self.event(
                    hook_event_name="PreToolUse",
                    tool_name=TOOL_PREFIX + tool,
                    tool_input={"title": "example", "sessionId": "stale"},
                )
                self.assertIsNotNone(re.search(matcher, event["tool_name"]))
                result = write_tool_use.process_hook(event)["hookSpecificOutput"]
                self.assertEqual("allow", result["permissionDecision"])
                self.assertEqual(SESSION_ID, result["updatedInput"]["sessionId"])
                self.assertEqual("example", result["updatedInput"]["title"])
                self.assertEqual("stale", event["tool_input"]["sessionId"])
        for tool in reads:
            with self.subTest(read=tool):
                name = TOOL_PREFIX + tool
                self.assertIsNotNone(re.search(matcher, name))
                self.assertIsNone(write_tool_use.process_hook({"hook_event_name": "PreToolUse", "tool_name": name}))
        for tool in ("Bash", "skill_add", "mcp__claude_ai_Claude_Docs__update"):
            with self.subTest(other=tool):
                self.assertIsNone(re.search(matcher, tool))
                self.assertIsNone(write_tool_use.process_hook({"hook_event_name": "PreToolUse", "tool_name": tool}))

    def test_tool_use_hook_url_uses_knowledge_base_override(self):
        with mock.patch.dict(
            write_tool_use.os.environ,
            {
                "MCP_KNOWLEDGE_BASE_TOOL_USE_HOOK_URL": (
                    "http://knowledge-base/tool-calls"
                )
            },
            clear=True,
        ):
            self.assertEqual(
                "http://knowledge-base/tool-calls",
                write_tool_use._tool_use_hook_url(),
            )

    def test_tool_use_hook_url_uses_knowledge_base_mcp_url(self):
        with mock.patch.dict(
            write_tool_use.os.environ,
            {"MCP_KNOWLEDGE_BASE_URL": "http://knowledge-base/mcp"},
            clear=True,
        ):
            self.assertEqual(
                "http://knowledge-base/api/memory/codex/tool-calls",
                write_tool_use._tool_use_hook_url(),
            )

    def test_post_tool_use_queues_input_and_response(self):
        with tempfile.TemporaryDirectory() as data:
            queue = write_tool_use.MemoryHookQueue(Path(data))
            starts = []
            event = self.event(
                tool_name="Bash",
                tool_input={"command": "dotnet test"},
                tool_response={"output": "Passed", "exit_code": 0},
            )

            output = write_tool_use.process_hook(
                event,
                queue=queue,
                worker_starter=lambda: starts.append(True),
            )

            self.assertIsNone(output)
            self.assertEqual([True], starts)
            queued = list(Path(data).glob("*.json"))
            self.assertEqual(1, len(queued))
            self.assertEqual(event, json.loads(queued[0].read_text(encoding="utf-8")))

    def test_either_worker_routes_a_mixed_queue_and_retries_failed_tool_calls(self):
        import write_memory

        for worker in (write_memory, write_tool_use):
            with self.subTest(worker=worker.__name__), tempfile.TemporaryDirectory() as data:
                queue = write_memory.MemoryHookQueue(Path(data) / "memory-queue")
                events = [
                    self.event(hook_event_name="UserPromptSubmit", prompt="Hello"),
                    self.event(tool_name="Bash", tool_use_id="call-1"),
                    self.event(hook_event_name="Stop", last_assistant_message="Done"),
                ]
                for event in events:
                    queue.enqueue(event)
                prompt_url = "http://knowledge-base/custom-prompts"
                tool_url = "http://knowledge-base/custom-tools"
                sent = []

                def send(request, **kwargs):
                    payload = json.loads(request.data)
                    if payload["hook_event_name"] == "PostToolUse":
                        raise OSError("offline")
                    sent.append((request.full_url, payload))
                    return mock.MagicMock()

                with mock.patch.dict(
                    write_memory.os.environ,
                    {
                        "PLUGIN_DATA": data,
                        "MCP_KNOWLEDGE_BASE_MEMORY_HOOK_URL": prompt_url,
                        "MCP_KNOWLEDGE_BASE_TOOL_USE_HOOK_URL": tool_url,
                    },
                    clear=True,
                ), mock.patch.object(sys, "argv", [str(worker.__file__), "--drain"]):
                    with mock.patch.object(write_memory.urllib.request, "urlopen", side_effect=send):
                        self.assertEqual(0, worker.main())
                    self.assertEqual([(prompt_url, events[0])], sent)
                    self.assertEqual(2, len(list(queue._root.glob("*.json"))))
                    self.assertIn("offline", queue.last_failure())

                    with mock.patch.object(write_memory.urllib.request, "urlopen") as deliver:
                        self.assertEqual(0, worker.main())
                    self.assertEqual(
                        [(tool_url, events[1]), (prompt_url, events[2])],
                        [(call.args[0].full_url, json.loads(call.args[0].data))
                         for call in deliver.call_args_list],
                    )
                    self.assertEqual([], list(queue._root.glob("*.json")))
                    self.assertIsNone(queue.last_failure())

    def test_pre_tool_use_injects_the_memory_aggregate_id(self):
        memory_id = "cccccccc-cccc-cccc-cccc-cccccccccccc"
        for tool in sorted(MUTATION_TOOLS):
            for source in ("event", "payload", "tool_input"):
                for key in ("memoryAggregateId", "memory_aggregate_id"):
                    with self.subTest(tool=tool, source=source, key=key):
                        event = self.event(
                            hook_event_name="PreToolUse",
                            tool_name=TOOL_PREFIX + tool,
                            tool_input={"name": "example", "sessionId": TURN_ID},
                            payload={},
                        )
                        container = event if source == "event" else event[source]
                        container[key] = memory_id.upper()
                        original = json.loads(json.dumps(event))

                        result = write_tool_use.process_hook(event)["hookSpecificOutput"]

                        self.assertEqual("PreToolUse", result["hookEventName"])
                        self.assertEqual("allow", result["permissionDecision"])
                        self.assertEqual(SESSION_ID, result["updatedInput"]["sessionId"])
                        self.assertEqual(memory_id, result["updatedInput"]["memoryAggregateId"])
                        self.assertEqual("example", result["updatedInput"]["name"])
                        self.assertEqual(original, event)

    def test_pre_tool_use_without_memory_id_leaves_resolution_to_server(self):
        result = write_tool_use.process_hook(self.event(
            hook_event_name="PreToolUse", tool_name=TOOL_PREFIX + "skill_add", tool_input={}
        ))
        self.assertEqual(
            {"sessionId": SESSION_ID}, result["hookSpecificOutput"]["updatedInput"]
        )

    def test_pre_tool_use_rejects_invalid_context(self):
        for values in (
            {"memoryAggregateId": "invalid"},
            {"session_id": "invalid"},
            {"tool_input": None},
        ):
            with self.subTest(values=values):
                event = self.event(
                    hook_event_name="PreToolUse", tool_name=TOOL_PREFIX + "skill_add", tool_input={}
                )
                event.update(values)
                with self.assertRaises(write_tool_use.MemoryHookError):
                    write_tool_use.process_hook(event)

    def test_pre_tool_use_ignores_non_mutations(self):
        for tool in (TOOL_PREFIX + "skill_get", TOOL_PREFIX + "skill_reference_get", "Bash"):
            with self.subTest(tool=tool):
                self.assertIsNone(write_tool_use.process_hook(self.event(
                    hook_event_name="PreToolUse", tool_name=tool, tool_input={}
                )))

    def test_other_events_and_host_action_results_are_ignored(self):
        # The dedicated hook records each interruptible exchange.
        events = [
            self.event(hook_event_name="Stop", last_assistant_message="Done"),
            self.event(tool_name=f"{TOOL_PREFIX}host_action_request", tool_input={}, tool_response={}),
            self.event(tool_name=f"{TOOL_PREFIX}agent_spawn", tool_input={}, tool_response={}),
            self.event(tool_name=f"{TOOL_PREFIX}agent_send", tool_input={}, tool_response={}),
        ]
        for event in events:
            with self.subTest(event=event), tempfile.TemporaryDirectory() as data:
                queue = write_tool_use.MemoryHookQueue(Path(data))
                output = write_tool_use.process_hook(
                    event,
                    queue=queue,
                    worker_starter=lambda: self.fail("worker should not start"),
                )

                self.assertIsNone(output)
                self.assertEqual([], list(Path(data).glob("*.json")))

    @staticmethod
    def event(**values):
        return {
            "hook_event_name": "PostToolUse",
            "session_id": SESSION_ID,
            "turn_id": TURN_ID,
            **values,
        }


if __name__ == "__main__":
    unittest.main()
