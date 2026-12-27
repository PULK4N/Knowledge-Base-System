import { AsyncPipe } from '@angular/common';
import { ChangeDetectionStrategy, Component, inject } from '@angular/core';
import { ActivatedRoute, Router, RouterLink } from '@angular/router';
import { Observable, Subject, catchError, combineLatest, forkJoin, map, of, startWith, switchMap, take, tap } from 'rxjs';
import { LoadState } from '../../../core/http/load-state';
import { Agent, AgentHierarchy } from '../../administration/data-access/agents.models';
import { AgentsService } from '../../administration/data-access/agents.service';
import { PolicyProjectSummary } from '../../policies/data-access/policy.models';
import { PolicyService } from '../../policies/data-access/policy.service';
import { ProjectSandboxService } from '../../projects/data-access/project-sandbox.service';
import { MutationRequest, mutationStates } from '../../projects/ui/mutation-state';
import { Schedule } from '../data-access/schedule.models';
import { ScheduleService } from '../data-access/schedule.service';
import { SequenceService } from '../data-access/sequence.service';
import { taskErrorMessage } from '../data-access/task-error';
import { hasEnded } from '../ui/schedule-text';
import { TaskSubmission, TaskTiming } from '../ui/task-draft';
import { TaskProject, taskProjects } from '../ui/task-project';
import { TaskFormComponent } from './task-form.component';
import { readProjectId } from './task-list-state';

interface EditorData {
  readonly schedule: Schedule | null;
  /** Projects with a repository folder, or with a sandbox whose container is kept running. */
  readonly projects: readonly TaskProject[];
  readonly agents: readonly Agent[];
  readonly hierarchy: AgentHierarchy;
}

const TIMINGS: readonly TaskTiming[] = ['now', 'once', 'recurring'];

/** Starts a sequence, creates a schedule, or changes the schedule in the URL. */
@Component({
  selector: 'app-task-editor-page',
  imports: [AsyncPipe, RouterLink, TaskFormComponent],
  templateUrl: './task-editor.page.html',
  styleUrls: ['../../projects/ui/project-pages.css', '../ui/task-details.css'],
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class TaskEditorPage {
  private readonly router = inject(Router);
  private readonly schedules = inject(ScheduleService);
  private readonly sequences = inject(SequenceService);
  private readonly sandboxes = inject(ProjectSandboxService);
  private readonly policies = inject(PolicyService);
  private readonly agents = inject(AgentsService);
  private readonly saves = new Subject<MutationRequest<'save'>>();
  private readonly route = inject(ActivatedRoute);

  protected readonly hasEnded = hasEnded;

  /** Loaded once, so a refresh never replaces what the user is typing. */
  private readonly state$: Observable<LoadState<EditorData>> = this.route.paramMap.pipe(
    switchMap(params =>
      this.load(params.get('scheduleId')).pipe(
        map(data => ({ status: 'success', data }) as const),
        startWith({ status: 'loading' } as const),
        catchError(error => of({ status: 'error', message: taskErrorMessage(error) } as const)),
      ),
    ),
  );

  protected readonly vm$ = combineLatest({
    state: this.state$,
    save: mutationStates(this.saves, taskErrorMessage),
    preset: this.route.queryParamMap.pipe(
      map(params => ({
        projectId: readProjectId(params),
        timing: TIMINGS.find(timing => timing === params.get('when')) ?? 'now',
      })),
    ),
  });

  protected save(schedule: Schedule | null, submission: TaskSubmission): void {
    this.saves.next({ kind: 'save', request: this.send(schedule, submission) });
  }

  private send(schedule: Schedule | null, submission: TaskSubmission): Observable<unknown> {
    if (submission.kind === 'start') {
      return this.sequences
        .start(submission.request)
        .pipe(tap(taskId => void this.router.navigate(['/tasks/executions', taskId])));
    }

    const saved$ = schedule
      ? this.schedules.update(schedule.id, schedule.revision, submission.input)
      : this.schedules.create(submission.input);
    return saved$.pipe(tap(saved => void this.router.navigate(['/tasks/schedules', saved.id])));
  }

  private load(scheduleId: string | null): Observable<EditorData> {
    const projects$ = this.policies.searchProjects({ page: 1, pageSize: 100, search: '' }).pipe(
      take(1),
      map(result => result.items),
      catchError(() => of([] as readonly PolicyProjectSummary[])),
    );
    return forkJoin({
      schedule: scheduleId ? this.schedules.get(scheduleId) : of(null),
      projects: forkJoin([this.sandboxes.managedTargets(), projects$]).pipe(
        map(([targets, projects]) => taskProjects(targets, projects)),
      ),
      agents: this.agents.watchAll().pipe(take(1)),
      hierarchy: this.agents.hierarchy(),
    });
  }
}
