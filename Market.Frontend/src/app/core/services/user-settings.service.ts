import { computed, inject, Injectable, Injector, signal } from '@angular/core';
import { toObservable } from '@angular/core/rxjs-interop';
import { TranslateService } from '@ngx-translate/core';
import {
  catchError,
  concatMap,
  defaultIfEmpty,
  distinctUntilChanged,
  EMPTY,
  filter,
  map,
  Observable,
  of,
  Subject,
  switchMap,
  take,
  tap,
} from 'rxjs';
import { environment } from '../../../environments/environment';
import {
  GetMyUserSettingsQueryDto,
  THEME_PREFERENCES,
  ThemePreference,
} from '../../api-services/settings/settings-api.model';
import { SettingsApiService } from '../../api-services/settings/settings-api.service';
import { getErrorMessage } from '../interceptors/error-logging-interceptor.service';
import { AuthFacadeService } from './auth/auth-facade.service';
import { ToasterService } from './toaster.service';

// localStorage keys. The inline script in index.html reads the same keys: change both together.
const THEME_STORAGE_KEY = 'theme';
const LANGUAGE_STORAGE_KEY = 'language';

const DEFAULT_THEME: ThemePreference = 'System';
const DEFAULT_LANGUAGE = environment.app.supportedLanguages[0];

/**
 * Theme (light / dark / system) and language of the app. The only place that changes them.
 *
 * - The current values are signals; isDark is the real state, also when the theme is "System".
 * - A copy is kept in localStorage, so the app starts with the last choice before the server answers.
 * - When a user logs in (or the app starts with a saved session), their settings are loaded
 *   from the server (GET api/settings/me) and applied.
 * - Logout changes nothing: the theme and language stay in the browser.
 */
@Injectable({ providedIn: 'root' })
export class UserSettingsService {
  private api = inject(SettingsApiService);
  private translate = inject(TranslateService);
  private auth = inject(AuthFacadeService);
  private toaster = inject(ToasterService);
  private injector = inject(Injector);

  private readonly _theme = signal<ThemePreference>(DEFAULT_THEME);
  private readonly _language = signal<string>(DEFAULT_LANGUAGE);
  /** true when the operating system / browser is in dark mode */
  private readonly systemDark = signal(false);

  readonly theme = this._theme.asReadonly();
  readonly language = this._language.asReadonly();
  readonly isDark = computed(
    () => this._theme() === 'Dark' || (this._theme() === 'System' && this.systemDark()),
  );

  /**
   * Grows on every local change (save, language from the admin menu). A GET answer is applied
   * only if the counter did not change while it was on the way, so an older GET never
   * overwrites settings the user has just changed.
   */
  private changeCounter = 0;
  private initialized = false;

  /** Language changes from the admin menu, saved one after another (in the order they were clicked). */
  private readonly languageSaves = new Subject<string>();

  /** Called once, from AppComponent. */
  initialize(): void {
    if (this.initialized) {
      return;
    }
    this.initialized = true;

    this.translate.addLangs(environment.app.supportedLanguages);
    this.translate.setFallbackLang(DEFAULT_LANGUAGE);

    this.watchSystemTheme();
    this.applyTheme(this.readStoredTheme());
    this.applyLanguage(this.readStoredLanguage()).subscribe();

    this.loadForLoggedInUser();
    this.saveLanguageChanges();
  }

  /**
   * Saves both settings (PUT) and applies them only after the server accepted them.
   * Completes when the translations of the new language are loaded, so the caller can show
   * a message in the new language. If the translations fail to load, the save still succeeded.
   */
  save(theme: ThemePreference, language: string): Observable<void> {
    this.changeCounter++;
    return this.api.updateMy({ theme, language }).pipe(
      switchMap(() => {
        // a GET sent while the PUT was running may still carry the old values
        this.changeCounter++;
        this.applyTheme(theme);
        return this.applyLanguage(language);
      }),
    );
  }

  /**
   * Language from the admin menu: applied at once and saved with the current theme.
   * If saving fails, the language stays changed in this browser and a toast is shown.
   */
  changeLanguage(language: string): void {
    if (!this.isSupportedLanguage(language) || language === this._language()) {
      return;
    }
    this.changeCounter++;
    this.applyLanguage(language).subscribe();

    if (this.auth.isAuthenticated()) {
      this.languageSaves.next(language);
    }
  }

