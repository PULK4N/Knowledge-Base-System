import { MemoryConversation } from '../data-access/memory.models';

/** The folder a sandbox container mounts the repository at. */
const SANDBOX_WORKSPACE = '/workspace';

/** A conversation recorded inside a sandbox container: its hooks ran in `/workspace`. */
export function isSandboxConversation(conversation: MemoryConversation): boolean {
  return conversation.messages.some(message => {
    const cwd = payloadText(message.payloadJson, 'cwd');
    return cwd === SANDBOX_WORKSPACE || cwd?.startsWith(`${SANDBOX_WORKSPACE}/`) === true;
  });
}

/**
 * The sandbox the conversation ran in: its container's hook records `kb_sandbox_id`.
 * Null for conversations recorded outside a sandbox or before the hook recorded it.
 */
export function conversationSandboxId(conversation: MemoryConversation): string | null {
  for (const message of conversation.messages) {
    const sandboxId = payloadText(message.payloadJson, 'kb_sandbox_id');
    if (sandboxId) return sandboxId;
  }
  return null;
}

function payloadText(payloadJson: string, field: string): string | null {
  try {
    const payload: unknown = JSON.parse(payloadJson);
    if (typeof payload !== 'object' || payload === null || !(field in payload)) return null;
    const value: unknown = (payload as Record<string, unknown>)[field];
    return typeof value === 'string' ? value : null;
  } catch {
    return null;
  }
}
