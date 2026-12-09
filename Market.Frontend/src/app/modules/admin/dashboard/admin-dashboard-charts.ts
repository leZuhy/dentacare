import { formatDate, formatNumber } from '@angular/common';
import { ChartConfiguration } from 'chart.js';
import {
  AppointmentsByDayDto,
  RevenueByMonthDto
} from '../../../api-services/dashboard/dashboard-api.model';
import { APP_LOCALE } from '../../../core/locale/app-locale';
import { ThemeColors } from '../../shared/utils/theme-colors';

/**
 * Chart configs for the admin dashboard. Plain functions (no Angular): data and texts in,
 * Chart.js config out. Colors come from the theme (readThemeColors), never written here.
 */

/** Texts of the appointments chart, already translated. */
export interface AppointmentsChartTexts {
  scheduled: string;
  cancelled: string;
  completed: string;
}

/** "2026-12-09" → "09.12." Split as text: a DateOnly from the server is never converted through Date. */
export function dayLabel(date: string): string {
  const [, month, day] = date.split('-');
  return `${day}.${month}.`;
}

/**
 * Year and month → "dec 2026" (bs) / "Dec 2026" (en).
 * The date is built and formatted in UTC, so the browser's time zone cannot move it to another month.
 * Angular's formatDate and not Intl: some browsers have no Bosnian data in Intl ("2026 M12"),
 * Angular uses the locale data registered in app-locale.ts ('en-US' is always built in).
 */
export function monthLabel(year: number, month: number, lang: string): string {
  const locale = lang === 'bs' ? APP_LOCALE : 'en-US';
  return formatDate(Date.UTC(year, month - 1, 1), 'LLL yyyy', locale, 'UTC');
}

/** 1234.5 → "1.234,50 KM" (same as the number pipe '1.2-2' + " KM") */
export function kmLabel(value: number): string {
  return `${formatNumber(value, APP_LOCALE, '1.2-2')} KM`;
}

/** Stacked bars: one bar per day, split into scheduled, completed and cancelled. */
export function appointmentsByDayChart(
  days: AppointmentsByDayDto[],
  texts: AppointmentsChartTexts,
  colors: ThemeColors
): ChartConfiguration<'bar'> {
  return {
    type: 'bar',
    data: {
      labels: days.map((d) => dayLabel(d.date)),
      datasets: [
        { label: texts.scheduled, data: days.map((d) => d.scheduled), backgroundColor: colors.primary },
        { label: texts.completed, data: days.map((d) => d.completed), backgroundColor: colors.secondary },
        { label: texts.cancelled, data: days.map((d) => d.cancelled), backgroundColor: colors.error }
      ]
    },
    options: {
      scales: {
        x: { stacked: true },
        // whole numbers only (no "0.5 appointments")
        y: { stacked: true, beginAtZero: true, ticks: { precision: 0 } }
      }
    }
  };
}

/** One bar per month; a negative month (more refunds than payments) is drawn in the error color. */
export function revenueByMonthChart(
  months: RevenueByMonthDto[],
  seriesLabel: string,
  lang: string,
  colors: ThemeColors
): ChartConfiguration<'bar'> {
  return {
    type: 'bar',
    data: {
      labels: months.map((m) => monthLabel(m.year, m.month, lang)),
      datasets: [
        {
          label: seriesLabel,
          data: months.map((m) => m.netBam),
          backgroundColor: months.map((m) => (m.netBam < 0 ? colors.error : colors.primary))
        }
      ]
    },
    options: {
      scales: {
        y: { beginAtZero: true, ticks: { callback: (value) => kmLabel(Number(value)) } }
      },
      plugins: {
        legend: { display: false },
        tooltip: { callbacks: { label: (item) => kmLabel(item.parsed.y ?? 0) } }
      }
    }
  };
}