  // ---------- loading from the server ----------

  private loadForLoggedInUser(): void {
    toObservable(this.auth.currentUser, { injector: this.injector })
      .pipe(
        // a token refresh creates a new user object with the same userId: no new GET for that
        map((user) => user?.userId ?? null),
        distinctUntilChanged(),
        // switchMap drops the answer for the previous user;
        // an expired session (old token left in localStorage) sends no GET: a 401 there would
        // end in a redirect to the login page, also on public pages
        switchMap((userId) =>
          userId !== null && this.auth.hasValidSession() ? this.getIfNoLocalChange() : EMPTY,
        ),
      )
      .subscribe((settings) => {
        this.applyTheme(this.validTheme(settings.theme));
        this.applyLanguage(this.validLanguage(settings.language)).subscribe();
      });
  }

  private getIfNoLocalChange(): Observable<GetMyUserSettingsQueryDto> {
    const counterAtStart = this.changeCounter;
    return this.api.getMy().pipe(
      filter(() => this.changeCounter === counterAtStart),
      // on error the local copy stays, without a toast
      catchError(() => EMPTY),
    );
  }

  private saveLanguageChanges(): void {
    this.languageSaves
      .pipe(
        concatMap((language) =>
          this.api.updateMy({ theme: this._theme(), language }).pipe(
            tap(() => this.changeCounter++),
            catchError((err) => {
              this.toaster.error(getErrorMessage(err));
              return EMPTY;
            }),
          ),
        ),
      )
      .subscribe();
  }

  // ---------- applying ----------

  private applyTheme(theme: ThemePreference): void {
    // colorScheme is set before the signal, so code that reacts to isDark already reads new colors
    document.documentElement.style.colorScheme =
      theme === 'Light' ? 'light' : theme === 'Dark' ? 'dark' : 'light dark';
    this._theme.set(theme);
    this.writeStorage(THEME_STORAGE_KEY, theme);
  }

  /** Emits once, when the translations are loaded (also when loading them failed). */
  private applyLanguage(language: string): Observable<void> {
    document.documentElement.lang = language;
    this._language.set(language);
    this.writeStorage(LANGUAGE_STORAGE_KEY, language);

    return this.translate.use(language).pipe(
      take(1),
      map(() => undefined),
      catchError((error) => {
        console.error(`Error loading translations (/i18n/${language}.json):`, error);
        return of(undefined);
      }),
      defaultIfEmpty(undefined),
    );
  }

  /** "System" follows the system setting live: CSS does it alone, isDark needs the event. */
  private watchSystemTheme(): void {
    const media = window.matchMedia?.('(prefers-color-scheme: dark)');
    if (!media) {
      return;
    }
    this.systemDark.set(media.matches);
    media.addEventListener('change', (event) => this.systemDark.set(event.matches));
  }

  // ---------- localStorage (can be blocked, e.g. in some private modes) ----------

  private readStoredTheme(): ThemePreference {
    return this.validTheme(this.readStorage(THEME_STORAGE_KEY));
  }

  private readStoredLanguage(): string {
    return this.validLanguage(this.readStorage(LANGUAGE_STORAGE_KEY));
  }

  private readStorage(key: string): string | null {
    try {
      return localStorage.getItem(key);
    } catch {
      return null;
    }
  }

  private writeStorage(key: string, value: string): void {
    try {
      localStorage.setItem(key, value);
    } catch {
      // not available → the choice lasts only until the page is reloaded
    }
  }

  // ---------- validation ----------

  private validTheme(value: string | null | undefined): ThemePreference {
    return THEME_PREFERENCES.includes(value as ThemePreference)
      ? (value as ThemePreference)
      : DEFAULT_THEME;
  }

  private validLanguage(value: string | null | undefined): string {
    return value && this.isSupportedLanguage(value) ? value : DEFAULT_LANGUAGE;
  }

  private isSupportedLanguage(value: string): boolean {
    return environment.app.supportedLanguages.includes(value);
  }
}
