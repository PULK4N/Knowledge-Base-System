import { PagedResult } from '../../../core/store/entity-store.service';
import { ListSortDirection } from '../../../shared/list-state/list-state';
import { SandboxTarget } from '../../projects/data-access/project-sandbox.models';

export interface MemorySummary {
  readonly id: string;
  readonly threadId: string;
  readonly sessionTitle: string;
  readonly summary: string;
  readonly promptCount: number;
  readonly firstPromptTimestamp: string | null;
  readonly lastPromptTimestamp: string | null;
  readonly summaryTimestamp: string | null;
  readonly lastActivityTimestamp: string;
  readonly models: readonly string[];
}

/**
 * `search` is the text search: its words must all appear in a prompt chunk.
 * `semanticSearch` is the vector search. Each one is used only when it is not
 * empty, and both together are ranked as one hybrid search.
 */
export interface MemorySearchRequest {
  readonly page: number;
  readonly pageSize: number;
  readonly search: string;
  readonly semanticSearch: string;
  readonly model: string;
  readonly hasSummary: boolean | null;
  readonly minimumPromptCount: number | null;
  readonly sortBy: MemorySearchSortField;
  readonly sortDirection: ListSortDirection;
}

export type MemorySearchSortField =
  | 'Relevance'
  | 'LastActivity'
  | 'PromptCount'
  | 'FirstPrompt'
  | 'LastPrompt'
  | 'SummaryUpdated';

export type MemorySearchResult = PagedResult<MemorySummary>;

export interface MemorySummaryDto {
  readonly memoryId: string;
  readonly threadId: string;
  readonly sessionTitle: string;
  readonly summary: string;
  readonly promptCount: number;
  readonly firstPromptTimestamp: string | null;
  readonly lastPromptTimestamp: string | null;
  readonly summaryTimestamp: string | null;
  readonly lastActivityTimestamp: string;
  readonly models?: readonly string[];
}

export type MemoryMessageRole = 'user' | 'assistant' | 'hook';

export interface MemoryConversationMessage {
  readonly id: string;
  readonly promptId: string;
  readonly hookIndex: number;
  readonly timestamp: string;
  readonly hookEventName: string;
  readonly role: MemoryMessageRole;
  readonly message: string;
  readonly payloadJson: string;
}

export interface MemoryToolCall {
  readonly id: string;
  readonly promptId: string;
  readonly toolCallIndex: number;
  readonly timestamp: string;
  readonly toolName: string;
  readonly toolUseId: string;
  readonly description: string;
  readonly payloadJson: string;
}

export interface MemoryConversation {
  readonly memoryId: string;
  readonly threadId: string;
  readonly sessionTitle: string;
  readonly summary: string;
  readonly summaryTimestamp: string | null;
  readonly firstPromptTimestamp: string | null;
  readonly lastPromptTimestamp: string | null;
  readonly messages: readonly MemoryConversationMessage[];
  readonly toolCalls: readonly MemoryToolCall[];
}

export interface MemoryConversationMessageDto {
  readonly promptId: string;
  readonly hookIndex: number;
  readonly timestamp: string;
  readonly hookEventName: string;
  readonly role: string;
  readonly message: string;
  readonly payloadJson: string;
}

export interface MemoryToolCallDto {
  readonly promptId: string;
  readonly toolCallIndex: number;
  readonly timestamp: string;
  readonly toolName: string;
  readonly toolUseId: string;
  readonly description: string;
  readonly payloadJson: string;
}

export interface MemoryConversationDto {
  readonly memoryId: string;
  readonly threadId: string;
  readonly sessionTitle: string;
  readonly summary: string;
  readonly summaryTimestamp: string | null;
  readonly firstPromptTimestamp: string | null;
  readonly lastPromptTimestamp: string | null;
  readonly messages: readonly MemoryConversationMessageDto[];
  readonly toolCalls: readonly MemoryToolCallDto[];
}

/**
 * The readable text of one hook record of a prompt. Hook records without
 * conversation text have role hook and empty text.
 */
