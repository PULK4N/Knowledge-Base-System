import { DOCUMENT } from '@angular/common';
import { Injectable, inject } from '@angular/core';

const URL_LIFETIME_MS = 60_000;

/** Hands a downloaded file to the browser as if the user had clicked a download link. */
@Injectable({ providedIn: 'root' })
export class BrowserFileSaver {
  private readonly document = inject(DOCUMENT);

  save(file: Blob, fileName: string): void {
    const browserWindow = this.document.defaultView;
    if (!browserWindow) return;

    const url = browserWindow.URL.createObjectURL(file);
    const link = this.document.createElement('a');
    link.href = url;
    link.download = fileName;
    link.click();
    // Revoking right away can cancel the download in some browsers.
    browserWindow.setTimeout(
      () => browserWindow.URL.revokeObjectURL(url),
      URL_LIFETIME_MS,
    );
  }
}
