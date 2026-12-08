import { Component, DestroyRef, inject, OnInit } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { FormControl, FormGroup } from '@angular/forms';
import { ActivatedRoute, ParamMap, Params, Router } from '@angular/router';
import { TranslateService } from '@ngx-translate/core';
import { catchError, EMPTY, Subject, switchMap, tap } from 'rxjs';
import { InvoiceStatus } from '../../../../api-services/appointments/appointments-api.model';
import { InvoicesApiService } from '../../../../api-services/invoices/invoices-api.service';
import {
  ListMyInvoiceQueryDto,
  ListMyInvoiceRequest
} from '../../../../api-services/invoices/invoices-api.model';
import { BaseListPagedComponent } from '../../../../core/components/base-classes/base-list-paged-component';
import { PageResult } from '../../../../core/models/paging/page-result';
import { getErrorMessage } from '../../../../core/interceptors/error-logging-interceptor.service';
import { PUBLIC_CATALOG_CONSTRAINTS } from '../../../public/public-catalog-constraints';
import { readPaging, urlValue } from '../../../public/public-catalog-query-params';
import { MY_INVOICES_CONSTRAINTS } from '../my-invoices-constraints';
import { readMyInvoiceStatus } from '../my-invoices-query-params';

/** Control name = URL parameter name = API parameter name. */
interface MyInvoicesFilterForm {
  /** null = all statuses */
  status: FormControl<InvoiceStatus | null>;
}

/**
 * "My invoices" (/client/invoices, Patient only): invoices of the logged-in patient's visits,
 * newest first, with a status filter. A click on a row opens the appointment details,
 * where the invoice can be paid.
 *
 * The URL is the only source of truth (the same flow as "My appointments"):
 *   URL → queryParamMap → request (invalid values → defaults) → form (emitEvent: false) → load
 *   filter / page change → router.navigate (only the URL changes) → queryParamMap emits again → load
 */
@Component({
  selector: 'app-my-invoices',
  standalone: false,
  templateUrl: './my-invoices.component.html',
  styleUrl: './my-invoices.component.scss'
})
export class MyInvoicesComponent
  extends BaseListPagedComponent<ListMyInvoiceQueryDto, ListMyInvoiceRequest>
  implements OnInit
{
  private api = inject(InvoicesApiService);
  private route = inject(ActivatedRoute);
  private router = inject(Router);
  private translate = inject(TranslateService);
  private destroyRef = inject(DestroyRef);

  readonly limits = MY_INVOICES_CONSTRAINTS;
  readonly displayedColumns = ['visitStartUtc', 'dentistFullName', 'amount', 'status'];

  readonly filters = new FormGroup<MyInvoicesFilterForm>({
    status: new FormControl<InvoiceStatus | null>(null)
  });

  /** every next() = "load the list for this.request" (see ngOnInit, step 1) */
  private readonly load$ = new Subject<void>();

  constructor() {
    super();
    this.request = new ListMyInvoiceRequest();
  }

  /** true when the status filter is set (enables "Clear filters", changes the empty message) */
  get hasActiveFilters(): boolean {
    return this.request.status != null;
  }

  ngOnInit(): void {
    // 1) load: switchMap cancels the previous HTTP request when a new one starts,
    //    so a slow old response can never overwrite the newer list
    this.load$
      .pipe(
        tap(() => this.startLoading()),
        switchMap(() =>
          this.api.listMy(this.request).pipe(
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
        this.filters.setValue({ status: this.request.status ?? null }, { emitEvent: false });
        this.loadPagedData();
      });

    // 3) form → URL (a select changes once per click, so no debounce is needed)
    this.filters.controls.status.valueChanges
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe((value) => this.navigate({ status: urlValue(value), page: null }));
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
  protected override handlePageResult(result: PageResult<ListMyInvoiceQueryDto>): void {
    const lastPage = Math.max(1, result.totalPages);
    if (result.items.length === 0 && this.paging.page > lastPage) {
      this.navigate({ page: urlValue(lastPage, 1) }, true);
      return;
    }
    super.handlePageResult(result);
  }

  clearFilters(): void {
    // pageSize stays, everything else goes back to default
    this.navigate({ status: null, page: null });
  }

  /**
   * Row click (or Enter) → appointment details, where the invoice is shown and paid.
   * state.listUrl = this URL with filters, for the "Back to my invoices" button.
   */
  openDetails(invoice: ListMyInvoiceQueryDto): void {
    this.router.navigate(['/client/appointments', invoice.appointmentId], {
      state: { listUrl: this.router.url }
    });
  }

  /** "BAM" -> "KM", "EUR" -> "EUR"; a currency without a translation is shown as its code. */
  currencyLabel(code: string): string {
    const key = `CLIENT.APPOINTMENTS.INVOICE.CURRENCY.${code}`;
    const label = this.translate.instant(key);
    // instant() returns the key itself when there is no translation
    return label === key ? code : label;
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

  private readRequest(params: ParamMap): ListMyInvoiceRequest {
    const request = new ListMyInvoiceRequest();
    request.status = readMyInvoiceStatus(params);
    request.paging = readPaging(params);
    return request;
  }
}
