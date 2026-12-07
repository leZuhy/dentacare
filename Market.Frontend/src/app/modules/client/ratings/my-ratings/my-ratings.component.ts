import { Component, DestroyRef, inject, OnInit } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { ActivatedRoute, Params, Router } from '@angular/router';
import { catchError, EMPTY, Subject, switchMap, tap } from 'rxjs';
import { DentistRatingsApiService } from '../../../../api-services/dentist-ratings/dentist-ratings-api.service';
import {
  ListMyDentistRatingsQueryItemDto,
  ListMyDentistRatingsRequest
} from '../../../../api-services/dentist-ratings/dentist-ratings-api.model';
import { BaseListPagedComponent } from '../../../../core/components/base-classes/base-list-paged-component';
import { PageResult } from '../../../../core/models/paging/page-result';
import { getErrorMessage } from '../../../../core/interceptors/error-logging-interceptor.service';
import { PUBLIC_CATALOG_CONSTRAINTS } from '../../../public/public-catalog-constraints';
import { readPaging, urlValue } from '../../../public/public-catalog-query-params';

/**
 * "My ratings" (/client/ratings, Dentist only): the ratings of the logged-in dentist's appointments.
 *
 * The server returns a WRAPPER { averageRating, ratingCount, ratings: PageResult }, not a PageResult.
 * The base class still fits: the page (ratings) goes to handlePageResult, and the summary
 * (average and count of ALL ratings) is kept in two extra fields.
 *
 * The page is in the URL (?page=2&pageSize=20), the same flow as "My appointments":
 *   URL → queryParamMap → request → load;  paging → router.navigate → queryParamMap → load
 */
@Component({
  selector: 'app-my-ratings',
  standalone: false,
  templateUrl: './my-ratings.component.html',
  styleUrl: './my-ratings.component.scss'
})
export class MyRatingsComponent
  extends BaseListPagedComponent<ListMyDentistRatingsQueryItemDto, ListMyDentistRatingsRequest>
  implements OnInit
{
  private api = inject(DentistRatingsApiService);
  private route = inject(ActivatedRoute);
  private router = inject(Router);
  private destroyRef = inject(DestroyRef);

  /** summary of all ratings; null = no ratings yet */
  averageRating: number | null = null;
  ratingCount = 0;

  /** every next() = "load the page in this.request" */
  private readonly load$ = new Subject<void>();

  constructor() {
    super();
    this.request = new ListMyDentistRatingsRequest();
  }

  ngOnInit(): void {
    // 1) load: switchMap cancels the previous HTTP request when a new one starts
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
      .subscribe((response) => {
        this.averageRating = response.averageRating;
        this.ratingCount = response.ratingCount;
        // only the page inside the wrapper goes to the base class
        this.handlePageResult(response.ratings);
        this.stopLoading();
      });

    // 2) URL → request → load (also runs once at the start, for the initial URL)
    this.route.queryParamMap
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe((params) => {
        const request = new ListMyDentistRatingsRequest();
        request.paging = readPaging(params);
        this.request = request;
        this.loadPagedData();
      });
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

  /** The page from the URL does not exist (e.g. page=99) → last page, replaceUrl so Back still works. */
  protected override handlePageResult(result: PageResult<ListMyDentistRatingsQueryItemDto>): void {
    const lastPage = Math.max(1, result.totalPages);
    if (result.items.length === 0 && this.paging.page > lastPage) {
      this.navigate({ page: urlValue(lastPage, 1) }, true);
      return;
    }
    super.handlePageResult(result);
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
}
