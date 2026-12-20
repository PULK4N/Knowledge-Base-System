import { ToolCallCutoff } from './tool-call-cleanup.models';

const PICKER_DATE = /^(\d{4})-(\d{2})-(\d{2})$/;

/**
 * Reads the value of a date picker (yyyy-MM-dd, whatever order the browser
 * shows) and returns the cutoff at 00:00 local time on that day, labelled
 * dd.MM.yyyy, or null when no real date is picked.
 */
export function parseToolCallCutoff(value: string): ToolCallCutoff | null {
  const match = PICKER_DATE.exec(value);
  if (!match) return null;

  const [year, month, day] = match.slice(1).map(Number);
  const midnight = new Date(year, month - 1, day);
  if (
    midnight.getFullYear() !== year ||
    midnight.getMonth() !== month - 1 ||
    midnight.getDate() !== day
  ) {
    return null;
  }

  return {
    label: `${pad(day)}.${pad(month)}.${year}`,
    before: midnight.toISOString(),
  };
}

export function formatBytes(bytes: number): string {
  const units = ['B', 'KB', 'MB', 'GB'];
  let value = bytes;
  let unit = 0;
  while (value >= 1024 && unit < units.length - 1) {
    value /= 1024;
    unit++;
  }

  return `${unit === 0 ? value : value.toFixed(1)} ${units[unit]}`;
}

function pad(value: number): string {
  return String(value).padStart(2, '0');
}
