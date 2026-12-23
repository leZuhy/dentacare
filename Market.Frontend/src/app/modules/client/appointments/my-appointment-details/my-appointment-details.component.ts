import { Component, DestroyRef, HostListener, inject, OnInit } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { DecimalPipe, Location } from '@angular/common';
import { HttpErrorResponse } from '@angular/common/http';
import { FormControl, FormGroup, Validators } from '@angular/forms';
import { MatDialog } from '@angular/material/dialog';
import { ActivatedRoute, Router } from '@angular/router';
import { TranslateService } from '@ngx-translate/core';
import { catchError, EMPTY, filter, forkJoin, Observable, of, Subject, switchMap, tap } from 'rxjs';
import { environment } from '../../../../../environments/environment';
import { AppointmentsApiService } from '../../../../api-services/appointments/appointments-api.service';
import { ClinicSettingsApiService } from '../../../../api-services/clinic-settings/clinic-settings-api.service';
import {
  GetAppointmentInvoiceQueryDto,
  GetMyAppointmentByIdQueryDto
} from '../../../../api-services/appointments/appointments-api.model';
import { DentistRatingsApiService } from '../../../../api-services/dentist-ratings/dentist-ratings-api.service';
import {
  GetDentistRatingByAppointmentQueryDto,
  UpsertDentistRatingCommand
} from '../../../../api-services/dentist-ratings/dentist-ratings-api.model';
import { BaseComponent } from '../../../../core/components/base-classes/base-component';
import { applyServerErrors } from '../../../../core/forms/server-errors';
import { getErrorMessage } from '../../../../core/interceptors/error-logging-interceptor.service';
import { DENTIST_RATING_CONSTRAINTS } from '../../../shared/dentist-rating-constraints';
import { ToasterService } from '../../../../core/services/toaster.service';
import { DialogButton } from '../../../shared/models/dialog-config.model';
import { ClinicTimePipe } from '../../../shared/pipes/clinic-time.pipe';
import { DialogHelperService } from '../../../shared/services/dialog-helper.service';
import { isTooLateToCancel } from '../../../shared/utils/appointment-cancellation';
import {
  RescheduleAppointmentDialogComponent,
  RescheduleAppointmentDialogData
} from '../reschedule-appointment-dialog/reschedule-appointment-dialog.component';

/**
 * Lists that open this page; the "Back" button only goes to one of them (see readBackTarget).
 * label = translation key of the button text.
 */
const APPOINTMENTS_LIST = { url: '/client/appointments', label: 'CLIENT.APPOINTMENTS.BACK_TO_LIST' };
const INVOICES_LIST = { url: '/client/invoices', label: 'CLIENT.APPOINTMENTS.BACK_TO_INVOICES' };

/** Where the "Back" button goes and what it says. */
interface BackTarget {
  url: string;
  label: string;
}

/** Typed rating form. C#: like a class with one property per field. */
interface RatingForm {
  /** null = no star chosen yet */
  score: FormControl<number | null>;
  comment: FormControl<string>;
}

/**
 * Details of one appointment of the logged-in patient (/client/appointments/:id, Patient only).
 *
 * The server returns 404 both for a missing appointment and for someone else's appointment,
 * so the page shows the same "not found" message in both cases.
 */
@Component({
  selector: 'app-my-appointment-details',
  standalone: false,
  templateUrl: './my-appointment-details.component.html',
  styleUrl: './my-appointment-details.component.scss',
  // the pipes are also needed in TypeScript (text of the confirm dialogs), so they are provided
  // here and injected like a service; these instances live only as long as this component
  providers: [ClinicTimePipe, DecimalPipe]
})
export class MyAppointmentDetailsComponent extends BaseComponent implements OnInit {
  private api = inject(AppointmentsApiService);
  private route = inject(ActivatedRoute);
  private router = inject(Router);
  private location = inject(Location);
  private destroyRef = inject(DestroyRef);
  private dialogHelper = inject(DialogHelperService);
  private toaster = inject(ToasterService);
  private translate = inject(TranslateService);
  private clinicTime = inject(ClinicTimePipe);
  private decimal = inject(DecimalPipe);
  private dialog = inject(MatDialog);
  private ratingsApi = inject(DentistRatingsApiService);
  private clinicSettingsApi = inject(ClinicSettingsApiService);

