import { Observable, Subject, of, throwError } from 'rxjs';
import { poll } from './poll';

describe('poll', () => {
  beforeEach(() => vi.useFakeTimers());
  afterEach(() => vi.useRealTimers());

  it('loads again, keeps going after a later failure and stops when nobody watches', () => {
    const answers: Observable<string>[] = [of('a'), throwError(() => new Error('down')), of('c')];
    const load = vi.fn(() => answers.shift() ?? of('d'));
    const seen: string[] = [];
    const watching = poll(load, 100).subscribe(value => seen.push(value));

    vi.advanceTimersByTime(250);
    watching.unsubscribe();
    vi.advanceTimersByTime(500);

    expect(seen).toEqual(['a', 'c']);
    expect(load).toHaveBeenCalledTimes(3);
  });

  it('reports a failed first load', () => {
    const error = vi.fn();
    poll(() => throwError(() => new Error('down')), 100).subscribe({ error });
    vi.advanceTimersByTime(0);
    expect(error).toHaveBeenCalledOnce();
  });

  it('waits for a slow answer instead of asking twice', () => {
    const load = vi.fn(() => new Subject<string>());
    const watching = poll(load, 100).subscribe();
    vi.advanceTimersByTime(350);
    watching.unsubscribe();
    expect(load).toHaveBeenCalledOnce();
  });
});
