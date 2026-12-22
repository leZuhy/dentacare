import { Component, DestroyRef, effect, inject, OnInit, untracked } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { HttpErrorResponse } from '@angular/common/http';
import { TranslateService } from '@ngx-translate/core';
import { ChartConfiguration } from 'chart.js';
import { DashboardApiService } from '../../../../api-services/dashboard/dashboard-api.service';
import { GetAdminDashboardQueryDto } from '../../../../api-services/dashboard/dashboard-api.model';
import { getErrorMessage } from '../../../../core/interceptors/error-logging-interceptor.service';
import { UserSettingsService } from '../../../../core/services/user-settings.service';
import { readThemeColors } from '../../../shared/utils/theme-colors';
import { appointmentsByDayChart, revenueByMonthChart } from '../admin-dashboard-charts';

/**
 * Admin dashboard (/admin/dashboard, the admin's home page): numbers for this month and
 * two charts (appointments per day for 30 days, net revenue per month for 6 months).
 * All data comes from one request (GET api/dashboard/admin).
 */
@Component({
  selector: 'app-admin-dashboard',
  standalone: false,
  templateUrl: './admin-dashboard.component.html',
  styleUrl: './admin-dashboard.component.scss'
})
export class AdminDashboardComponent implements OnInit {
  private api = inject(DashboardApiService);
  private translate = inject(TranslateService);
  private destroyRef = inject(DestroyRef);
  private settings = inject(UserSettingsService);

  dashboard: GetAdminDashboardQueryDto | null = null;
  isLoading = false;
  errorMessage: string | null = null;

  appointmentsChart: ChartConfiguration<'bar'> | null = null;
  revenueChart: ChartConfiguration<'bar'> | null = null;

  constructor() {
    // chart colors are read only when a chart is built, so the charts are built again when
    // light/dark changes (also "System" when the system changes); untracked: only isDark is watched
    effect(() => {
      this.settings.isDark();
      untracked(() => this.buildCharts());
    });
  }

  ngOnInit(): void {
    this.load();

    // chart texts (series, month names) are not in the template, so they are built again
    // when the language changes; a new config object makes <app-chart> draw again
    this.translate.onLangChange
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe(() => this.buildCharts());
  }

  /** Also used by the "Try again" button. */
  load(): void {
    this.isLoading = true;
    this.errorMessage = null;

    this.api
      .getAdmin()
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe({
        next: (dashboard) => {
          this.dashboard = dashboard;
          this.buildCharts();
          this.isLoading = false;
        },
        error: (err: HttpErrorResponse) => {
          this.errorMessage = getErrorMessage(err);
          this.isLoading = false;
        }
      });
  }

  private buildCharts(): void {
    if (!this.dashboard) {
      return;
    }

    const colors = readThemeColors();
    const lang = this.translate.getCurrentLang();

    this.appointmentsChart = appointmentsByDayChart(
      this.dashboard.appointmentsByDay,
      {
        scheduled: this.translate.instant('ADMIN_PANEL.DASHBOARD.SCHEDULED'),
        cancelled: this.translate.instant('ADMIN_PANEL.DASHBOARD.CANCELLED'),
        completed: this.translate.instant('ADMIN_PANEL.DASHBOARD.COMPLETED')
      },
      colors
    );

    this.revenueChart = revenueByMonthChart(
      this.dashboard.revenueByMonth,
      this.translate.instant('ADMIN_PANEL.DASHBOARD.NET_REVENUE'),
      lang,
      colors
    );
  }
}
