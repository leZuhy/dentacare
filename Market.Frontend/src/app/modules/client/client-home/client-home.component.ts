import { Component, inject } from '@angular/core';
import { CurrentUserService } from '../../../core/services/auth/current-user.service';

/**
 * Page on /client for users without their own home page there (e.g. the admin);
 * clientHomeRedirectGuard sends patients and dentists to their home pages.
 */
@Component({
  selector: 'app-client-home',
  standalone: false,
  templateUrl: './client-home.component.html',
  styleUrl: './client-home.component.scss',
})
export class ClientHomeComponent {
  private currentUserService = inject(CurrentUserService);
  protected currentUser = this.currentUserService.currentUser;
  /** only a patient has "My appointments" */
  protected isPatient = this.currentUserService.isPatient;
  /** only a dentist has "My schedule" */
  protected isDentist = this.currentUserService.isDentist;
}
