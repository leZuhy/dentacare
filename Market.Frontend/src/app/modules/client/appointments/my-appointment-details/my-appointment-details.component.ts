import { Component, DestroyRef, HostListener, inject, OnInit } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { DecimalPipe, Location } from '@angular/common';
import { HttpErrorResponse } from '@angular/common/http';
import { FormControl } from '@angular/forms';
import { MatDialog } from '@angular/material/dialog';
import { ActivatedRoute, Router } from '@angular/router';
import { TranslateService } from '@ngx-translate/core';
import { catchError, EMPTY, filter, Subject, switchMap, tap } from 'rxjs';
import { environment } from '../../../../../environments/environment';
import { AppointmentsApiService } from '../../../../api-services/appointments/appointments-api.service';
import {
  GetAppointmentInvoiceQueryDto,
  GetMyAppointmentByIdQueryDto
} from '../../../../api-services/appointments/appointments-api.model';
import { BaseComponent } from '../../../../core/components/base-classes/base-component';
import { getErrorMessage } from '../../../../core/interceptors/error-logging-interceptor.service';
import { ToasterService } from '../../../../core/services/toaster.service';
import { DialogButton } from '../../../shared/models/dialog-config.model';
import { ClinicTimePipe } from '../../../shared/pipes/clinic-time.pipe';
import { DialogHelperService } from '../../../shared/services/dialog-helper.service';
import { isTooLateToCancel } from '../../../shared/utils/appointment-cancellation';
import {
  RescheduleAppointmentDialogComponent,
  RescheduleAppointmentDialogData
} from '../reschedule-appointment-dialog/reschedule-appointment-dialog.component';

/** Address of the list; the "Back" button never leaves it (see backToList). */
const LIST_URL = '/client/appointments';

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

  appointment: GetMyAppointmentByIdQueryDto | null = null;
  /** true after a 404 (or an id in the URL that is not a number) */
  notFound = false;

  /** must match Clinic:CancellationMinHoursBefore in appsettings.json */
  readonly cancellationMinHours = environment.clinic.cancellationMinHoursBefore;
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

  private id: number | null = null;
  /** every next() = "load the appointment this.id" (also used by "Try again") */
  private readonly load$ = new Subject<void>();
  /** every next(id) = "load the invoice of appointment id" */
  private readonly loadInvoice$ = new Subject<number>();
  /** every next(id) = "create a Stripe session for the invoice of appointment id and go there" */
  private readonly stripeCheckout$ = new Subject<number>();

  ngOnInit(): void {
    // Stripe sends the patient back here with ?payment=cancelled when they give up on its page.
    // The parameter is removed (replaceUrl), so the message is not shown again after F5.
    if (this.route.snapshot.queryParamMap.get('payment') === 'cancelled') {
      this.toaster.info(this.translate.instant('CLIENT.APPOINTMENTS.INVOICE.PAYMENT_CANCELLED'));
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
        }),
        switchMap(() =>
          this.api.getMyById(this.id!).pipe(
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
      .subscribe((appointment) => {
        this.appointment = appointment;
        this.stopLoading();
        // only a completed visit has an invoice
        if (appointment.status === 'Completed') {
          this.loadInvoice$.next(appointment.id);
        }
      });

    this.loadInvoice$
      .pipe(
        tap(() => {
          this.resetInvoice();
          this.isInvoiceLoading = true;
        }),
        switchMap((appointmentId) =>
          this.api.getInvoice(appointmentId).pipe(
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

  /**
   * When the patient clicks the browser's "Back" on the Stripe page, the browser may show this
   * page from its memory (persisted = true), with the buttons still disabled. Enable them again.
   */
  @HostListener('window:pageshow', ['$event'])
  onPageShow(event: PageTransitionEvent): void {
    if (event.persisted) {
      this.isRedirectingToStripe = false;
      this.syncCurrencyControl();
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
    if (this.isPaymentBusy) {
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
    if (!this.appointment) {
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

  /**
   * Back to the list WITH the filters it had: the list sends its URL in the router state
   * (state.listUrl). The browser keeps that state in history, so it also works after F5.
   * The value is used only if it is the list address; otherwise (e.g. the details page was
   * opened from a link or a bookmark) we go to the list without filters.
   */
  backToList(): void {
    const state = this.location.getState() as { listUrl?: unknown } | null;
    const listUrl = state?.listUrl;
    const isListUrl =
      typeof listUrl === 'string' && (listUrl === LIST_URL || listUrl.startsWith(`${LIST_URL}?`));

    this.router.navigateByUrl(isListUrl ? listUrl : LIST_URL);
  }
}
