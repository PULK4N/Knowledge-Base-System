"""HTTP server of a managed sandbox. The KB hands the user's messages to Codex through it.

It runs inside the supervisor's process, which owns the Codex processes, so there is one uvicorn worker.
Agents in this container and other sandboxes can reach the port too, so only the KB's address is served.
"""
from __future__ import annotations

import logging
import socket
import threading
from typing import Callable, Dict, Optional
from uuid import UUID

import uvicorn
from fastapi import Depends, FastAPI, HTTPException, Request
from fastapi.responses import JSONResponse
from pydantic import BaseModel

from managed import Agent, Inbox, Refused
from supervisor import AppServerError, LOGGER

PORT = 8700
REFUSED_STATUS = {"Compacting": 409, "NothingRunning": 409, "UnknownAgent": 404}


class StartThread(BaseModel):
    agentId: UUID


class SendMessage(BaseModel):
    agentId: UUID
    text: str
    interrupt: bool


class StopTurn(BaseModel):
    agentId: UUID


def is_address_of(host: str) -> Callable[[Optional[str]], bool]:
    """Looks the name up on every request, because a recreated KB container gets a new address."""
    def check(address: Optional[str]) -> bool:
        try:
            return address in {entry[4][0] for entry in socket.getaddrinfo(host, None, socket.AF_INET)}
        except OSError as error:
            LOGGER.warning("Could not look up %s: %s", host, error)
            return False
    return check


def create_app(workers: Dict[str, Agent], inbox: Inbox, is_kb: Callable[[Optional[str]], bool]) -> FastAPI:
    """``workers`` is read on every request, because an agent whose Codex process died is replaced in it."""
    def only_kb(request: Request) -> None:
        if not is_kb(request.client.host if request.client else None):
            raise HTTPException(403, "Only the Knowledge Base may call this server.")

    app = FastAPI(dependencies=[Depends(only_kb)], docs_url=None, redoc_url=None, openapi_url=None)

    def worker(agent_id: UUID) -> Agent:
        found = workers.get(str(agent_id))
        if found is None:
            raise Refused("UnknownAgent", "The agent does not run in this sandbox.")
        if not found.server.alive:
            raise AppServerError("The agent's Codex process is restarting.")
        return found

    @app.exception_handler(Refused)
    def refused(_: Request, error: Refused) -> JSONResponse:
        return JSONResponse({"code": error.code, "message": str(error)}, REFUSED_STATUS[error.code])

    @app.exception_handler(AppServerError)
    @app.exception_handler(OSError)
    def codex_failed(_: Request, error: Exception) -> JSONResponse:
        LOGGER.error("Codex did not take a request: %s", error)
        return JSONResponse({"code": "CodexError", "message": str(error)}, 502)

    # Plain functions: FastAPI runs them on worker threads, so waiting for Codex blocks nobody else.
    @app.post("/threads")
    def start_thread(body: StartThread) -> Dict[str, str]:
        return {"threadId": worker(body.agentId).start_thread()}

    @app.post("/threads/{thread_id}/messages", status_code=204, response_model=None)
    def send(thread_id: UUID, body: SendMessage) -> None:
        worker(body.agentId).send(str(thread_id), body.text, body.interrupt, inbox)

    @app.post("/threads/{thread_id}/stop", status_code=204, response_model=None)
    def stop(thread_id: UUID, body: StopTurn) -> None:
        worker(body.agentId).stop(str(thread_id))

    return app


def server_config(app: FastAPI, host: str, port: int) -> uvicorn.Config:
    # With proxy headers on, uvicorn believes the X-Forwarded-For header of local callers, so an agent
    # could pass itself off as the KB.
    return uvicorn.Config(app, host=host, port=port, proxy_headers=False, log_config=None)


def serve(app: FastAPI) -> None:
    for name in ("uvicorn", "uvicorn.access"):
        logger = logging.getLogger(name)
        logger.handlers[:] = LOGGER.handlers
        logger.propagate = False
        logger.setLevel(logging.INFO)
    threading.Thread(target=uvicorn.Server(server_config(app, "0.0.0.0", PORT)).run, daemon=True).start()
