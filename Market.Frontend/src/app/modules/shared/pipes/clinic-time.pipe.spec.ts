import { registerAppLocale } from '../../../core/locale/app-locale';
import { ClinicTimePipe } from './clinic-time.pipe';

describe('ClinicTimePipe', () => {
  registerAppLocale();
  const pipe = new ClinicTimePipe();

  it('winter: UTC + 1 h, Bosnian names', () => {
    expect(pipe.transform('2026-12-10T07:00:00Z', 'dateTime')).toBe('četvrtak, 10. decembar 2026. u 08:00');
  });

  it('summer: UTC + 2 h', () => {
    expect(pipe.transform('2026-07-15T07:00:00Z', 'dateTime')).toBe('srijeda, 15. juli 2026. u 09:00');
  });

  it('late evening in UTC is already the next day in the clinic', () => {
    expect(pipe.transform('2026-11-16T23:30:00Z', 'date')).toBe('utorak, 17. novembar 2026.');
  });

  // summer time starts on 28.03.2027 (02:00 -> 03:00) and ends on 25.10.2026 (03:00 -> 02:00)
  it.each([
    ['2027-03-28T00:59:00Z', '01:59'],
    ['2027-03-28T01:00:00Z', '03:00'],
    ['2026-10-25T00:30:00Z', '02:30'],
    ['2026-10-25T01:30:00Z', '02:30'],
    ['2026-10-25T02:00:00Z', '03:00'],
  ])('night of the clock change: %s -> %s', (utc, expected) => {
    expect(pipe.transform(utc)).toBe(expected);
  });

  it.each([null, undefined, '', 'not a date'])('no valid time (%s) -> empty text', (value) => {
    expect(pipe.transform(value)).toBe('');
  });
});