  appointment: GetMyAppointmentByIdQueryDto | null = null;
  /** true after a 404 (or an id in the URL that is not a number) */
  notFound = false;

  /** cancellation deadline in hours, from the server; null when it could not be loaded */
  cancellationMinHours: number | null = null;
  /** true while POST .../cancel is running, so the button cannot be clicked twice */
  isCancelling = false;

  /** columns of the services table */
  readonly displayedColumns = ['name', 'price'];

  /** invoice of a Completed appointment; loaded after the appointment details */
  invoice: GetAppointmentInvoiceQueryDto | null = null;
  isInvoiceLoading = false;
  /** true after a 404: older completed appointments have no invoice */
  invoiceNotAvailable = false;
  /** message for other errors (401 and 403 are handled by the interceptors) */
  invoiceErrorMessage: string | null = null;
  /** columns of the invoice items table */
  readonly invoiceColumns = ['serviceName', 'priceBam'];

  /** must match Clinic:PaymentCurrencies in appsettings.json */
  readonly paymentCurrencies = environment.clinic.paymentCurrencies;
  /**
   * Currency toggle. It always shows the INVOICE's currency (set in syncCurrencyControl);
   * a click by the user sends PUT .../invoice/currency.
   */
  readonly currencyControl = new FormControl<string>(this.paymentCurrencies[0], { nonNullable: true });
  /** true while PUT .../invoice/currency and the reload of the invoice are running */
  isChangingCurrency = false;
  /** true while POST .../invoice/payment is running, so the invoice cannot be paid twice */
  isPaying = false;
  /**
   * true while POST .../invoice/stripe-checkout is running and after it, while the browser
   * goes to the Stripe page (the page is left, so it is not set back to false on success)
   */
  isRedirectingToStripe = false;
  /** true while the patient can still pay on the Stripe page: no other payment and no currency change */
  isCardPaymentOpen = false;
  /** the next load of the invoice closes the open card payment instead of only checking it */
  private giveUpCardPayment = false;

  // === rating (#28): only for a Completed appointment, loaded after the details ===
  readonly ratingLimits = DENTIST_RATING_CONSTRAINTS;
  /** [1, 2, 3, 4, 5]: one button per star (C#: Enumerable.Range(1, 5)) */
  readonly starOptions = Array.from(
    { length: this.ratingLimits.scoreMax - this.ratingLimits.scoreMin + 1 },
    (_, i) => this.ratingLimits.scoreMin + i
  );
  /** null = not rated yet (GET returned 404) or still loading */
  rating: GetDentistRatingByAppointmentQueryDto | null = null;
  isRatingLoading = false;
  /** true after GET loaded (200 or 404): the form can be shown */
  isRatingLoaded = false;
  /** message for other errors of GET (401 and 403 are handled by the interceptors) */
  ratingErrorMessage: string | null = null;
  /** general message of the last PUT (e.g. 400), shown above the form */
  ratingSaveError: string | null = null;
  /** true after PUT returned 404: the appointment is gone (or is someone else's) */
  ratingAppointmentUnavailable = false;
  /** true while PUT .../rating runs, so it cannot be sent twice */
  isSavingRating = false;

  readonly ratingForm = new FormGroup<RatingForm>({
    score: new FormControl<number | null>(null, [
      Validators.required,
      Validators.min(this.ratingLimits.scoreMin),
      Validators.max(this.ratingLimits.scoreMax)
    ]),
    comment: new FormControl('', {
      nonNullable: true,
      validators: [Validators.maxLength(this.ratingLimits.commentMaxLength)]
    })
  });

  private id: number | null = null;
  /** every next() = "load the appointment this.id" (also used by "Try again") */
  private readonly load$ = new Subject<void>();
  /** every next(id) = "load the invoice of appointment id" */
  private readonly loadInvoice$ = new Subject<number>();
  /** every next(id) = "create a Stripe session for the invoice of appointment id and go there" */
  private readonly stripeCheckout$ = new Subject<number>();
  /** every next(id) = "load the rating of appointment id" */
  private readonly loadRating$ = new Subject<number>();
  /** every next(command) = "send this rating"; see ngOnInit */
  private readonly saveRating$ = new Subject<UpsertDentistRatingCommand>();

