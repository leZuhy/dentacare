import { formatDate } from '@angular/common';
import { Pipe, PipeTransform } from '@angular/core';
import { environment } from '../../../../environments/environment';
import { APP_LOCALE } from '../../../core/locale/app-locale';

/** What to show: only the time, only the date, or both. */
export type ClinicTimeFormat = 'time' | 'date' | 'dateTime';

/**
 * UTC time from the server ("2026-11-16T07:00:00Z") -> text in the CLINIC time zone.
 *
 *   {{ slot.startUtc | clinicTime }}             -> 08:00
 *   {{ slot.startUtc | clinicTime: 'date' }}     -> ponedjeljak, 16. novembar 2026.
 *   {{ slot.startUtc | clinicTime: 'dateTime' }} -> ponedjeljak, 16. novembar 2026. u 08:00
 *
 * The text comes from Angular's formatDate and not from Intl: some browsers have no Bosnian data
 * in Intl and show "2026 M12 10, Thu". Intl only gives the zone's offset for that moment,
 * because formatDate takes an offset and not a zone name (+01:00 in winter, +02:00 in summer).
 * Clinic zone and not the browser's zone: the patient comes to the clinic at the clinic's time.
 *
 * Only for display. The value sent back to the server is always the original string.
 */
@Pipe({
  name: 'clinicTime',
  standalone: false,
})
export class ClinicTimePipe implements PipeTransform {
  private readonly timeZone = environment.clinic.timeZoneId;

  /** Used only to read the offset; every browser has en-US. */
  private readonly offsetFormatter = new Intl.DateTimeFormat('en-US', {
    timeZone: this.timeZone,
    timeZoneName: 'longOffset',
  });

  transform(utc: string | null | undefined, format: ClinicTimeFormat = 'time'): string {
    if (!utc) {
      return '';
    }

    const moment = new Date(utc);
    if (Number.isNaN(moment.getTime())) {
      return '';
    }

    const offset = this.getOffset(moment);
    const time = formatDate(moment, 'HH:mm', APP_LOCALE, offset);
    const date = formatDate(moment, 'EEEE, d. MMMM y.', APP_LOCALE, offset);

    switch (format) {
      case 'date':
        return date;
      case 'dateTime':
        return `${date} u ${time}`;
      default:
        return time;
    }
  }

  /** Offset of the clinic zone at the given moment, e.g. "GMT+01:00". */
  private getOffset(moment: Date): string {
    const parts = this.offsetFormatter.formatToParts(moment);
    return parts.find((part) => part.type === 'timeZoneName')!.value;
  }
}
