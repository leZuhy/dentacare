import { Component, DestroyRef, inject, OnInit } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { DecimalPipe } from '@angular/common';
import { HttpErrorResponse } from '@angular/common/http';
import { FormControl, FormGroup, Validators } from '@angular/forms';
import { ActivatedRoute, ParamMap, Params, Router } from '@angular/router';
import { TranslateService } from '@ngx-translate/core';
import { catchError, debounceTime, EMPTY, filter, Subject, switchMap, tap } from 'rxjs';
import { InvoicesApiService } from '../../../../api-services/invoices/invoices-api.service';
import {
  ListInvoiceQueryDto,
  ListInvoiceRequest,
  ListInvoiceStatus
} from '../../../../api-services/invoices/invoices-api.model';
import { BaseListPagedComponent } from '../../../../core/components/base-classes/base-list-paged-component';
import { PageResult } from '../../../../core/models/paging/page-result';
import { getErrorMessage } from '../../../../core/interceptors/error-logging-interceptor.service';
import { ToasterService } from '../../../../core/services/toaster.service';
import { DialogButton } from '../../../shared/models/dialog-config.model';
import { DialogHelperService } from '../../../shared/services/dialog-helper.service';
import { PUBLIC_CATALOG_CONSTRAINTS } from '../../../public/public-catalog-constraints';
import { readPaging, urlValue } from '../../../public/public-catalog-query-params';
import { ADMIN_INVOICES_CONSTRAINTS } from '../admin-invoices-constraints';
import { readInvoiceSearch, readInvoiceStatus } from '../admin-invoices-query-params';

/** Control names = URL parameter names = API parameter names. */
interface InvoicesFilterForm {
  /** null = paid and refunded */
  status: FormControl<ListInvoiceStatus | null>;
  search: FormControl<string>;
}

/**
 * Invoices (/admin/invoices, Admin only): paid and refunded invoices, newest first,
 * with a status filter, search by patient name and the refund action.
 *
 * The URL is the only source of truth (the same flow as "My appointments"):
 *   URL → queryParamMap → request (invalid values → defaults) → form (emitEvent: false) → load
 *   filter / page change → router.navigate (only the URL changes) → queryParamMap emits again → load
 */