  /** "Back" button: "my appointments" by default, "my invoices" when opened from that list */
  backTarget: BackTarget = APPOINTMENTS_LIST;

  ngOnInit(): void {
    // read once, before any navigation on this page (e.g. removing ?payment) replaces the state
    this.backTarget = this.readBackTarget();

    // Stripe sends the patient back here with ?payment=cancelled when they give up on its page.
    // The parameter is removed (replaceUrl), so F5 does not give up a new card payment.
    if (this.route.snapshot.queryParamMap.get('payment') === 'cancelled') {
      this.giveUpCardPayment = true;
      this.router.navigate([], {
        relativeTo: this.route,
        queryParams: { payment: null },
        queryParamsHandling: 'merge',
        replaceUrl: true
      });
    }

    // switchMap: when the id changes, the old request is cancelled
    this.load$
      .pipe(
        tap(() => {
          this.startLoading();
          this.notFound = false;
          this.resetInvoice();
          this.resetRating();
        }),
        switchMap(() =>
          // both requests run in parallel; without the settings the page still works,
          // because the server checks the deadline again
          forkJoin({
            appointment: this.api.getMyById(this.id!),
            settings: this.clinicSettingsApi.get().pipe(catchError(() => of(null)))
          }).pipe(
            catchError((err: HttpErrorResponse) => {
              this.appointment = null;
              if (err.status === 404) {
                this.notFound = true;
                this.stopLoading();
              } else {
                this.stopLoading(getErrorMessage(err));
              }
              return EMPTY;
            })
          )
        ),
        takeUntilDestroyed(this.destroyRef)
      )
      .subscribe(({ appointment, settings }) => {
        this.appointment = appointment;
        this.cancellationMinHours = settings?.cancellationMinHoursBefore ?? null;
        this.stopLoading();
        // only a completed visit has an invoice and can be rated
        if (appointment.status === 'Completed') {
          this.loadInvoice$.next(appointment.id);
          this.loadRating$.next(appointment.id);
        }
      });

    // Rating: 200 -> form filled with the rating, 404 -> not rated yet (empty form, no toast)
    this.loadRating$
      .pipe(
        tap(() => {
          this.isRatingLoading = true;
          this.isRatingLoaded = false;
          this.ratingErrorMessage = null;
        }),
        switchMap((appointmentId) =>
          this.ratingsApi.getByAppointment(appointmentId).pipe(
            catchError((err: HttpErrorResponse) => {
              this.isRatingLoading = false;
              if (err.status === 404) {
                this.showRating(null);
              } else if (err.status !== 401 && err.status !== 403) {
                this.ratingErrorMessage = getErrorMessage(err);
              }
              return EMPTY;
            })
          )
        ),
        takeUntilDestroyed(this.destroyRef)
      )
      .subscribe((rating) => {
        this.isRatingLoading = false;
        this.showRating(rating);
      });

    // Sending the rating. catchError is INSIDE switchMap, so an error ends only this request
    // and the patient can send again (an error outside would end the whole chain).
    this.saveRating$
      .pipe(
        tap(() => {
          this.isSavingRating = true;
          this.ratingSaveError = null;
        }),
        switchMap((command) => {
          const appointmentId = this.appointment!.id;
          return this.ratingsApi.upsert(appointmentId, command).pipe(
            catchError((err: HttpErrorResponse) => {
              this.isSavingRating = false;
              this.handleRatingError(err, appointmentId);
              return EMPTY;
            })
          );
        }),
        takeUntilDestroyed(this.destroyRef)
      )
      .subscribe(() => {
        // 201 (first rating) and 204 (change) are the same for the page
        const isChange = this.rating !== null;
        this.isSavingRating = false;
        this.toaster.success(
          this.translate.instant(
            isChange ? 'CLIENT.APPOINTMENTS.RATING.UPDATED' : 'CLIENT.APPOINTMENTS.RATING.CREATED'
          )
        );
        // the server is the source of truth: reload, so the dates are shown
        this.loadRating();
      });

    this.loadInvoice$
      .pipe(
        tap(() => {
          this.resetInvoice();
          this.isInvoiceLoading = true;
        }),
        switchMap((appointmentId) =>
          this.api.getInvoice(appointmentId).pipe(
            switchMap((invoice) => this.checkCardPayment(invoice)),
            // no toaster here: the card shows the state
            catchError((err: HttpErrorResponse) => {
              this.isInvoiceLoading = false;
              if (err.status === 404) {
                this.invoiceNotAvailable = true;
              } else if (err.status !== 401 && err.status !== 403) {
                this.invoiceErrorMessage = getErrorMessage(err);
              }
              return EMPTY;
            })
          )
        ),
        takeUntilDestroyed(this.destroyRef)
      )
      .subscribe((invoice) => {
        this.invoice = invoice;
        this.isInvoiceLoading = false;
        this.syncCurrencyControl();
      });

    // A click on another currency: PUT, then reload the invoice in the same chain,
    // so "Pay" stays disabled until the new amount is shown.
    this.currencyControl.valueChanges
      .pipe(
        filter((code) => !!this.invoice && code !== this.invoice.currencyCode),
        tap(() => {
          this.isChangingCurrency = true;
          this.syncCurrencyControl();
        }),
        switchMap((code) => {
          const appointmentId = this.invoice!.appointmentId;
          return this.api.changeInvoiceCurrency(appointmentId, code).pipe(
            switchMap(() => this.api.getInvoice(appointmentId)),
            // inside switchMap: an error ends only this request, not the whole chain
            catchError((err: HttpErrorResponse) => {
              this.isChangingCurrency = false;
              // the toggle goes back to the invoice's currency, not the clicked one
              this.syncCurrencyControl();
              if (err.status === 404) {
                // the same state as when the invoice could not be loaded
                this.invoice = null;
                this.invoiceNotAvailable = true;
              } else if (err.status !== 401 && err.status !== 403) {
                // 409 (e.g. already paid), 400 and others: the server's message and a reload
                this.toaster.error(getErrorMessage(err));
                this.loadInvoice();
              }
              return EMPTY;
            })
          );
        }),
        takeUntilDestroyed(this.destroyRef)
      )
      .subscribe((invoice) => {
        this.invoice = invoice;
        this.isChangingCurrency = false;
        this.syncCurrencyControl();
      });

    // "Pay by card": the server creates a Stripe session, then the browser goes to its page
    this.stripeCheckout$
      .pipe(
        tap(() => {
          this.isRedirectingToStripe = true;
          this.syncCurrencyControl();
        }),
        switchMap((appointmentId) =>
          this.api.createStripeCheckout(appointmentId).pipe(
            // inside switchMap: an error ends only this request, not the whole chain
            catchError((err: HttpErrorResponse) => {
              this.isRedirectingToStripe = false;
              this.syncCurrencyControl();
              if (err.status === 404) {
                // the same state as when the invoice could not be loaded
                this.invoice = null;
                this.invoiceNotAvailable = true;
              } else if (err.status !== 401 && err.status !== 403) {
                // 409 (already paid, Stripe not available) and others: the server's message and a reload
                this.toaster.error(getErrorMessage(err));
                this.loadInvoice();
              }
              return EMPTY;
            })
          )
        ),
        takeUntilDestroyed(this.destroyRef)
      )
      .subscribe((checkout) => {
        // the same tab; Stripe later sends the browser back to .../stripe-return or ?payment=cancelled
        window.location.href = checkout.url;
      });

    // paramMap (and not snapshot), so the page also reacts if only :id changes
    this.route.paramMap
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe((params) => {
        const raw = params.get('id') ?? '';
        // only digits, e.g. "abc" or "-1" is not sent to the server: it cannot exist anyway
        this.id = /^\d+$/.test(raw) && Number(raw) >= 1 ? Number(raw) : null;
        if (this.id === null) {
          this.appointment = null;
          this.notFound = true;
          return;
        }
        this.load();
      });
  }

