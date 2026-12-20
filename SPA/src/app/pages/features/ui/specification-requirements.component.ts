import {
  ChangeDetectionStrategy,
  Component,
  computed,
  input,
  output,
  signal,
} from '@angular/core';
import { FormsModule } from '@angular/forms';
import {
  ListControlOption,
  ListControlsComponent,
} from '../../../shared/list-controls/list-controls.component';
import { ListSortDirection } from '../../../shared/list-state/list-state';
import {
  Feature,
  Requirement,
  RequirementType,
  Specification,
  SpecificationAction,
} from '../data-access/feature.models';
import { MarkdownContentComponent } from '../../skills/ui/markdown-content.component';
import { OriginLinkComponent } from './origin-link.component';
import { OriginLinkPipe } from './origin-link.pipe';
import { ScrollIntoViewDirective } from './scroll-into-view.directive';
import { itemAnchor } from './specification-origin';
import { REQUIREMENT_TYPES, isWebLink } from './specification-labels';
import { sortRequirementsByLabel } from './specification-requirement-sort';

/** The only sort; the direction box picks the order. */
const REQUIREMENT_SORT_OPTIONS: readonly ListControlOption[] = [{ value: 'label', label: 'External ID' }];

/** What the add and edit forms send. */
interface RequirementFormValues {
  readonly type: RequirementType;
  readonly externalId: string;
  readonly source: string;
  readonly description: string;
  readonly comment: string;
}

interface RequirementGroup {
  readonly type: RequirementType;
  readonly label: string;
  readonly requirements: readonly Requirement[];
}

/**
 * Shows the requirements of a plan or of the feature grouped by type and sorted
 * by label, with the definitions of done that fulfil each, and emits add, update
 * and remove changes.
 */
@Component({
  selector: 'app-specification-requirements',
  imports: [FormsModule, ListControlsComponent, MarkdownContentComponent, OriginLinkComponent, OriginLinkPipe, ScrollIntoViewDirective],
  templateUrl: './specification-requirements.component.html',
  styleUrl: './feature-specification.css',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class SpecificationRequirementsComponent {
  readonly specification = input.required<Specification>();
  /** Set on the feature screen so copies show their origin link. */
  readonly feature = input<Feature | null>(null);
  readonly saving = input(false);
  /** The element ID the page was opened with, to scroll to that item. */
  readonly fragment = input<string | null>(null);

  readonly action = output<SpecificationAction>();

  protected readonly types = REQUIREMENT_TYPES;
  protected readonly anchor = itemAnchor;
  protected readonly isWebLink = isWebLink;
  protected readonly emptyBlocks = [];
  protected readonly adding = signal(false);
  protected readonly editingId = signal<string | null>(null);
  protected readonly confirmingRemovalId = signal<string | null>(null);
  protected readonly sortOptions = REQUIREMENT_SORT_OPTIONS;
  protected readonly direction = signal<ListSortDirection>('Ascending');

  protected readonly groups = computed<readonly RequirementGroup[]>(() => {
    const sorted = sortRequirementsByLabel(this.specification().requirements, this.direction());
    return REQUIREMENT_TYPES.map(type => ({
      type: type.value,
      label: type.label,
      requirements: sorted.filter(item => item.type === type.value),
    })).filter(group => group.requirements.length > 0);
  });

  /** Labels of the definitions of done that fulfil each requirement. */
  protected readonly fulfilledBy = computed(() => {
    const result = new Map<string, string[]>();
    for (const definitionOfDone of this.specification().definitionsOfDone)
      for (const requirementId of definitionOfDone.requirementIds)
        result.set(requirementId, [...(result.get(requirementId) ?? []), definitionOfDone.label]);
    return result;
  });

  protected add(values: RequirementFormValues): void {
    this.action.emit({ kind: 'add-requirements', requirements: [trimmed(values)] });
    this.adding.set(false);
  }

  protected update(id: string, values: RequirementFormValues): void {
    this.action.emit({ kind: 'update-requirements', requirements: [{ id, ...trimmed(values) }] });
    this.editingId.set(null);
  }

  protected remove(id: string): void {
    this.action.emit({ kind: 'remove-requirements', requirementIds: [id] });
    this.confirmingRemovalId.set(null);
  }
}

function trimmed(values: RequirementFormValues): RequirementFormValues {
  return {
    type: values.type,
    externalId: (values.externalId ?? '').trim(),
    source: (values.source ?? '').trim(),
    description: (values.description ?? '').trim(),
    comment: (values.comment ?? '').trim(),
  };
}
