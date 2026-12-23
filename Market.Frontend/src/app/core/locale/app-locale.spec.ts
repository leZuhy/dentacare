import { TestBed } from '@angular/core/testing';
import { BS_DATE_FORMATS, BsDateAdapter, registerAppLocale } from './app-locale';

describe('BsDateAdapter', () => {
  registerAppLocale();
  const date = new Date(2026, 11, 5);
  let adapter: BsDateAdapter;

  beforeEach(() => {
    TestBed.configureTestingModule({ providers: [BsDateAdapter] });
    adapter = TestBed.inject(BsDateAdapter);
  });

  it('writes the input and the calendar title in Bosnian', () => {
    expect(adapter.format(date, BS_DATE_FORMATS.display.dateInput)).toBe('05.12.2026');
    expect(adapter.format(date, BS_DATE_FORMATS.display.monthYearLabel)).toBe('dec 2026');
    expect(adapter.format(date, BS_DATE_FORMATS.display.dateA11yLabel)).toBe('5. decembar 2026.');
  });

  it('gives Bosnian month and day names, Sunday first', () => {
    expect(adapter.getMonthNames('long')[0]).toBe('januar');
    expect(adapter.getMonthNames('long')[11]).toBe('decembar');
    expect(adapter.getDayOfWeekNames('long')[0]).toBe('nedjelja');
    expect(adapter.getDayOfWeekNames('long')[1]).toBe('ponedjeljak');
  });

  it('reads a typed date', () => {
    expect(adapter.parse('5.12.2026')).toEqual(date);
    expect(adapter.parse('05. 12. 2026.')).toEqual(date);
  });

  it('a day that does not exist is not a valid date', () => {
    expect(adapter.isValid(adapter.parse('31.02.2026')!)).toBe(false);
  });
});
