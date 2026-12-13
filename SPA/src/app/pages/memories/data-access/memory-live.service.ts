import { Injectable, InjectionToken, inject } from '@angular/core';
import {
  HubConnection,
  HubConnectionBuilder,
  HubConnectionState,
} from '@microsoft/signalr';
import {
  Observable,
  Subject,
  defer,
  retry,
  shareReplay,
  switchMap,
  timer,
} from 'rxjs';

export const MEMORY_HUB_PATH = '/api/hubs/memories';

/** The part of a SignalR connection the live service uses. */
export type MemoryHubConnection = Pick<
  HubConnection,
  'start' | 'stop' | 'invoke' | 'on' | 'off' | 'onreconnected' | 'onclose' | 'state'
>;

export const MEMORY_HUB_CONNECTION_FACTORY = new InjectionToken<
  () => MemoryHubConnection
>('MEMORY_HUB_CONNECTION_FACTORY', {
  providedIn: 'root',
  factory: () => () =>
    new HubConnectionBuilder()
      .withUrl(MEMORY_HUB_PATH)
      .withAutomaticReconnect()
      .build(),
});

const UPDATED_METHOD = 'memoryUpdated';
/** Wait before opening a new connection after the old one closed for good. */
export const MEMORY_HUB_RETRY_MS = 5000;

interface LiveConnection {
  readonly connection: MemoryHubConnection;
  readonly reconnected$: Observable<void>;
}

function sameId(left: string, right: string): boolean {
  return left.toLowerCase() === right.toLowerCase();
}

/**
 * Tells an open session page when its memory changed. One SignalR connection
 * serves the whole app: it opens with the first subscriber and closes after
 * the last one.
 */
@Injectable({ providedIn: 'root' })
export class MemoryLiveService {
  private readonly createConnection = inject(MEMORY_HUB_CONNECTION_FACTORY);

  private readonly connection$: Observable<LiveConnection> = new Observable<LiveConnection>(
    subscriber => {
      const connection = this.createConnection();
      const reconnected$ = new Subject<void>();

      connection.onreconnected(() => reconnected$.next());
      connection.onclose(error =>
        subscriber.error(error ?? new Error('The session connection closed.')),
      );
      connection.start().then(
        () => subscriber.next({ connection, reconnected$ }),
        error => subscriber.error(error),
      );

      return () => {
        reconnected$.complete();
        void connection.stop();
      };
    },
  ).pipe(shareReplay({ bufferSize: 1, refCount: true }));

  /**
   * Emits when the memory changed, and after the connection came back, since
   * changes made while it was down were not pushed. Never errors: a closed
   * connection is opened again after {@link MEMORY_HUB_RETRY_MS}.
   */
  updates$(memoryId: string): Observable<void> {
    return defer(() => {
      // The first join is covered by the page's own first fetch; every later
      // join follows a gap in which pushes were lost.
      let joins = 0;

      return this.connection$.pipe(
        switchMap(
          ({ connection, reconnected$ }) =>
            new Observable<void>(subscriber => {
              const join = () =>
                connection.invoke('Join', memoryId).then(
                  () => {
                    if (joins++ > 0) subscriber.next();
                  },
                  error => subscriber.error(error),
                );
              const onUpdated = (updatedId: string) => {
                if (sameId(updatedId, memoryId)) subscriber.next();
              };

              connection.on(UPDATED_METHOD, onUpdated);
              const reconnects = reconnected$.subscribe(() => void join());
              void join();

              return () => {
                reconnects.unsubscribe();
                connection.off(UPDATED_METHOD, onUpdated);
                if (connection.state === HubConnectionState.Connected) {
                  connection.invoke('Leave', memoryId).catch(() => undefined);
                }
              };
            }),
        ),
        retry({ delay: () => timer(MEMORY_HUB_RETRY_MS) }),
      );
    });
  }
}
