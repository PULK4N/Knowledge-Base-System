import { MemoryConversation } from '../data-access/memory.models';

/** The folder a sandbox container mounts the repository at. */
const SANDBOX_WORKSPACE = '/workspace';

/** A conversation recorded inside a sandbox container: its hooks ran in `/workspace`. */
export function isSandboxConversation(conversation: MemoryConversation): boolean {
  return conversation.messages.some(message => {
    const cwd = workingFolder(message.payloadJson);
    return cwd === SANDBOX_WORKSPACE || cwd?.startsWith(`${SANDBOX_WORKSPACE}/`) === true;
  });
}

function workingFolder(payloadJson: string): string | null {
  try {
    const payload: unknown = JSON.parse(payloadJson);
    return typeof payload === 'object' && payload !== null && 'cwd' in payload && typeof payload.cwd === 'string'
      ? payload.cwd
      : null;
  } catch {
    return null;
  }
}
