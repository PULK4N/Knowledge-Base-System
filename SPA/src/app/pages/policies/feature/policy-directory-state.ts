import { Injectable, signal } from '@angular/core';

@Injectable()
export class PolicyDirectoryState {
  readonly count = signal<number | null>(null);
}
