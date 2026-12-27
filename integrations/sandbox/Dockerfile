# Sandbox agent image: Codex driven by the KB supervisor. Build from the repository root:
#   docker build -f integrations/sandbox/Dockerfile -t kb-sandbox-codex .
FROM node:22-bookworm-slim

ARG CODEX_VERSION=latest

# The plugin hooks run `python`; python-is-python3 provides that command.
RUN apt-get update \
    && apt-get install -y --no-install-recommends acl util-linux passwd bash bubblewrap ca-certificates git python3 python3-pip python-is-python3 ripgrep \
    && rm -rf /var/lib/apt/lists/* \
    && npm install -g "@openai/codex@${CODEX_VERSION}" \
    && npm cache clean --force

# The supervisor's HTTP server. Debian marks its Python as managed by apt; this image has no other use for it.
RUN pip3 install --no-cache-dir --break-system-packages fastapi==0.114.1 uvicorn==0.30.6

# The runner starts containers as the host user (any uid), so the home folder must be writable by all.
RUN mkdir -p /home/sandbox && chmod 1777 /home/sandbox
ENV HOME=/home/sandbox
# The supervisor writes commentary into the same memory queue the plugin hooks use. It sits in the
# mounted .codex folder so queued records survive a container restart.
ENV MCP_KNOWLEDGE_BASE_MEMORY_QUEUE=/home/sandbox/.codex/kb-memory-queue

COPY integrations/sandbox/marketplace.json /opt/kb-marketplace/.agents/plugins/marketplace.json
COPY integrations/codex/plugins/mcp-knowledge-base /opt/kb-marketplace/plugins/mcp-knowledge-base
COPY integrations/sandbox/supervisor.py integrations/sandbox/managed.py integrations/sandbox/server.py integrations/sandbox/entrypoint.sh /opt/kb-sandbox/
# The repositories belong to the host user, not the agent's; without this git refuses to use them.
RUN git config --system --add safe.directory '*'
RUN groupadd -g 39117 kb-workspace && chmod 700 /root

WORKDIR /workspace
ENTRYPOINT ["/opt/kb-sandbox/entrypoint.sh"]
