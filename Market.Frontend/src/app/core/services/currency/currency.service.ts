import { computed, inject, Injectable, signal } from '@angular/core';
import { CurrenciesApiService } from '../../../api-services/currencies/currencies-api.service';
import { ListCurrenciesQueryDto } from '../../../api-services/currencies/currencies-api.model';

/** The currency in which the user wants to SEE prices. */
export interface DisplayCurrency {
  code: string;
  name: string;
  symbol: string;
  decimalPlaces: number;
  /** how many KM 1 unit of this currency is worth */
  rateToBase: number;
  isBase: boolean;
}

/** Base currency, used until the currency list is loaded (or when loading fails). */
export const BASE_CURRENCY: DisplayCurrency = {
  code: 'BAM',
  name: 'Konvertibilna marka',
  symbol: 'KM',
  decimalPlaces: 2,
  rateToBase: 1,
  isBase: true
};

/**
 * Selected currency for SHOWING prices (signal) + conversion from KM.
 *
 * - The currency list (GET /Currencies) is loaded once, on first use (ensureLoaded).
 * - The choice is saved in localStorage; the default is KM.
 * - fromBase() is ONLY for display: prices are in KM and the server calculates the amounts.
 *   The exact conversion for a date goes through GET /Currencies/convert (page /converter).
 *
 * Not used directly in a template: for prices use the pipe {{ service.priceBam | money }}.
 */
@Injectable({ providedIn: 'root' })
export class CurrencyService {
  private api = inject(CurrenciesApiService);

  private readonly STORAGE_KEY = 'currency';

  private readonly _currencies = signal<DisplayCurrency[]>([BASE_CURRENCY]);
  private readonly _selectedCode = signal<string>(this.readStoredCode() ?? BASE_CURRENCY.code);
  private loadState: 'idle' | 'loading' | 'loaded' = 'idle';

  /** Currencies that can be selected (only those with a rate). */
  readonly currencies = this._currencies.asReadonly();

  /** Selected currency; KM until the list is loaded (or when the selected currency no longer exists). */
  readonly selected = computed<DisplayCurrency>(
    () => this._currencies().find((c) => c.code === this._selectedCode()) ?? BASE_CURRENCY
  );

  /** true when prices are shown in KM (then there is no note about an informative amount). */
  readonly isBaseSelected = computed(() => this.selected().isBase);

  /** Loads the currency list if it is not loaded yet. Can be called many times. */
  ensureLoaded(): void {
    if (this.loadState !== 'idle') {
      return;
    }
    this.load();
  }

  /** Loads the rates again (e.g. after the admin adds a rate or refreshes the rate list). */
  reload(): void {
    if (this.loadState === 'loading') {
      return;
    }
    this.load();
  }

  select(code: string): void {
    this._selectedCode.set(code);
    try {
      localStorage.setItem(this.STORAGE_KEY, code);
    } catch {
      // localStorage is not available (private mode, blocked) → the choice lasts only until a refresh
    }
  }

  /** Amount in KM → amount in the selected currency (not rounded; the pipe rounds it for display). */
  fromBase(amountInBase: number): number {
    return amountInBase / this.selected().rateToBase;
  }

  private load(): void {
    this.loadState = 'loading';
    this.api.list().subscribe({
      next: (items) => {
        const usable = items
          .filter((c) => c.isBase || (c.rateToBase !== null && c.rateToBase > 0))
          .map((c) => this.toDisplayCurrency(c));
        // the base currency is always in the list, even when the server does not return it first
        this._currencies.set(usable.some((c) => c.isBase) ? usable : [BASE_CURRENCY, ...usable]);
        this.loadState = 'loaded';
      },
      error: (err) => {
        // without the currency list prices stay in KM; the next ensureLoaded() tries again
        this.loadState = 'idle';
        console.error('Load currencies error:', err);
      }
    });
  }

  private toDisplayCurrency(dto: ListCurrenciesQueryDto): DisplayCurrency {
    return {
      code: dto.code,
      name: dto.name,
      symbol: dto.symbol,
      decimalPlaces: dto.decimalPlaces,
      rateToBase: dto.isBase ? 1 : (dto.rateToBase as number),
      isBase: dto.isBase
    };
  }

  private readStoredCode(): string | null {
    try {
      return localStorage.getItem(this.STORAGE_KEY);
    } catch {
      return null;
    }
  }
}