@Component({
  selector: 'app-invoices-list',
  standalone: false,
  templateUrl: './invoices-list.component.html',
  styleUrl: './invoices-list.component.scss',
  // DecimalPipe is also needed in TypeScript (amount in the confirm dialog)
  providers: [DecimalPipe]
})
export class InvoicesListComponent
  extends BaseListPagedComponent<ListInvoiceQueryDto, ListInvoiceRequest>
  implements OnInit
{
  private api = inject(InvoicesApiService);
  private route = inject(ActivatedRoute);
  private router = inject(Router);
  private dialogHelper = inject(DialogHelperService);
  private toaster = inject(ToasterService);
  private translate = inject(TranslateService);
  private decimal = inject(DecimalPipe);
  private destroyRef = inject(DestroyRef);

  readonly limits = ADMIN_INVOICES_CONSTRAINTS;

  readonly displayedColumns = [
    'patientFullName',
    'visitStartUtc',
    'totalBam',
    'payment',
    'provider',
    'status',
    'actions'
  ];

  readonly filters = new FormGroup<InvoicesFilterForm>({
    status: new FormControl<ListInvoiceStatus | null>(null),
    search: new FormControl('', {
      nonNullable: true,
      validators: [Validators.maxLength(this.limits.searchMaxLength)]
    })
  });

  /** id of the invoice whose refund is running (its button is disabled); null = none */
  refundingId: number | null = null;

  /** every next() = "load the list for this.request" */
  private readonly load$ = new Subject<void>();

  constructor() {
    super();
    this.request = new ListInvoiceRequest();
  }

  /** true when a filter differs from the default (enables "Clear filters") */
  get hasActiveFilters(): boolean {
    return this.request.status != null || !!this.request.search;
  }

  ngOnInit(): void {
    // 1) load: switchMap cancels the previous HTTP request when a new one starts
    this.load$
      .pipe(
        tap(() => this.startLoading()),
        switchMap(() =>
          this.api.list(this.request).pipe(
            catchError((err) => {
              this.items = [];
              this.stopLoading(getErrorMessage(err));
              return EMPTY;
            })
          )
        ),
        takeUntilDestroyed(this.destroyRef)
      )
      .subscribe((result) => {
        this.handlePageResult(result);
        this.stopLoading();
      });

    // 2) URL → request → form → load (also runs once at the start, for the initial URL)
    this.route.queryParamMap
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe((params) => {
        this.request = this.readRequest(params);
        // fill the form WITHOUT valueChanges, otherwise step 3 would navigate again
        this.filters.setValue(
          { status: this.request.status ?? null, search: this.request.search ?? '' },
          { emitEvent: false }
        );
        this.loadPagedData();
      });

    // 3) form → URL
    const { status, search } = this.filters.controls;

    status.valueChanges
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe((value) => this.applyFilters({ status: urlValue(value) }));

    // wait until the user stops typing; compare with this.request (= the URL), not with the
    // last typed value, because the form is also filled from the URL (Back button)
    search.valueChanges
      .pipe(
        debounceTime(300),
        filter(() => search.valid),
        filter((value) => (value.trim() || null) !== (this.request.search ?? null)),
        takeUntilDestroyed(this.destroyRef)
      )
      .subscribe((value) => this.applyFilters({ search: value.trim() || null }));
  }

  /** Load the list for the current request (also used by the "Try again" button). */
  protected loadPagedData(): void {
    this.load$.next();
  }

  /** Paging only changes the URL; the list is loaded in step 2 of ngOnInit. */
  override goToPage(page: number): void {
    if (page < 1 || (this.totalPages && page > this.totalPages)) return;
    this.navigate({ page: urlValue(page, 1) });
  }

  override changePageSize(size: number): void {
    this.navigate({ pageSize: urlValue(size, PUBLIC_CATALOG_CONSTRAINTS.defaultPageSize), page: null });
  }

  /**
   * The page from the URL does not exist (e.g. page=99)
   * → go to the last page with replaceUrl, so the Back button does not return to page=99.
   */
  protected override handlePageResult(result: PageResult<ListInvoiceQueryDto>): void {
    const lastPage = Math.max(1, result.totalPages);
    if (result.items.length === 0 && this.paging.page > lastPage) {
      this.navigate({ page: urlValue(lastPage, 1) }, true);
      return;
    }
    super.handlePageResult(result);
  }

  clearFilters(): void {
    // pageSize stays, everything else goes back to default
    this.navigate({ status: null, search: null, page: null });
  }

  /** "BAM" is shown as "KM"; other codes as they are. */
  currencyLabel(code: string): string {
    const key = `CLIENT.APPOINTMENTS.INVOICE.CURRENCY.${code}`;
    const label = this.translate.instant(key);
    // instant() returns the key itself when there is no translation
    return label === key ? code : label;
  }

  /** Confirm dialog -> POST api/invoices/{id}/refund -> message and list reload. */
  onRefund(invoice: ListInvoiceQueryDto): void {
    if (this.refundingId !== null) {
      return;
    }
    // Stripe: the money goes back to the card, so the message has one more sentence
    const message =
      invoice.provider === 'Stripe'
        ? 'INVOICES.REFUND_CONFIRM_MESSAGE_STRIPE'
        : 'INVOICES.REFUND_CONFIRM_MESSAGE';

    this.dialogHelper
      .confirm('INVOICES.REFUND_CONFIRM_TITLE', message, {
        patient: invoice.patientFullName,
        amount: this.decimal.transform(invoice.paymentAmount, '1.2-2'),
        currency: this.currencyLabel(invoice.paymentCurrencyCode)
      })
      .pipe(
        filter((result) => result?.button === DialogButton.YES),
        tap(() => (this.refundingId = invoice.id)),
        switchMap(() =>
          this.api.refund(invoice.id).pipe(
            // inside switchMap: an error ends only this request
            catchError((err: HttpErrorResponse) => {
              this.refundingId = null;
              if (err.status === 404) {
                this.toaster.error(this.translate.instant('INVOICES.NOT_FOUND'));
                this.loadPagedData();
              } else if (err.status === 409) {
                // e.g. already refunded in another tab, or Stripe refused the refund
                this.toaster.error(getErrorMessage(err));
                this.loadPagedData();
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
        this.refundingId = null;
        this.toaster.success(this.translate.instant('INVOICES.REFUNDED_SUCCESS'));
        this.loadPagedData();
      });
  }

  /** A filter change always goes back to page 1 (null = removed from the URL). */
  private applyFilters(changes: Params): void {
    this.navigate({ ...changes, page: null });
  }

  /** 'merge' keeps the other parameters in the URL; null removes a parameter. */
  private navigate(queryParams: Params, replaceUrl = false): void {
    this.router.navigate([], {
      relativeTo: this.route,
      queryParams,
      queryParamsHandling: 'merge',
      replaceUrl
    });
  }

  private readRequest(params: ParamMap): ListInvoiceRequest {
    const request = new ListInvoiceRequest();
    request.status = readInvoiceStatus(params);
    request.search = readInvoiceSearch(params);
    request.paging = readPaging(params);
    return request;
  }
}
