import { formatBytes, parseToolCallCutoff } from './tool-call-cutoff';

describe('parseToolCallCutoff', () => {
  it.each([
    ['2026-11-01', '01.11.2026', new Date(2026, 10, 1)],
    ['2026-02-01', '01.02.2026', new Date(2026, 1, 1)],
    ['2026-12-31', '31.12.2026', new Date(2026, 11, 31)],
  ])('reads the picked %s as local midnight labelled %s', (text, label, midnight) => {
    expect(parseToolCallCutoff(text)).toEqual({
      label,
      before: midnight.toISOString(),
    });
  });

  it.each(['', '01.11.2026', '2026-02-31', '2026-13-01', '2026-1-1'])(
    'rejects %j',
    text => {
      expect(parseToolCallCutoff(text)).toBeNull();
    },
  );
});

describe('formatBytes', () => {
  it.each([
    [0, '0 B'],
    [512, '512 B'],
    [2048, '2.0 KB'],
    [640 * 1024 * 1024, '640.0 MB'],
  ])('formats %d as %s', (bytes, text) => {
    expect(formatBytes(bytes)).toBe(text);
  });
});
