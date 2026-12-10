export interface HostActionWaitSettings {
  readonly defaultWaitMinutes: number;
}

/** The range the API accepts for the default wait, in minutes. */
export const HOST_ACTION_WAIT_MINUTES = { min: 1, max: 1440 } as const;
