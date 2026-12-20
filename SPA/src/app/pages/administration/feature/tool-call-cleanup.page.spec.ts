import { ComponentFixture, TestBed } from '@angular/core/testing';
import { Subject } from 'rxjs';
import { BrowserFileSaver } from '../data-access/browser-file-saver.service';
import { ToolCallCleanupResult } from '../data-access/tool-call-cleanup.models';
import { ToolCallCleanupService } from '../data-access/tool-call-cleanup.service';
import { ToolCallCleanupPage } from './tool-call-cleanup.page';

describe('ToolCallCleanupPage', () => {
  let fixture: ComponentFixture<ToolCallCleanupPage>;
  let exportResult: Subject<Blob>;
  let deleteResult: Subject<ToolCallCleanupResult>;
  let cleanup: { export: ReturnType<typeof vi.fn>; delete: ReturnType<typeof vi.fn> };
  let fileSaver: { save: ReturnType<typeof vi.fn> };

  beforeEach(async () => {
    exportResult = new Subject<Blob>();
    deleteResult = new Subject<ToolCallCleanupResult>();
    cleanup = {
      export: vi.fn(() => exportResult),
      delete: vi.fn(() => deleteResult),
    };
    fileSaver = { save: vi.fn() };

    await TestBed.configureTestingModule({
      imports: [ToolCallCleanupPage],
      providers: [
        { provide: ToolCallCleanupService, useValue: cleanup },
        { provide: BrowserFileSaver, useValue: fileSaver },
      ],
    }).compileComponents();

    fixture = TestBed.createComponent(ToolCallCleanupPage);
    fixture.detectChanges();
  });

  function element(): HTMLElement {
    return fixture.nativeElement as HTMLElement;
  }

  function pick(date: string): void {
    const input = element().querySelector('input') as HTMLInputElement;
    input.value = date;
    input.dispatchEvent(new Event('input'));
    fixture.detectChanges();
  }

  function button(label: string): HTMLButtonElement {
    return Array.from(element().querySelectorAll('button')).find(
      candidate => candidate.textContent?.trim() === label,
    ) as HTMLButtonElement;
  }

  function exportFor(date: string): void {
    pick(date);
    button('Export').click();
    exportResult.next(new Blob(['zip']));
    exportResult.complete();
    exportResult = new Subject<Blob>();
    fixture.detectChanges();
  }

  it('picks the date with a date picker and shows it in EU order', () => {
    expect((element().querySelector('input') as HTMLInputElement).type).toBe(
      'date',
    );
    expect(button('Export').disabled).toBe(true);

    pick('2026-11-01');

    expect(button('Export').disabled).toBe(false);
    expect(element().textContent).toContain('Cutoff: 00:00 on 01.11.2026');
  });

  it('keeps Delete off until the export for that date downloaded', () => {
    pick('2026-11-01');
    expect(button('Delete').disabled).toBe(true);

    button('Export').click();
    fixture.detectChanges();
    expect(button('Delete').disabled).toBe(true);

    exportResult.next(new Blob(['zip']));
    fixture.detectChanges();

    expect(fileSaver.save).toHaveBeenCalledWith(
      expect.any(Blob),
      'tool-calls-before-01.11.2026.zip',
    );
    expect(cleanup.export).toHaveBeenCalledWith({
      label: '01.11.2026',
      before: new Date(2026, 10, 1).toISOString(),
    });
    expect(button('Delete').disabled).toBe(false);
    expect(element().textContent).toContain('Delete is now enabled for 01.11.2026');
  });

  it('turns Delete off again when the date changes', () => {
    exportFor('2026-11-01');
    expect(button('Delete').disabled).toBe(false);

    pick('2026-11-02');
    expect(button('Delete').disabled).toBe(true);

    pick('2026-11-01');
    expect(button('Delete').disabled).toBe(true);
  });

  it('keeps Delete off when the export failed', () => {
    pick('2026-11-01');
    button('Export').click();
    exportResult.error(new Error('failed'));
    fixture.detectChanges();

    expect(button('Delete').disabled).toBe(true);
    expect(element().textContent).toContain('The export failed');
  });

  it('deletes only after confirming and shows what was removed', () => {
    exportFor('2026-11-01');

    button('Delete').click();
    fixture.detectChanges();
    expect(cleanup.delete).not.toHaveBeenCalled();
    expect(element().textContent).toContain(
      "Delete tool call events before 01.11.2026? This can't be undone.",
    );

    button('Confirm delete').click();
    fixture.detectChanges();
    expect(cleanup.delete).toHaveBeenCalledOnce();
    expect(button('Deleting…').disabled).toBe(true);

    deleteResult.next({
      deletedEvents: 3,
      deletedToolCallEntries: 2,
      deletedOutboxRows: 7,
      freedBytes: 2048,
    });
    fixture.detectChanges();

    const text = element().textContent ?? '';
    expect(text).toContain('Deleted tool calls before 01.11.2026');
    expect(text).toContain('3 tool call events');
    expect(text).toContain('2 tool call rows');
    expect(text).toContain('7 sent outbox messages');
    expect(text).toContain('2.0 KB freed');
  });

  it('cancels the delete without calling the API', () => {
    exportFor('2026-11-01');

    button('Delete').click();
    fixture.detectChanges();
    button('Cancel').click();
    fixture.detectChanges();

    expect(cleanup.delete).not.toHaveBeenCalled();
    expect(element().textContent).not.toContain("This can't be undone.");
  });
});
