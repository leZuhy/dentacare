import { formatDate, registerLocaleData } from '@angular/common';
import localeBs from '@angular/common/locales/bs';
import { Injectable } from '@angular/core';
import { MAT_NATIVE_DATE_FORMATS, MatDateFormats, NativeDateAdapter } from '@angular/material/core';

/**
 * Lokalizacija brojeva, datuma i valuta (DatePipe, DecimalPipe, CurrencyPipe, mat-datepicker).
 *
 * Aplikacija formatira uvijek po bosanskom (bs-BA): 1.234,56 KM, 19.10.2026
 * Jezik teksta (bs/en, TranslateService) se mijenja u toku rada, ali LOCALE_ID se u Angularu
 * zadaje samo jednom, pri pokretanju – zato formati ostaju bs-BA i kad je tekst na engleskom.
 *
 * Registracija i provideri su u app-module.ts.
 */
export const APP_LOCALE = 'bs-BA';

/** Učitava Angularove podatke za bosanski (nazivi mjeseci, decimalni zarez, "KM" za BAM). */
export function registerAppLocale(): void {
  registerLocaleData(localeBs, APP_LOCALE);
}

/**
 * Formats for mat-datepicker, as Angular patterns (see BsDateAdapter.format).
 * The input shows dd.MM.yyyy, same as {{ date | date: 'dd.MM.yyyy' }} in tables.
 */
export const BS_DATE_FORMATS: MatDateFormats = {
  ...MAT_NATIVE_DATE_FORMATS,
  display: {
    ...MAT_NATIVE_DATE_FORMATS.display,
    dateInput: 'dd.MM.yyyy',
    monthYearLabel: 'LLL y',
    dateA11yLabel: 'd. MMMM y.',
    monthYearA11yLabel: 'LLLL y.'
  }
};

type NameStyle = 'long' | 'short' | 'narrow';

/** Angular patterns for the names of months and days. */
const MONTH_PATTERNS: Record<NameStyle, string> = { long: 'LLLL', short: 'LLL', narrow: 'LLLLL' };
const DAY_PATTERNS: Record<NameStyle, string> = { long: 'EEEE', short: 'EEE', narrow: 'EEEEE' };

/**
 * mat-datepicker adapter for Bosnian dates.
 *
 * NativeDateAdapter writes dates through Intl, and some browsers have no Bosnian data in Intl
 * ("2026 M12" in the calendar). Here the text comes from Angular's formatDate.
 * It also reads typed dates as d.M.yyyy (with or without spaces and the last dot),
 * which Date.parse() does not understand.
 */
@Injectable()
export class BsDateAdapter extends NativeDateAdapter {
  override parse(value: unknown, parseFormat?: unknown): Date | null {
    if (typeof value === 'string') {
      const match = /^\s*(\d{1,2})\.\s*(\d{1,2})\.\s*(\d{4})\.?\s*$/.exec(value);
      if (match) {
        const day = Number(match[1]);
        const month = Number(match[2]) - 1;
        const year = Number(match[3]);
        const date = new Date(year, month, day);
        // 31.02.2026 bi JS pretvorio u 03.03.2026 → takav unos je neispravan datum
        const sameDay =
          date.getFullYear() === year && date.getMonth() === month && date.getDate() === day;
        return sameDay ? date : this.invalid();
      }
    }
    return super.parse(value, parseFormat);
  }

  override format(date: Date, displayFormat: object | string): string {
    if (typeof displayFormat === 'string' && this.isValid(date)) {
      return formatDate(date, displayFormat, APP_LOCALE);
    }
    return super.format(date, displayFormat as object);
  }

  override getMonthNames(style: NameStyle): string[] {
    return Array.from({ length: 12 }, (_, month) =>
      formatDate(new Date(2017, month, 1), MONTH_PATTERNS[style], APP_LOCALE)
    );
  }

  /** Sunday first, as Material expects (1 January 2017 was a Sunday). */
  override getDayOfWeekNames(style: NameStyle): string[] {
    return Array.from({ length: 7 }, (_, day) =>
      formatDate(new Date(2017, 0, day + 1), DAY_PATTERNS[style], APP_LOCALE)
    );
  }

  /** Sedmica u kalendaru počinje ponedjeljkom (neki browseri ne znaju to za bs-BA). */
  override getFirstDayOfWeek(): number {
    return 1;
  }
}
