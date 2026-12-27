import { AsyncPipe, DatePipe } from '@angular/common';
import {
  ChangeDetectionStrategy,
  Component,
  computed,
  inject,
  input,
  linkedSignal,
  output,
  signal,
} from '@angular/core';
import { toObservable } from '@angular/core/rxjs-interop';
import { Observable, catchError, debounceTime, distinctUntilChanged, map, of, startWith, switchMap } from 'rxjs';
import { LoadState } from '../../../core/http/load-state';
import { Agent, AgentHierarchy } from '../../administration/data-access/agents.models';
import { ChatProject } from '../../projects/ui/project-sandbox';
import { Schedule } from '../data-access/schedule.models';
import { ScheduleService } from '../data-access/schedule.service';
import { taskErrorMessage } from '../data-access/task-error';
import { SequenceStepsComponent } from '../ui/sequence-steps.component';
import {
  TaskDraft,
  TaskSubmission,
  TaskTiming,
  changeProject,
  draftError,
  draftFrom,
  newDraft,
  timeZones,
  toSubmission,
} from '../ui/task-draft';

const TIMINGS: readonly { readonly value: TaskTiming; readonly label: string }[] = [
  { value: 'now', label: 'Now' },
  { value: 'once', label: 'Once, later' },
  { value: 'recurring', label: 'Repeat' },
];

/** The editor for starting a sequence, creating a schedule and changing one. */
@Component({
  selector: 'app-task-form',
  imports: [AsyncPipe, DatePipe, SequenceStepsComponent],
  templateUrl: './task-form.component.html',
  styleUrls: ['../../projects/ui/project-pages.css', './task-form.component.css'],
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class TaskFormComponent {
  private readonly schedules = inject(ScheduleService);

  readonly projects = input.required<readonly ChatProject[]>();
  readonly agents = input.required<readonly Agent[]>();
  readonly hierarchy = input.required<AgentHierarchy>();
  /** The schedule being changed, or null for a new task. */
  readonly schedule = input<Schedule | null>(null);
  /** Preselected for a new task; an empty or unknown project means the first one. */
  readonly projectId = input('');
  readonly timing = input<TaskTiming>('now');
  readonly saving = input(false);
  readonly submitted = output<TaskSubmission>();

  protected readonly draft = linkedSignal<TaskDraft>(() => {
    const schedule = this.schedule();
    if (schedule) return draftFrom(schedule);
    const projects = this.projects();
    const project = projects.find(item => item.id === this.projectId()) ?? projects[0];
    return newDraft(project?.id ?? '', this.timing(), project?.targets ?? []);
  });
  /** Set by a refused submit; it goes away with the next change. */
  protected readonly error = signal<string | null>(null);

  /** A saved schedule cannot turn into a task that starts now. */
  protected readonly timings = computed(() =>
    this.schedule() ? TIMINGS.filter(timing => timing.value !== 'now') : TIMINGS,
  );
  protected readonly targets = computed(() => this.targetsOf(this.draft().projectId));
  protected readonly timeZones = computed(() => timeZones(this.draft().timeZone));

  private readonly cronRequest = computed(() => {
    const { timing, cron, timeZone } = this.draft();
    return timing === 'recurring' && cron.trim() ? { cron: cron.trim(), timeZone } : null;
  });

  protected readonly preview$: Observable<LoadState<readonly string[]> | null> = toObservable(
    this.cronRequest,
  ).pipe(
    distinctUntilChanged((left, right) => left?.cron === right?.cron && left?.timeZone === right?.timeZone),
    debounceTime(300),
    switchMap(request =>
      request
        ? this.schedules.preview(request.cron, request.timeZone).pipe(
            map(data => ({ status: 'success', data }) as const),
            startWith({ status: 'loading' } as const),
            catchError(error => of({ status: 'error', message: taskErrorMessage(error) } as const)),
          )
        : of(null),
    ),
  );

  protected change(change: Partial<TaskDraft>): void {
    this.error.set(null);
    this.draft.update(draft => ({ ...draft, ...change }));
  }

  protected selectProject(projectId: string): void {
    this.error.set(null);
    this.draft.update(draft => changeProject(draft, projectId, this.targetsOf(projectId)));
  }

  protected submit(): void {
    const error = draftError(this.draft(), new Date());
    this.error.set(error);
    if (!error) this.submitted.emit(toSubmission(this.draft()));
  }

  private targetsOf(projectId: string): ChatProject['targets'] {
    return this.projects().find(project => project.id === projectId)?.targets ?? [];
  }
}
