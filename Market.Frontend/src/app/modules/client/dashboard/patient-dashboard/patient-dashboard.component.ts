import { Component, DestroyRef, inject, OnInit } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { HttpErrorResponse } from '@angular/common/http';
import { DashboardApiService } from '../../../../api-services/dashboard/dashboard-api.service';
import {
  GetPatientDashboardQueryDto,
  PatientDashboardLoyaltyDto
} from '../../../../api-services/dashboard/dashboard-api.model';
import { getErrorMessage } from '../../../../core/interceptors/error-logging-interceptor.service';
import { loyaltyProgressPercent } from '../../../shared/utils/loyalty-progress';

/**
 * Patient dashboard (/client/dashboard, Patient only): the patient's home page after login.
 * Reminder for appointments in the next 24 h, the next appointment, loyalty tier with progress,
 * and the number of unpaid invoices. All data comes from one request (GET api/dashboard/patient).
 */
@Component({
  selector: 'app-patient-dashboard',
  standalone: false,
  templateUrl: './patient-dashboard.component.html',
  styleUrl: './patient-dashboard.component.scss'
})
export class PatientDashboardComponent implements OnInit {
  private api = inject(DashboardApiService);
  private destroyRef = inject(DestroyRef);

  dashboard: GetPatientDashboardQueryDto | null = null;
  isLoading = false;
  errorMessage: string | null = null;

  ngOnInit(): void {
    this.load();
  }

  /** Also used by the "Try again" button. */
  load(): void {
    this.isLoading = true;
    this.errorMessage = null;

    this.api
      .getPatient()
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe({
        next: (dashboard) => {
          this.dashboard = dashboard;
          this.isLoading = false;
        },
        error: (err: HttpErrorResponse) => {
          this.errorMessage = getErrorMessage(err);
          this.isLoading = false;
        }
      });
  }

  /** 0–100 for the progress bar, null on the highest tier (no bar). */
  progressPercent(loyalty: PatientDashboardLoyaltyDto): number | null {
    return loyaltyProgressPercent(
      loyalty.pointsBalance,
      loyalty.currentTierMinPoints,
      loyalty.pointsToNextTier
    );
  }
}
