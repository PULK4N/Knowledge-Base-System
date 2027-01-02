/** A hook in the list; the list leaves the script out. */
export interface LuaHookListItem {
  readonly id: string;
  readonly name: string;
  readonly eventName: string;
  readonly isEnabled: boolean;
  readonly updatedAt: string;
}

/** JSON text; empty when nothing was saved. */
export interface LuaHookTestData {
  readonly testEvent: string;
  readonly testState: string;
}

export interface LuaHook extends LuaHookListItem, LuaHookTestData {
  readonly script: string;
}

export interface LuaHookDraft {
  readonly name: string;
  readonly eventName: string;
  readonly script: string;
  readonly isEnabled: boolean;
}

/** An event family and its versions; a hook can be linked to either. */
export interface HookEvent {
  readonly family: string;
  readonly stateMachineId: string;
  readonly versions: readonly string[];
}

export interface LuaHookTest {
  readonly script: string;
  readonly event: unknown;
  readonly state: unknown;
}

export interface LuaHookRunResult {
  readonly succeeded: boolean;
  readonly error: string | null;
  readonly durationMs: number;
  readonly log: readonly { readonly level: 'info' | 'warning' | 'error'; readonly message: string }[];
}