  load(): void {
    this.load$.next();
  }

  /** "Try again" in the invoice card. */
  loadInvoice(): void {
    if (this.appointment) {
      this.loadInvoice$.next(this.appointment.id);
    }
  }

  /** Load (again) the rating of this appointment; also "Try again" in the rating card. */
  loadRating(): void {
    if (this.appointment) {
      this.loadRating$.next(this.appointment.id);
    }
  }

  /** Click (or Enter/Space) on a star: sets the score in the form. */
  selectScore(score: number): void {
    if (this.isSavingRating) {
      return;
    }
    const control = this.ratingForm.controls.score;
    control.setValue(score);
    control.markAsTouched();
  }

  /** "Rate" / "Save change": checks the form, then PUT .../rating. */
  onSaveRating(): void {
    this.ratingForm.markAllAsTouched();
    if (this.ratingForm.invalid || this.isSavingRating || !this.appointment) {
      return;
    }

    const value = this.ratingForm.getRawValue();
    const comment = value.comment.trim();
    this.saveRating$.next({
      // the score is required, so it is never null here
      score: value.score!,
      // only spaces = no comment (the server does the same)
      comment: comment === '' ? null : comment
    });
  }

  /**
   * 400 -> messages under the fields (applyServerErrors) and the general message above the form.
   * 404 -> "The appointment is not available." (it is gone or someone else's).
   * 409 -> server message (e.g. not Completed) and a reload of the rating.
   * 401/403 are handled by the interceptors.
   */
  private handleRatingError(err: HttpErrorResponse, appointmentId: number): void {
    if (err.status === 401 || err.status === 403) {
      return;
    }
    if (err.status === 400) {
      this.ratingSaveError = applyServerErrors(this.ratingForm, err);
    } else if (err.status === 404) {
      this.ratingAppointmentUnavailable = true;
    } else if (err.status === 409) {
      this.toaster.error(getErrorMessage(err));
      this.loadRating$.next(appointmentId);
    } else {
      this.toaster.error(getErrorMessage(err));
    }
  }

