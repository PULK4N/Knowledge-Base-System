import { TestBed } from '@angular/core/testing';
import { HubConnectionState } from '@microsoft/signalr';
import { Subscription } from 'rxjs';
import {
  MEMORY_HUB_CONNECTION_FACTORY,
  MEMORY_HUB_RETRY_MS,
  MemoryHubConnection,
  MemoryLiveService,
} from './memory-live.service';

class FakeConnection {
  state = HubConnectionState.Disconnected;
  readonly invoked: [string, string][] = [];
  stopped = false;
  private readonly handlers = new Map<string, ((id: string) => void)[]>();
  private reconnected: (() => void)[] = [];
  private closed: ((error?: Error) => void)[] = [];

  start(): Promise<void> {
    this.state = HubConnectionState.Connected;
    return Promise.resolve();
  }

  stop(): Promise<void> {
    this.stopped = true;
    this.state = HubConnectionState.Disconnected;
    return Promise.resolve();
  }

  invoke(method: string, memoryId: string): Promise<void> {
    this.invoked.push([method, memoryId]);
    return Promise.resolve();
  }

  on(method: string, handler: (id: string) => void): void {
    this.handlers.set(method, [...(this.handlers.get(method) ?? []), handler]);
  }

  off(method: string, handler: (id: string) => void): void {
    this.handlers.set(
      method,
      (this.handlers.get(method) ?? []).filter(candidate => candidate !== handler),
    );
  }

  onreconnected(callback: () => void): void {
    this.reconnected.push(callback);
  }

  onclose(callback: (error?: Error) => void): void {
    this.closed.push(callback);
  }

  push(memoryId: string): void {
    for (const handler of this.handlers.get('memoryUpdated') ?? []) handler(memoryId);
  }

  reconnect(): void {
    for (const callback of this.reconnected) callback();
  }

  close(): void {
    this.state = HubConnectionState.Disconnected;
    for (const callback of this.closed) callback(new Error('lost'));
  }

  handlerCount(): number {
    return this.handlers.get('memoryUpdated')?.length ?? 0;
  }
}

const flush = () => new Promise<void>(resolve => setTimeout(resolve));

describe('MemoryLiveService', () => {
  let connections: FakeConnection[];
  let service: MemoryLiveService;
  let subscriptions: Subscription;

  beforeEach(() => {
    connections = [];
    subscriptions = new Subscription();
    TestBed.configureTestingModule({
      providers: [
        {
          provide: MEMORY_HUB_CONNECTION_FACTORY,
          useValue: () => {
            const connection = new FakeConnection();
            connections.push(connection);
            return connection as unknown as MemoryHubConnection;
          },
        },
      ],
    });
    service = TestBed.inject(MemoryLiveService);
  });

  afterEach(() => {
    subscriptions.unsubscribe();
    vi.useRealTimers();
  });

  it('joins on subscribe, emits for its own memory and leaves on unsubscribe', async () => {
    let updates = 0;
    subscriptions.add(service.updates$('memory-2').subscribe());
    const subscription = service.updates$('Memory-1').subscribe(() => updates++);
    await flush();

    connections[0].push('memory-1');
    connections[0].push('memory-3');
    subscription.unsubscribe();
    connections[0].push('memory-1');

    expect(updates).toBe(1);
    expect(connections[0].invoked).toEqual([
      ['Join', 'memory-2'],
      ['Join', 'Memory-1'],
      ['Leave', 'Memory-1'],
    ]);
    expect(connections[0].handlerCount()).toBe(1);
  });

  it('shares one connection and stops it after the last subscriber', async () => {
    const first = service.updates$('memory-1').subscribe();
    const second = service.updates$('memory-2').subscribe();
    await flush();

    first.unsubscribe();
    expect(connections).toHaveLength(1);
    expect(connections[0].stopped).toBe(false);

    second.unsubscribe();
    expect(connections[0].stopped).toBe(true);
  });

  it('joins again and emits after a reconnect', async () => {
    let updates = 0;
    subscriptions.add(service.updates$('memory-1').subscribe(() => updates++));
    await flush();

    connections[0].reconnect();
    await flush();

    expect(updates).toBe(1);
    expect(connections[0].invoked).toEqual([
      ['Join', 'memory-1'],
      ['Join', 'memory-1'],
    ]);
  });

  it('opens a new connection after the old one closed and emits once it joined', async () => {
    vi.useFakeTimers();
    let updates = 0;
    let failed = false;
    subscriptions.add(
      service.updates$('memory-1').subscribe({
        next: () => updates++,
        error: () => (failed = true),
      }),
    );
    await vi.advanceTimersByTimeAsync(0);

    connections[0].close();
    await vi.advanceTimersByTimeAsync(MEMORY_HUB_RETRY_MS);

    expect(failed).toBe(false);
    expect(connections).toHaveLength(2);
    expect(connections[1].invoked).toEqual([['Join', 'memory-1']]);
    expect(updates).toBe(1);
  });
});