export interface MemoryLightMessage {
  readonly id: string;
  readonly hookIndex: number;
  readonly hookEventName: string;
  readonly role: MemoryMessageRole;
  readonly text: string;
}

/** A progress note the agent wrote during a prompt, before its final answer. */
export interface MemoryLightCommentary {
  readonly itemId: string;
  readonly timestamp: string;
  readonly text: string;
}

/**
 * One prompt of a live session. A prompt counts as changed only when
 * toolCallCount, hookRecordCount or the number of commentaries differs; tokens
 * and model may be stale.
 */
export interface MemoryLightPrompt {
  readonly promptId: string;
  readonly promptStartTimestamp: string;
  readonly model: string | null;
  readonly inputTokens: number | null;
  readonly cachedInputTokens: number | null;
  readonly cacheWriteInputTokens: number | null;
  readonly outputTokens: number | null;
  readonly reasoningOutputTokens: number | null;
  readonly messages: readonly MemoryLightMessage[];
  readonly commentaries: readonly MemoryLightCommentary[];
  readonly toolCallCount: number;
  readonly hookRecordCount: number;
}

export interface MemoryLightConversation {
  readonly memoryId: string;
  readonly threadId: string;
  readonly sessionTitle: string;
  readonly summary: string;
  readonly sandboxId: string | null;
  /** The sandbox the session ran in, with its project; null when no project holds it. */
  readonly sandboxTarget: SandboxTarget | null;
  /** The session's task in its current assignment; null when it has none. */
  readonly taskId: string | null;
  readonly rootTaskId: string | null;
  /** Every assignment the session took part in, the active one first, then newest first. */
  readonly taskRoots: readonly MemoryTaskRoot[];
  readonly prompts: readonly MemoryLightPrompt[];
}

export interface MemoryTaskRoot {
  readonly rootTaskId: string;
  readonly assignedAt: string;
  readonly archived: boolean;
}

export interface MemoryPromptToolCall {
  readonly id: string;
  readonly toolCallIndex: number;
  readonly toolName: string;
  readonly toolUseId: string;
  readonly description: string;
  readonly payloadJson: string;
}

export interface MemoryPromptHook {
  readonly id: string;
  readonly hookIndex: number;
  readonly hookEventName: string;
  readonly payloadJson: string;
}

export interface MemoryLightMessageDto {
  readonly hookIndex: number;
  readonly hookEventName: string;
  readonly role: string;
  readonly text: string;
}

export interface MemoryLightPromptDto
  extends Omit<MemoryLightPrompt, 'messages'> {
  readonly messages: readonly MemoryLightMessageDto[];
}

export interface MemoryLightConversationDto
  extends Omit<MemoryLightConversation, 'prompts'> {
  readonly prompts: readonly MemoryLightPromptDto[];
}

export type MemoryPromptToolCallDto = Omit<MemoryPromptToolCall, 'id'>;

export type MemoryPromptHookDto = Omit<MemoryPromptHook, 'id'>;

export type MemoryToolCallSearchSortField = 'Timestamp' | 'ToolName';

export interface MemoryToolCallSearchRequest {
  readonly page: number;
  readonly pageSize: number;
  readonly search: string;
  readonly toolName: string;
  readonly sortBy: MemoryToolCallSearchSortField;
  readonly sortDirection: ListSortDirection;
}

export interface MemoryToolCallSearchItem {
  readonly id: string;
  readonly memoryId: string;
  readonly threadId: string;
  readonly promptId: string;
  readonly toolCallIndex: number;
  readonly timestamp: string;
  readonly toolName: string;
  readonly toolUseId: string;
  readonly description: string;
  readonly payloadJson: string;
}

export type MemoryToolCallSearchResult = PagedResult<MemoryToolCallSearchItem>;

export interface MemoryToolCallSearchItemDto {
  readonly memoryId: string;
  readonly threadId: string;
  readonly promptId: string;
  readonly toolCallIndex: number;
  readonly timestamp: string;
  readonly toolName: string;
  readonly toolUseId: string;
  readonly description: string;
  readonly payloadJson: string;
}