  /** Shows the loaded rating (or an empty form when null) and fills the form with it. */
  private showRating(rating: GetDentistRatingByAppointmentQueryDto | null): void {
    this.rating = rating;
    this.isRatingLoaded = true;
    this.ratingSaveError = null;
    this.ratingForm.reset({
      score: rating?.score ?? null,
      comment: rating?.comment ?? ''
    });
  }

  private resetRating(): void {
    this.rating = null;
    this.isRatingLoading = false;
    this.isRatingLoaded = false;
    this.ratingErrorMessage = null;
    this.ratingSaveError = null;
    this.ratingAppointmentUnavailable = false;
    this.isSavingRating = false;
  }

  /** "BAM" -> "KM", "EUR" -> "EUR"; a currency without a translation is shown as its code. */
  currencyLabel(code: string): string {
    const key = `CLIENT.APPOINTMENTS.INVOICE.CURRENCY.${code}`;
    const label = this.translate.instant(key);
    // instant() returns the key itself when there is no translation
    return label === key ? code : label;
  }

  /** Confirm dialog -> POST .../invoice/payment -> success message and invoice reload. */
  onPay(): void {
    const invoice = this.invoice;
    if (!invoice || this.isPaymentBusy) {
      return;
    }
    // the invoice's currency: the server checks that it was not changed in the meantime (409)
    const currencyCode = invoice.currencyCode;
    const message =
      currencyCode === 'BAM'
        ? 'CLIENT.APPOINTMENTS.INVOICE.PAY_CONFIRM_MESSAGE'
        : 'CLIENT.APPOINTMENTS.INVOICE.PAY_CONFIRM_MESSAGE_FOREIGN';

    this.dialogHelper
      .confirm('CLIENT.APPOINTMENTS.INVOICE.PAY_CONFIRM_TITLE', message, {
        amount: this.decimal.transform(invoice.amountInCurrency, '1.2-2'),
        currency: this.currencyLabel(currencyCode),
        amountBam: this.decimal.transform(invoice.totalBam, '1.2-2')
      })
      .pipe(
        filter((result) => result?.button === DialogButton.YES),
        tap(() => {
          this.isPaying = true;
          this.syncCurrencyControl();
        }),
        switchMap(() =>
          this.api.payInvoice(invoice.appointmentId, currencyCode).pipe(
            // inside switchMap: an error ends only this request, not the whole chain
            catchError((err: HttpErrorResponse) => {
              this.isPaying = false;
              this.syncCurrencyControl();
              if (err.status === 404) {
                // the same state as when the invoice could not be loaded
                this.invoice = null;
                this.invoiceNotAvailable = true;
              } else if (err.status === 409) {
                // probably already paid (e.g. in another tab): show the server's message and reload
                this.toaster.error(getErrorMessage(err));
                this.loadInvoice();
              } else if (err.status !== 401 && err.status !== 403) {
                this.toaster.error(getErrorMessage(err));
              }
              return EMPTY;
            })
          )
        ),
        takeUntilDestroyed(this.destroyRef)
      )
      .subscribe(() => {
        this.isPaying = false;
        this.syncCurrencyControl();
        this.toaster.success(this.translate.instant('CLIENT.APPOINTMENTS.INVOICE.PAID_SUCCESS'));
        // the server is the source of truth: reload, so the card shows "Paid" and the payment
        this.loadInvoice();
      });
  }

