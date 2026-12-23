import { inject } from '@angular/core';
import { CanDeactivateFn } from '@angular/router';
import { map } from 'rxjs';
import { DialogButton } from '../models/dialog-config.model';
import { DialogHelperService } from '../services/dialog-helper.service';

/**
 * Komponenta koja zna da li ima nesačuvane izmjene (najčešće: form.dirty && !saving).
 */
export interface HasUnsavedChanges {
  hasUnsavedChanges(): boolean;
}

/**
 * CanDeactivate guard: asks the user before leaving a page with unsaved changes
 * (fit-confirm-dialog through DialogHelperService). "Yes" → leaves the page, "No" → stays.
 *
 * Route:
 *   { path: 'items/:id/edit', component: ItemEditComponent, canDeactivate: [unsavedChangesGuard] }
 *
 * The guard covers navigation INSIDE the app (a link, the browser's back button). Closing the tab or
 * a refresh is caught by the component through 'window:beforeunload' (@HostListener in the component).
 */
export const unsavedChangesGuard: CanDeactivateFn<HasUnsavedChanges> = (component) => {
  if (!component.hasUnsavedChanges()) {
    return true;
  }

  return inject(DialogHelperService)
    .confirmUnsavedChanges()
    .pipe(map((result) => result?.button === DialogButton.YES));
};
