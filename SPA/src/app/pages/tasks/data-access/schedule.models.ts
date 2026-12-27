import { PagedResult } from '../../../core/store/entity-store.service';
import { SequenceStep } from './sequence.models';

export type ScheduleStatus = 'Enabled' | 'Paused' | 'Cancelled' | 'Finished';

export const SCHEDULE_STATUSES: readonly ScheduleStatus[] = ['Enabled', 'Paused', 'Cancelled', 'Finished'];

/** One processed time of a schedule: it started a task, or `skipReason` says why it did not. */
export interface ScheduleRun {
  readonly dueAt: string;
  readonly processedAt: string;
  readonly manual: boolean;
  readonly taskId: string | null;
  readonly skipReason: string;
}

export interface ScheduleSummary {
  readonly id: string;
  /** Sent back with every change, so a change based on old data is refused. */
  readonly revision: number;
  readonly name: string;
  readonly projectId: string;
  readonly status: ScheduleStatus;
  /** Empty for a schedule that runs once. */
  readonly cron: string;
  readonly timeZone: string;
  /** Set only for a schedule that runs once. */
  readonly runAt: string | null;
  /** The next times; empty unless the schedule is enabled. */
  readonly upcoming: readonly string[];
  readonly updatedAt: string;
  readonly lastRun: ScheduleRun | null;
  readonly lastTaskId: string | null;
}

export interface Schedule extends ScheduleSummary {
  readonly steps: readonly SequenceStep[];
}

export interface ScheduleSearchRequest {
  readonly page: number;
  readonly pageSize: number;
  readonly search: string;
  readonly projectId: string;
  readonly status: ScheduleStatus | '';
}

export type ScheduleSearchResult = PagedResult<ScheduleSummary>;
export type ScheduleRunsResult = PagedResult<ScheduleRun>;

/** Exactly one of `cron` and `runAt` is set. */
export interface ScheduleInput {
  readonly name: string;
  readonly projectId: string;
  readonly cron: string | null;
  readonly timeZone: string;
  readonly runAt: string | null;
  readonly steps: readonly SequenceStep[];
}
