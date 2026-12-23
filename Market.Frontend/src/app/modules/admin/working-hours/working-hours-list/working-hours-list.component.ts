import { Component, DestroyRef, inject, OnInit } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { FormControl } from '@angular/forms';
import { TranslateService } from '@ngx-translate/core';
import { catchError, EMPTY, filter, startWith, switchMap, tap } from 'rxjs';
import { WorkingHoursApiService } from '../../../../api-services/working-hours/working-hours-api.service';
import {
  DayOfWeekNumber,
  ListWorkingHoursQueryDto,
  ListWorkingHoursRequest,
  toDisplayTime,
  WORK_DAYS
} from '../../../../api-services/working-hours/working-hours-api.model';
import { DentistsApiService } from '../../../../api-services/dentists/dentists-api.service';
import {
  ListDentistQueryDto,
  ListDentistRequest
} from '../../../../api-services/dentists/dentists-api.model';
import { SpecializationsApiService } from '../../../../api-services/specializations/specializations-api.service';
import {
  ListSpecializationQueryDto,
  ListSpecializationRequest
} from '../../../../api-services/specializations/specializations-api.model';
import { BaseListPagedComponent } from '../../../../core/components/base-classes/base-list-paged-component';
import { allItemsPaging } from '../../../../core/models/paging/paging-utils';
import { getErrorMessage } from '../../../../core/interceptors/error-logging-interceptor.service';
import { ToasterService } from '../../../../core/services/toaster.service';
import { DialogHelperService } from '../../../shared/services/dialog-helper.service';
import { DialogButton } from '../../../shared/models/dialog-config.model';

/**
 * Working hours list (/admin/working-hours): filter by specialization, dentist and day, paging, delete.
 * Add and edit are on a separate page (WorkingHoursUpsertComponent).
 */
@Component({
  selector: 'app-working-hours-list',
  standalone: false,
  templateUrl: './working-hours-list.component.html',
  styleUrl: './working-hours-list.component.scss'
})
export class WorkingHoursListComponent
  extends BaseListPagedComponent<ListWorkingHoursQueryDto, ListWorkingHoursRequest>
  implements OnInit
{
  private api = inject(WorkingHoursApiService);
  private dentistsApi = inject(DentistsApiService);
  private specializationsApi = inject(SpecializationsApiService);
  private dialogHelper = inject(DialogHelperService);
  private toaster = inject(ToasterService);
  private translate = inject(TranslateService);
  private destroyRef = inject(DestroyRef);

  readonly displayedColumns = ['dentistFullName', 'dayOfWeek', 'startTime', 'endTime', 'actions'];

  /** days for the filter, Monday first */
  readonly days = WORK_DAYS;
  /** used in the template to show "08:00" instead of "08:00:00" */
  readonly toDisplayTime = toDisplayTime;

  /** null = all specializations */
  readonly specializationFilter = new FormControl<number | null>(null);
  /** null = all dentists */
  readonly dentistFilter = new FormControl<number | null>(null);
  /** null = all days */
  readonly dayFilter = new FormControl<DayOfWeekNumber | null>(null);

  /** options for the specialization dropdown */
  specializations: ListSpecializationQueryDto[] = [];
  /** options for the dentist dropdown (only dentists with the chosen specialization) */
  dentists: ListDentistQueryDto[] = [];

  constructor() {
    super();
    this.request = new ListWorkingHoursRequest();
  }

  ngOnInit(): void {
    this.initList();
    this.loadSpecializations();
    this.loadDentistsForSpecialization();

    this.specializationFilter.valueChanges
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe((specializationId) => {
        // the chosen dentist may have another specialization, so the choice is cleared
        // (emitEvent: false, because the list is loaded once, below)
        this.dentistFilter.setValue(null, { emitEvent: false });
        this.request.dentistId = null;
        this.request.specializationId = specializationId;
        this.request.paging.page = 1;
        this.loadPagedData();
      });

    this.dentistFilter.valueChanges
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe((dentistId) => {
        this.request.dentistId = dentistId;
        this.request.paging.page = 1;
        this.loadPagedData();
      });

    this.dayFilter.valueChanges
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe((dayOfWeek) => {
        this.request.dayOfWeek = dayOfWeek;
        this.request.paging.page = 1;
        this.loadPagedData();
      });
  }

  protected loadPagedData(): void {
    this.startLoading();

    this.api
      .list(this.request)
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe({
        next: (response) => {
          this.handlePageResult(response);
          this.stopLoading();
        },
        error: (err) => this.stopLoading(getErrorMessage(err))
      });
  }

  /** all specializations for the filter (one request, up to 1000 items) */
  private loadSpecializations(): void {
    const request = new ListSpecializationRequest();
    request.paging = allItemsPaging;

    this.specializationsApi
      .list(request)
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe({
        next: (response) => (this.specializations = response.items),
        // the list still works without the filter, so only show a message
        error: (err) => this.toaster.error(getErrorMessage(err))
      });
  }

  /** dentists for the filter: all of them at first, then again after every change of specialization */
  private loadDentistsForSpecialization(): void {
    this.specializationFilter.valueChanges
      .pipe(
        startWith(this.specializationFilter.value),
        // switchMap drops the old request, so a slow old response cannot replace the new dentists
        switchMap((specializationId) => {
          const request = new ListDentistRequest();
          request.paging = allItemsPaging;
          request.specializationId = specializationId;

          return this.dentistsApi.list(request).pipe(
            // caught here, inside switchMap, so the next change still works after an error
            catchError((err) => {
              this.toaster.error(getErrorMessage(err));
              return EMPTY;
            })
          );
        }),
        takeUntilDestroyed(this.destroyRef)
      )
      .subscribe((response) => (this.dentists = response.items));
  }

  onDelete(row: ListWorkingHoursQueryDto): void {
    // e.g. "Ana Kovač, Ponedjeljak 08:00–12:00"; the day name must be translated here,
    // because the dialog only inserts the text into the message
    const day = this.translate.instant(`WORKING_HOURS.DAYS.${row.dayOfWeek}`);
    const name = `${row.dentistFullName}, ${day} ${toDisplayTime(row.startTime)}–${toDisplayTime(row.endTime)}`;

    this.dialogHelper
      .confirm('WORKING_HOURS.DELETE_TITLE', 'WORKING_HOURS.DELETE_MESSAGE', { name })
      .pipe(
        filter((result) => result?.button === DialogButton.YES),
        tap(() => this.startLoading()),
        switchMap(() => this.api.delete(row.id))
      )
      .subscribe({
        next: () => {
          this.toaster.success(this.translate.instant('WORKING_HOURS.DELETED'));
          this.loadPagedData();
        },
        error: (err) => {
          this.stopLoading();
          this.toaster.error(getErrorMessage(err));
        }
      });
  }
}
