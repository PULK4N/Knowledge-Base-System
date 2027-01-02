"""What the lua_hook scripts share: the script format for their help, and reading JSON files."""

from __future__ import annotations

import json
from pathlib import Path

import kb_mcp

SCRIPT_FORMAT = """The file is Lua and defines one function:

    function run(event, state, config)
      local res = http.request({
        method = "POST", url = config.slackUrl,
        json = { text = event.data.Response }
      })
      if res.status >= 400 then error("Slack returned " .. res.status) end
      log.info("Sent for " .. event.id)
    end

event has id, name, aggregateId, stateMachineId, orderNumber, timestamp, executor
and data. state is the aggregate's state right after the event. config holds the
values the administrator set for hooks. http.request takes method, url, headers and
json or body, and returns status, headers and body. log has info, warning and error.
error("reason") fails the run; a failed run is tried 5 times, so a request can be sent
more than once. event.id stays the same on every try.
"""


def read_json(path: Path) -> object:
    try:
        return json.loads(kb_mcp.read_text(path))
    except json.JSONDecodeError as error:
        raise kb_mcp.KbMcpError(f"{path} is not valid JSON: {error}") from None
