import { ScheduleStatus, ScheduleSummary } from '../data-access/schedule.models';

/** For example `0 7 * * 1-5 · Europe/Belgrade`, or `Once`. */
export function scheduleText(schedule: Pick<ScheduleSummary, 'cron' | 'timeZone'>): string {
  return schedule.cron ? `${schedule.cron} · ${schedule.timeZone}` : 'Once';
}

export function hasEnded(status: ScheduleStatus): boolean {
  return status === 'Cancelled' || status === 'Finished';
}
