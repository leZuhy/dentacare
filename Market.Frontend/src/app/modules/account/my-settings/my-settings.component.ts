import { Component, DestroyRef, effect, inject, OnInit, untracked } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { FormControl, FormGroup, Validators } from '@angular/forms';
import { TranslateService } from '@ngx-translate/core';
import { environment } from '../../../../environments/environment';
import {
  GetMyUserSettingsQueryDto,
  THEME_PREFERENCES,
  ThemePreference,
} from '../../../api-services/settings/settings-api.model';
import { SettingsApiService } from '../../../api-services/settings/settings-api.service';
import { BaseFormComponent } from '../../../core/components/base-classes/base-form-component';
import { applyServerErrors } from '../../../core/forms/server-errors';
import { getErrorMessage } from '../../../core/interceptors/error-logging-interceptor.service';
import { CurrentUserService } from '../../../core/services/auth/current-user.service';
import { ToasterService } from '../../../core/services/toaster.service';
import { UserSettingsService } from '../../../core/services/user-settings.service';

/** Control names = field names of the API (PUT api/settings/me). */
interface SettingsForm {
  theme: FormControl<ThemePreference>;
  language: FormControl<string>;
}

/**
 * "Settings" - theme and language, and for the admin also the clinic settings. The same page for all roles (/admin/settings and /client/settings),
 * declared in AccountModule.
 *
 * loadData() = GET api/settings/me, save() = PUT through UserSettingsService, which applies the
 * theme and language only after the server accepted them.
 */
@Component({
  selector: 'app-my-settings',
  standalone: false,
  templateUrl: './my-settings.component.html',
  styleUrl: './my-settings.component.scss',
})
export class MySettingsComponent
  extends BaseFormComponent<GetMyUserSettingsQueryDto, FormGroup<SettingsForm>>
  implements OnInit
{
  private api = inject(SettingsApiService);
  private settings = inject(UserSettingsService);
  private toaster = inject(ToasterService);
  private translate = inject(TranslateService);
  private destroyRef = inject(DestroyRef);

  /** only the admin sees the card with the clinic settings */
  protected readonly isAdmin = inject(CurrentUserService).isAdmin;
  protected readonly themes = THEME_PREFERENCES;
  protected readonly languages = environment.app.supportedLanguages;

  constructor() {
    super();

    // language changed elsewhere (admin menu): only the language field follows it,
    // an unsaved theme choice on the form stays
    effect(() => {
      const language = this.settings.language();
      untracked(() => this.syncLanguage(language));
    });
  }

  ngOnInit(): void {
    this.form = new FormGroup<SettingsForm>({
      theme: new FormControl<ThemePreference>('System', {
        nonNullable: true,
        validators: [Validators.required],
      }),
      language: new FormControl(environment.app.supportedLanguages[0], {
        nonNullable: true,
        validators: [Validators.required],
      }),
    });
    this.initForm(true); // settings always exist (the server gives defaults) → loadData()
  }

  protected loadData(): void {
    this.startLoading();

    this.api
      .getMy()
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe({
        next: (settings) => {
          this.model = settings;
          // reset (not setValue): the form is pristine after loading
          this.form.reset({ theme: settings.theme, language: settings.language });
          this.stopLoading();
        },
        error: (err) => this.stopLoading(getErrorMessage(err)),
      });
  }

  retry(): void {
    this.loadData();
  }

  protected save(): void {
    if (this.isLoading) {
      return;
    }

    const { theme, language } = this.form.getRawValue();

    this.startLoading();
    // no takeUntilDestroyed: if the user leaves the page right away, the PUT still finishes
    // and the theme and language are still applied
    this.settings
      .save(theme, language)
      .subscribe({
        // emits after the new language's translations are loaded → the message is in the new language
        next: () => {
          this.model = { theme, language };
          this.stopLoading();
          this.form.markAsPristine();
          this.toaster.success(this.translate.instant('ACCOUNT.SETTINGS.SAVED'));
        },
        error: (err) => this.stopLoading(applyServerErrors(this.form, err)),
      });
  }

  /** The theme toggle has no mat-error of its own, so its error is shown below it. */
  get showThemeError(): boolean {
    const control = this.form.controls.theme;
    return control.touched && control.invalid;
  }

  private syncLanguage(language: string): void {
    const control = this.form?.controls.language;
    if (!control || control.value === language) {
      return;
    }
    control.setValue(language, { emitEvent: false });
    // the field now shows the saved language, so it has no unsaved change
    control.markAsPristine();
    if (this.model) {
      this.model = { ...this.model, language };
    }
  }
}
