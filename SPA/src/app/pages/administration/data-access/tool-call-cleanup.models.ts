export interface ToolCallCleanupResult {
  readonly deletedEvents: number;
  readonly deletedToolCallEntries: number;
  readonly deletedOutboxRows: number;
  readonly freedBytes: number;
}

/** The chosen cutoff: everything before 00:00 local time on that day. */
export interface ToolCallCutoff {
  /** The day as dd.MM.yyyy, shown on the page and used in the file name. */
  readonly label: string;
  /** 00:00 local time of that day, as an ISO UTC time. */
  readonly before: string;
}
