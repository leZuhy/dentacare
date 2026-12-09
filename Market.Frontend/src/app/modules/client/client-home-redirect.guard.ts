import { inject } from '@angular/core';
import { CanActivateFn, Router } from '@angular/router';
import { CurrentUserService } from '../../core/services/auth/current-user.service';

/**
 * /client without a path: a patient goes to the dashboard, a dentist to "My schedule"
 * (both from getDefaultRoute). Anyone else sees the old client home page.
 */
export const clientHomeRedirectGuard: CanActivateFn = () => {
  const currentUser = inject(CurrentUserService);
  const router = inject(Router);

  if (currentUser.isPatient() || currentUser.isDentist()) {
    return router.createUrlTree([currentUser.getDefaultRoute()]);
  }
  return true;
};