  /**
   * "Pay by card": no confirm dialog here, the patient confirms on the Stripe page.
   * The amount and currency are the ones locked on the invoice.
   */
  onPayWithCard(): void {
    if (!this.invoice || this.isPaymentBusy) {
      return;
    }
    this.stripeCheckout$.next(this.invoice.appointmentId);
  }

  /** "Give up" button: closes the open card payment and shows the invoice again. */
  onGiveUpCardPayment(): void {
    if (this.isPaymentBusy) {
      return;
    }
    this.giveUpCardPayment = true;
    this.loadInvoice();
  }

  /**
   * A card payment was started for this invoice: ask the server for its state (or give it up).
   * This way a payment is saved even when the patient closed the browser on the Stripe page.
   */
  private checkCardPayment(
    invoice: GetAppointmentInvoiceQueryDto
  ): Observable<GetAppointmentInvoiceQueryDto> {
    const isGivingUp = this.giveUpCardPayment;
    this.giveUpCardPayment = false;
    if (!invoice.hasStripeSession) {
      return of(invoice);
    }

    const id = invoice.appointmentId;
    const request$ = isGivingUp ? this.api.cancelStripePayment(id) : this.api.confirmStripePayment(id);

    return request$.pipe(
      switchMap(({ state }) => {
        this.isCardPaymentOpen = state === 'Open';
        if (state === 'Paid') {
          this.toaster.success(this.translate.instant('CLIENT.APPOINTMENTS.INVOICE.PAID_CARD_SUCCESS'));
          return this.api.getInvoice(id);
        }
        if (isGivingUp) {
          this.toaster.info(this.translate.instant('CLIENT.APPOINTMENTS.INVOICE.PAYMENT_CANCELLED'));
        }
        return of(invoice);
      }),
      catchError((err: HttpErrorResponse) => {
        // the state is unknown (e.g. Stripe is not available): the invoice is still shown,
        // but the other payment stays blocked, as on the server
        this.isCardPaymentOpen = true;
        if (err.status !== 401 && err.status !== 403) {
          this.toaster.error(getErrorMessage(err));
        }
        return of(invoice);
      })
    );
  }

  /**
   * When the patient clicks the browser's "Back" on the Stripe page, the browser may show this
   * page from its memory (persisted = true), as it was before leaving. Load the invoice again.
   */
  @HostListener('window:pageshow', ['$event'])
  onPageShow(event: PageTransitionEvent): void {
    if (event.persisted) {
      this.isRedirectingToStripe = false;
      this.loadInvoice();
    }
  }

  /** true while any payment request runs: the pay buttons and the currency toggle are disabled */
  get isPaymentBusy(): boolean {
    return this.isPaying || this.isChangingCurrency || this.isRedirectingToStripe;
  }

  /**
   * The toggle shows the invoice's currency and is disabled while a request is running.
   * emitEvent: false, so these changes do not send a PUT (only a click by the user does).
   */
  private syncCurrencyControl(): void {
    if (this.invoice) {
      this.currencyControl.setValue(this.invoice.currencyCode, { emitEvent: false });
    }
    if (this.isPaymentBusy || this.isCardPaymentOpen) {
      this.currencyControl.disable({ emitEvent: false });
    } else {
      this.currencyControl.enable({ emitEvent: false });
    }
  }

  private resetInvoice(): void {
    this.invoice = null;
    this.isInvoiceLoading = false;
    this.invoiceNotAvailable = false;
    this.invoiceErrorMessage = null;
    this.isCardPaymentOpen = false;
  }

  /** The Cancel and Reschedule buttons are shown only for a Scheduled appointment. */
  get canCancel(): boolean {
    return this.appointment?.status === 'Scheduled';
  }

