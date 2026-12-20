"""Translate managed deliveries and Codex turn notifications into KB task operations."""
from __future__ import annotations

import uuid


def dispatch_for(message: dict) -> dict:
    return {field: message.get(field) for field in
            ("agentId", "threadId", "taskId", "attempt", "executionId", "resultId")}


def delivery_key(message: dict) -> str:
    if message["kind"] == "task":
        return "task/{}/{}".format(message["taskId"], message["attempt"])
    return message.get("messageId") or message["kind"] + "/" + str(message.get("requestId") or message["deliveryId"])


def execution_id(key: str) -> str:
    return str(uuid.uuid5(uuid.NAMESPACE_URL, "kb-sandbox/" + key))


def claim(kb, message: dict) -> bool:
    dispatch = dispatch_for(message)
    if message.get("register"):
        dispatch["threadId"] = None
    assignment = kb.supervisor("tasks/claim", **dispatch)
    if not assignment["accepted"]:
        return False
    message["taskId"] = assignment.get("taskId")
    message["attempt"] = assignment.get("attempt")
    message["threadId"] = assignment.get("threadId") or message.get("threadId")
    if assignment.get("input") is not None:
        message["text"] = assignment["input"]
    return True


def prompt(message: dict) -> str:
    if message.get("taskId"):
        return "Your task ID is {}.\n\n{}".format(message["taskId"], message["text"])
    return message["text"]


def record_item(work: dict, params: dict) -> None:
    item = params.get("item") or {}
    if work.get("turnId") and params.get("turnId") != work["turnId"]:
        return
    if item.get("type") == "agentMessage" and item.get("phase") == "final_answer":
        work["answer"] = item.get("text")


def turn_report(work: dict, turn: dict, pending: bool) -> dict:
    failure = None
    if turn.get("status") == "failed":
        failure = (turn.get("error") or {}).get("message") or "Codex turn failed."
    return {
        "dispatch": dispatch_for(work),
        "turnId": turn.get("id"),
        "answer": work.get("answer") if turn.get("status") == "completed" else None,
        "failure": failure,
        "pending": pending,
    }
