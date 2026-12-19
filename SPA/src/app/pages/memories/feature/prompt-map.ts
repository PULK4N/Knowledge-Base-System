import { BehaviorSubject, Observable } from 'rxjs';
import { MemoryLightPrompt } from '../data-access/memory.models';

/**
 * A prompt changed only when it got a tool call, a hook record, such as the
 * agent's response, or a commentary. Tokens and model are allowed to show
 * older values.
 */
export function promptChanged(
  previous: MemoryLightPrompt,
  next: MemoryLightPrompt,
): boolean {
  return (
    previous.toolCallCount !== next.toolCallCount ||
    previous.hookRecordCount !== next.hookRecordCount ||
    previous.commentaries.length !== next.commentaries.length
  );
}

function sameIds(left: readonly string[], right: readonly string[]): boolean {
  return left.length === right.length && left.every((id, index) => id === right[index]);
}

/**
 * Keeps one stream per prompt of a session, so a refetch of the whole light
 * list redraws only the prompts that changed and adds the new ones.
 */
export class PromptMap {
  private readonly subjects = new Map<string, BehaviorSubject<MemoryLightPrompt>>();
  private readonly streams = new Map<string, Observable<MemoryLightPrompt>>();
  private currentIds: readonly string[] = [];

  /** The prompt IDs in order; the same array until a prompt is added or removed. */
  get ids(): readonly string[] {
    return this.currentIds;
  }

  /** Merges a fetched list and returns the prompt IDs in order. */
  apply(prompts: readonly MemoryLightPrompt[]): readonly string[] {
    const ids = prompts.map(prompt => prompt.promptId);

    for (const prompt of prompts) {
      const subject = this.subjects.get(prompt.promptId);

      if (!subject) {
        const created = new BehaviorSubject(prompt);
        this.subjects.set(prompt.promptId, created);
        this.streams.set(prompt.promptId, created.asObservable());
      } else if (promptChanged(subject.value, prompt)) {
        subject.next(prompt);
      }
    }

    for (const [id, subject] of this.subjects) {
      if (!ids.includes(id)) {
        subject.complete();
        this.subjects.delete(id);
        this.streams.delete(id);
      }
    }

    if (!sameIds(this.currentIds, ids)) this.currentIds = ids;

    return this.currentIds;
  }

  /** The same stream object for an ID on every call, so inputs stay stable. */
  prompt$(id: string): Observable<MemoryLightPrompt> {
    const stream = this.streams.get(id);
    if (!stream) throw new Error(`Prompt ${id} is not in the session.`);
    return stream;
  }

  complete(): void {
    for (const subject of this.subjects.values()) subject.complete();
    this.subjects.clear();
    this.streams.clear();
    this.currentIds = [];
  }
}