  /**
   * true when less than cancellationMinHours are left until the start: the button is disabled.
   * Only for display (the browser clock can be wrong): the server checks the rule again (409).
   */
  get isTooLateToCancel(): boolean {
    if (!this.appointment || this.cancellationMinHours === null) {
      return false;
    }
    return isTooLateToCancel(this.appointment.startUtc, this.cancellationMinHours);
  }

  /** Confirm dialog -> POST .../cancel -> success message and reload, or the server's error. */
  onCancel(): void {
    const appointment = this.appointment;
    if (!appointment || this.isCancelling) {
      return;
    }

    this.dialogHelper
      .confirm('CLIENT.APPOINTMENTS.CANCEL_TITLE', 'CLIENT.APPOINTMENTS.CANCEL_MESSAGE', {
        dateTime: this.clinicTime.transform(appointment.startUtc, 'dateTime'),
        dentist: appointment.dentistFullName
      })
      .pipe(
        filter((result) => result?.button === DialogButton.YES),
        tap(() => (this.isCancelling = true)),
        switchMap(() =>
          this.api.cancel(appointment.id).pipe(
            // inside switchMap: an error ends only this request, not the whole chain
            catchError((err: HttpErrorResponse) => {
              this.isCancelling = false;
              this.toaster.error(getErrorMessage(err));
              return EMPTY;
            })
          )
        ),
        takeUntilDestroyed(this.destroyRef)
      )
      .subscribe(() => {
        this.isCancelling = false;
        this.toaster.success(this.translate.instant('CLIENT.APPOINTMENTS.CANCELLED_SUCCESS'));
        // the server is the source of truth: reload, so the chip shows "Cancelled"
        this.load();
      });
  }

  /**
   * Opens the dialog for choosing a new time. The dialog sends POST .../reschedule itself
   * (so it can stay open on a 409) and closes with true only after a success.
   */
  onReschedule(): void {
    const appointment = this.appointment;
    if (!appointment || this.isCancelling) {
      return;
    }

    // C#: like new RescheduleForm(data).ShowDialog() — data goes in, the result comes back on close
    this.dialog
      .open<RescheduleAppointmentDialogComponent, RescheduleAppointmentDialogData, boolean>(
        RescheduleAppointmentDialogComponent,
        {
          data: {
            appointmentId: appointment.id,
            startUtc: appointment.startUtc,
            endUtc: appointment.endUtc,
            dentistFullName: appointment.dentistFullName
          },
          width: '640px',
          maxWidth: '95vw',
          // focus the dialog itself, not the date input (no keyboard popping up on a phone)
          autoFocus: 'dialog'
        }
      )
      .afterClosed()
      .pipe(
        filter((moved) => moved === true),
        takeUntilDestroyed(this.destroyRef)
      )
      .subscribe(() => {
        this.toaster.success(this.translate.instant('CLIENT.APPOINTMENTS.RESCHEDULE.SUCCESS'));
        // the server is the source of truth: reload, so the new time is shown
        this.load();
      });
  }

  /** Back to the list the page was opened from, with the filters it had (see readBackTarget). */
  backToList(): void {
    this.router.navigateByUrl(this.backTarget.url);
  }

  /**
   * The list ("My appointments" or "My invoices") sends its URL in the router state
   * (state.listUrl). The browser keeps that state in history, so it also works after F5.
   * The value is used only if it is the address of one of the two lists; otherwise (e.g. the
   * page was opened from a link or a bookmark) we go to "My appointments" without filters.
   */
  private readBackTarget(): BackTarget {
    const state = this.location.getState() as { listUrl?: unknown } | null;
    const listUrl = state?.listUrl;
    if (typeof listUrl !== 'string') {
      return APPOINTMENTS_LIST;
    }

    // exactly the list, or the list with query parameters (not e.g. "/client/invoicesX")
    const isList = (url: string) => listUrl === url || listUrl.startsWith(`${url}?`);

    if (isList(INVOICES_LIST.url)) {
      return { url: listUrl, label: INVOICES_LIST.label };
    }
    if (isList(APPOINTMENTS_LIST.url)) {
      return { url: listUrl, label: APPOINTMENTS_LIST.label };
    }
    return APPOINTMENTS_LIST;
  }
}
