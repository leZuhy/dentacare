import { Component, DestroyRef, inject, OnInit } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { HttpErrorResponse } from '@angular/common/http';
import { MAT_DIALOG_DATA } from '@angular/material/dialog';
import { catchError, EMPTY, Subject, switchMap, tap } from 'rxjs';
import { PublicCatalogApiService } from '../../../../api-services/public-catalog/public-catalog-api.service';
import {
  ListPublicDentistRatingsQueryDto,
  ListPublicDentistRatingsRequest
} from '../../../../api-services/public-catalog/public-catalog-api.model';
import { BaseListPagedComponent } from '../../../../core/components/base-classes/base-list-paged-component';
import { getErrorMessage } from '../../../../core/interceptors/error-logging-interceptor.service';

/**
 * What the dentists list gives to the dialog (MatDialog "data").
 * The average and count are shown in the header; the dialog loads the reviews itself.
 */
export interface DentistRatingsDialogData {
  dentistId: number;
  dentistFullName: string;
  averageRating: number | null;
  ratingCount: number;
}

/**
 * Reviews of one dentist (#28, anyone, also without login), newest first.
 *
 * A list like the other lists (BaseListPagedComponent + app-fit-paginator-bar), with one difference:
 * the page is NOT in the URL, because the dialog is temporary. That is why goToPage and
 * changePageSize are not overridden: the base class changes request.paging and loads again.
 */
@Component({
  selector: 'app-dentist-ratings-dialog',
  standalone: false,
  templateUrl: './dentist-ratings-dialog.component.html',
  styleUrl: './dentist-ratings-dialog.component.scss'
})
export class DentistRatingsDialogComponent
  extends BaseListPagedComponent<ListPublicDentistRatingsQueryDto, ListPublicDentistRatingsRequest>
  implements OnInit
{
  private api = inject(PublicCatalogApiService);
  private destroyRef = inject(DestroyRef);
  /** the object passed as "data" to dialog.open(...) on the dentists list */
  readonly data = inject<DentistRatingsDialogData>(MAT_DIALOG_DATA);

  /** true after a 404: the dentist was removed or deactivated in the meantime */
  notFound = false;

  /** every next() = "load the page in this.request" */
  private readonly load$ = new Subject<void>();

  constructor() {
    super();
    this.request = new ListPublicDentistRatingsRequest();
  }

  ngOnInit(): void {
    // switchMap: a quick click on "Next" cancels the previous request
    this.load$
      .pipe(
        tap(() => {
          this.startLoading();
          this.notFound = false;
        }),
        switchMap(() =>
          this.api.listDentistRatings(this.data.dentistId, this.request).pipe(
            // inside switchMap: an error ends only this request, "Try again" still works
            catchError((err: HttpErrorResponse) => {
              this.items = [];
              this.totalItems = 0;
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
      .subscribe((result) => {
        this.handlePageResult(result);
        this.stopLoading();
      });

    this.loadPagedData();
  }

  /** Load the current page (also used by "Try again" and by the base class when paging). */
  loadPagedData(): void {
    this.load$.next();
  }
}
