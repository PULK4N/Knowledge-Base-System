import { LuaHook } from '../data-access/lua-hooks.models';

export type LuaHookEditor =
  | { readonly mode: 'none' }
  | { readonly mode: 'create' }
  | { readonly mode: 'edit'; readonly hook: LuaHook };

export type LuaHooksCommandState =
  | { readonly status: 'idle' | 'busy' }
  | { readonly status: 'done'; readonly message: string }
  | { readonly status: 'error'; readonly message: string };

export interface LuaHooksState {
  readonly editor: LuaHookEditor;
  readonly command: LuaHooksCommandState;
}

export type LuaHooksEvent =
  | { readonly type: 'create-opened' | 'editor-closed' | 'submitted' }
  | { readonly type: 'edit-opened'; readonly hook: LuaHook }
  | { readonly type: 'saved' | 'switched' | 'deleted'; readonly hook: LuaHook }
  | { readonly type: 'failed'; readonly message: string };

export const initialLuaHooksState: LuaHooksState = { editor: { mode: 'none' }, command: { status: 'idle' } };

export function reduceLuaHooks(state: LuaHooksState, event: LuaHooksEvent): LuaHooksState {
  switch (event.type) {
    case 'create-opened':
      return { editor: { mode: 'create' }, command: { status: 'idle' } };
    case 'edit-opened':
      return { editor: { mode: 'edit', hook: event.hook }, command: { status: 'idle' } };
    case 'editor-closed':
      return initialLuaHooksState;
    case 'submitted':
      return { ...state, command: { status: 'busy' } };
    case 'saved':
      return { editor: { mode: 'none' }, command: { status: 'done', message: `Hook ${event.hook.name} was saved.` } };
    case 'switched':
      // An open editor stays open: it may hold changes that are not saved yet.
      return {
        ...state,
        command: { status: 'done', message: `Hook ${event.hook.name} is ${event.hook.isEnabled ? 'on' : 'off'}.` },
      };
    case 'deleted':
      return {
        editor: state.editor.mode === 'edit' && state.editor.hook.id === event.hook.id ? { mode: 'none' } : state.editor,
        command: { status: 'done', message: `Hook ${event.hook.name} was deleted.` },
      };
    case 'failed':
      return { ...state, command: { status: 'error', message: event.message } };
  }
}
