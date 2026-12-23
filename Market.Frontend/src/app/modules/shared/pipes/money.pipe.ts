import { formatCurrency } from '@angular/common';
import { inject, LOCALE_ID, Pipe, PipeTransform } from '@angular/core';
import { CurrencyService } from '../../../core/services/currency/currency.service';

/**
 * Amount in KM → text in the currency the user selected in the header (e.g. "51,13 €").
 *
 *   {{ service.priceBam | money }}
 *
 * The format (decimal comma, symbol after the amount) follows the bs-BA locale (see core/locale/app-locale.ts),
 * and the number of decimals and the symbol come from the server's currency list.
 *
 * Why the pipe is "impure" (pure: false):
 * the result depends not only on the input (amount) but also on the selected currency, which is GLOBAL state
 * (a signal in CurrencyService). A pure pipe runs again only when its input changes, so after a currency
 * change in the header it would still show the old currency. An impure pipe runs on every change
 * detection (like AsyncPipe and TranslatePipe), so we keep the last result below and format again
 * only when the amount or the currency changes.
 *
 * Note: this is ONLY for display. The server calculates the real amount of an invoice.
 */
@Pipe({
  name: 'money',
  standalone: false,
  pure: false
})
export class MoneyPipe implements PipeTransform {
  private currency = inject(CurrencyService);
  private locale = inject(LOCALE_ID);

  private lastKey: string | null = null;
  private lastResult = '';

  constructor() {
    // the currency list is loaded once for the whole app
    this.currency.ensureLoaded();
  }

  transform(amountInBase: number | null | undefined): string {
    if (amountInBase === null || amountInBase === undefined || Number.isNaN(amountInBase)) {
      return '';
    }

    // reading the signal → Angular knows this template depends on the selected currency
    const selected = this.currency.selected();

    const key = `${amountInBase}|${selected.code}|${selected.rateToBase}`;
    if (key !== this.lastKey) {
      const digits = `1.${selected.decimalPlaces}-${selected.decimalPlaces}`;
      this.lastResult = formatCurrency(
        this.currency.fromBase(amountInBase),
        this.locale,
        selected.symbol,
        selected.code,
        digits
      );
      this.lastKey = key;
    }
    return this.lastResult;
  }
}
