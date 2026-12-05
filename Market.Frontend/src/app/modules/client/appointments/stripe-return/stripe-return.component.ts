import { Component, DestroyRef, inject, OnInit } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { HttpErrorResponse } from '@angular/common/http';
import { ActivatedRoute, Router } from '@angular/router';
import { TranslateService } from '@ngx-translate/core';
import { AppointmentsApiService } from '../../../../api-services/appointments/appointments-api.service';
import { getErrorMessage } from '../../../../core/interceptors/error-logging-interceptor.service';
import { ToasterService } from '../../../../core/services/toaster.service';

/**
 * Stripe sends the browser here after a successful card payment
 * (/client/appointments/:id/stripe-return?session_id=cs_test_..., Patient only).
 *
 * The page asks the server to confirm the payment once, shows a message and always
 * ends on the appointment details. replaceUrl: "Back" does not return to this page.
 */
@Component({
  selector: 'app-stripe-return',
  standalone: false,
  templateUrl: './stripe-return.component.html',
  styleUrl: './stripe-return.component.scss'
})
export class StripeReturnComponent implements OnInit {
  private api = inject(AppointmentsApiService);
  private route = inject(ActivatedRoute);
  private router = inject(Router);
  private destroyRef = inject(DestroyRef);
  private toaster = inject(ToasterService);
  private translate = inject(TranslateService);

  ngOnInit(): void {
    // snapshot is enough: this page is shown only once and then left
    const raw = this.route.snapshot.paramMap.get('id') ?? '';
    const sessionId = this.route.snapshot.queryParamMap.get('session_id') ?? '';

    if (!/^\d+$/.test(raw) || Number(raw) < 1) {
      // not an appointment id: go to the list
      this.router.navigate(['/client/appointments'], { replaceUrl: true });
      return;
    }
    const appointmentId = Number(raw);

    if (!sessionId) {
      this.toaster.error(this.translate.instant('CLIENT.APPOINTMENTS.INVOICE.STRIPE_MISSING_SESSION'));
      this.goToDetails(appointmentId);
      return;
    }

    this.api
      .confirmStripePayment(appointmentId, sessionId)
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe({
        next: () => {
          this.toaster.success(this.translate.instant('CLIENT.APPOINTMENTS.INVOICE.PAID_CARD_SUCCESS'));
          this.goToDetails(appointmentId);
        },
        error: (err: HttpErrorResponse) => {
          if (err.status === 404) {
            this.toaster.error(this.translate.instant('CLIENT.APPOINTMENTS.INVOICE.NOT_AVAILABLE'));
          } else if (err.status !== 401 && err.status !== 403) {
            // 409 (not paid, another invoice, paid in another way), 400 and others: the server's message
            this.toaster.error(getErrorMessage(err));
          }
          this.goToDetails(appointmentId);
        }
      });
  }

  /** The details page reloads the invoice, so it shows "Paid" (or still "Unpaid"). */
  private goToDetails(appointmentId: number): void {
    this.router.navigate(['/client/appointments', appointmentId], { replaceUrl: true });
  }
}
