import { Component, DestroyRef, inject, OnInit } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { FormControl, FormGroup, Validators } from '@angular/forms';
import { TranslateService } from '@ngx-translate/core';
import { GetClinicSettingsQueryDto } from '../../../api-services/clinic-settings/clinic-settings-api.model';
import { ClinicSettingsApiService } from '../../../api-services/clinic-settings/clinic-settings-api.service';
import { BaseFormComponent } from '../../../core/components/base-classes/base-form-component';
import { applyServerErrors } from '../../../core/forms/server-errors';
import { AppValidators } from '../../../core/forms/validators';
import { getErrorMessage } from '../../../core/interceptors/error-logging-interceptor.service';
import { ToasterService } from '../../../core/services/toaster.service';
import { CLINIC_SETTINGS_CONSTRAINTS } from '../clinic-settings-constraints';

/** Control names = field names of the API (PUT api/clinic-settings). */
interface ClinicSettingsForm {
  cancellationMinHoursBefore: FormControl<number | null>;
}

/**
 * Card "Clinic settings" on the settings page, shown only to the admin.
 * It has its own form, separate from the theme and language.
 */
@Component({
  selector: 'app-clinic-settings',
  standalone: false,
  templateUrl: './clinic-settings.component.html',
  // same look as the theme and language card
  styleUrl: '../my-settings/my-settings.component.scss',
})
export class ClinicSettingsComponent
  extends BaseFormComponent<GetClinicSettingsQueryDto, FormGroup<ClinicSettingsForm>>
  implements OnInit
{
  private api = inject(ClinicSettingsApiService);
  private toaster = inject(ToasterService);
  private translate = inject(TranslateService);
  private destroyRef = inject(DestroyRef);

  protected readonly limits = CLINIC_SETTINGS_CONSTRAINTS;

  ngOnInit(): void {
    this.form = new FormGroup<ClinicSettingsForm>({
      cancellationMinHoursBefore: new FormControl<number | null>(null, [
        Validators.required,
        Validators.min(this.limits.cancellationHoursMin),
        Validators.max(this.limits.cancellationHoursMax),
        AppValidators.integer,
      ]),
    });
    this.initForm(true); // the settings always exist → loadData()
  }

  protected loadData(): void {
    this.startLoading();

    this.api
      .get()
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe({
        next: (settings) => {
          this.model = settings;
          this.form.reset(settings);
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

    // not null: onSubmit() calls save() only when the form is valid (required)
    const cancellationMinHoursBefore = this.form.getRawValue().cancellationMinHoursBefore!;

    this.startLoading();
    this.api
      .update({ cancellationMinHoursBefore })
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe({
        next: () => {
          this.model = { cancellationMinHoursBefore };
          this.stopLoading();
          this.form.markAsPristine();
          this.toaster.success(this.translate.instant('ACCOUNT.CLINIC_SETTINGS.SAVED'));
        },
        error: (err) => this.stopLoading(applyServerErrors(this.form, err)),
      });
  }
}
