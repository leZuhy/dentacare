import { Component, DestroyRef, inject, OnInit } from "@angular/core";
import { takeUntilDestroyed } from "@angular/core/rxjs-interop";
import {
  FormControl,
  FormGroup,
  FormGroupDirective,
  Validators,
} from "@angular/forms";
import { TranslateService } from "@ngx-translate/core";
import { AuthApiService } from "../../../api-services/auth/auth-api.service";
import {
  GetMeQueryDto,
  UpdateMeCommand,
} from "../../../api-services/auth/auth-api.model";
import { BaseFormComponent } from "../../../core/components/base-classes/base-form-component";
import { applyServerErrors } from "../../../core/forms/server-errors";
import {
  AppValidators,
  CrossFieldErrorStateMatcher,
  PASSWORD_MIN_LENGTH,
} from "../../../core/forms/validators";
import { getErrorMessage } from "../../../core/interceptors/error-logging-interceptor.service";
import { AuthFacadeService } from "../../../core/services/auth/auth-facade.service";
import { ToasterService } from "../../../core/services/toaster.service";
import { USER_CONSTRAINTS } from "../user-constraints";
import { UpdateMyPatientProfileCommand } from "../../../api-services/patients/patients-api.model";
import { PatientsApiService } from "../../../api-services/patients/patients-api.service";
import { fromDateOnly, toDateOnly } from "../../../core/forms/date-only";
import { PATIENT_CONSTRAINTS } from "../patient-constraints";

/** Forma (a): lični podaci. Imena kontrola = imena polja API-ja (PUT /api/auth/me). */
interface ProfileForm {
  firstname: FormControl<string>;
  lastname: FormControl<string>;
  address: FormControl<string>;
  city: FormControl<string>;
}

/** Forma (b): promjena lozinke (POST /api/auth/change-password). */
interface ChangePasswordForm {
  currentPassword: FormControl<string>;
  newPassword: FormControl<string>;
  /** samo na frontendu – ne šalje se */
  confirmPassword: FormControl<string>;
}

/** Form (c): patient data (PUT /api/patients/me), role Patient only. */
interface PatientForm {
  phone: FormControl<string>;
  /** mat-datepicker uses a JS Date; it becomes "yyyy-MM-dd" only when it is sent */
  dateOfBirth: FormControl<Date | null>;
}

/**
 * "My profile": the same page for the admin (/admin/profile) and other users (/client/profile).
 * Declared in AccountModule (see account-module.ts).
 *
 * Independent forms on one page:
 * (a) profile: BaseFormComponent with this.form, loadData() = GET /api/auth/me, save() = PUT /api/auth/me
 *     (the email is only shown)
 * (b) password: its own form, state (isChangingPassword, passwordError) and submit.
 *     The server returns NEW tokens and logs out other devices; AuthFacadeService saves the tokens
 *     (like on refresh), so this user stays logged in.
 * (c) patient data: its own form, role Patient only.
 */
@Component({
  selector: "app-my-profile",
  standalone: false,
  templateUrl: "./my-profile.component.html",
  styleUrl: "./my-profile.component.scss",
})
export class MyProfileComponent
  extends BaseFormComponent<GetMeQueryDto, FormGroup<ProfileForm>>
  implements OnInit
{
  private authApi = inject(AuthApiService);
  private auth = inject(AuthFacadeService);
  private toaster = inject(ToasterService);
  private translate = inject(TranslateService);
  private destroyRef = inject(DestroyRef);
  private patientsApi = inject(PatientsApiService);

  private readonly limits = USER_CONSTRAINTS;
  protected readonly passwordMinLength = PASSWORD_MIN_LENGTH;
  /** polje "Ponovite lozinku" je u grešci i kad je greška 'passwordMismatch' na grupi */
  protected readonly passwordMatcher = new CrossFieldErrorStateMatcher(
    "passwordMismatch",
  );

  // === (b) promjena lozinke ===
  isChangingPassword = false;
  passwordError: string | null = null;

  readonly passwordForm = new FormGroup<ChangePasswordForm>(
    {
      currentPassword: new FormControl("", {
        nonNullable: true,
        validators: [Validators.required],
      }),
      newPassword: new FormControl("", {
        nonNullable: true,
        validators: [Validators.required, AppValidators.password],
      }),
      confirmPassword: new FormControl("", {
        nonNullable: true,
        validators: [Validators.required],
      }),
    },
    {
      validators: AppValidators.passwordsMatch(
        "newPassword",
        "confirmPassword",
      ),
    },
  );

  ngOnInit(): void {
    this.form = this.createProfileForm();
    this.initForm(true); // profil uvijek postoji → "edit" → loadData()
  }

  // === (c) patient data ===
  protected readonly patientLimits = PATIENT_CONSTRAINTS;
  isPatient = false;
  isLoadingPatient = false;
  isSavingPatient = false;
  /** true when GET /api/patients/me succeeded; only then the form is shown */
  patientLoaded = false;
  patientError: string | null = null;

  /** limits for mat-datepicker: not in the future, not older than maxAgeYears (same as the backend) */
  private readonly today = new Date();
  readonly maxBirthDate = this.today;
  readonly minBirthDate = new Date(
    this.today.getFullYear() - PATIENT_CONSTRAINTS.maxAgeYears,
    this.today.getMonth(),
    this.today.getDate(),
  );

  readonly patientForm = new FormGroup<PatientForm>({
    phone: new FormControl("", {
      nonNullable: true,
      validators: [
        Validators.maxLength(PATIENT_CONSTRAINTS.phoneMaxLength),
        AppValidators.phone(
          PATIENT_CONSTRAINTS.phoneMinDigits,
          PATIENT_CONSTRAINTS.phoneMaxDigits,
        ),
      ],
    }),
    dateOfBirth: new FormControl<Date | null>(null),
  });

  // === (a) profil ===

  protected loadData(): void {
    this.startLoading();

    this.authApi
      .getMe()
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe({
        next: (me) => {
          this.model = me;
          // reset (a ne setValue): forma je poslije učitavanja "čista" (pristine)
          this.form.reset({
            firstname: me.firstname,
            lastname: me.lastname,
            address: me.address ?? "",
            city: me.city ?? "",
          });
          this.isPatient = me.role === "Patient";
          if (this.isPatient) {
            this.loadPatientProfile();
          }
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

    const value = this.form.getRawValue();
    const command: UpdateMeCommand = {
      firstname: value.firstname.trim(),
      lastname: value.lastname.trim(),
      // prazno polje → null (adresa i grad nisu obavezni)
      address: value.address.trim() || null,
      city: value.city.trim() || null,
    };

    this.startLoading();
    this.authApi.updateMe(command).subscribe({
      next: () => {
        this.stopLoading();
        // snimljeno → forma je ponovo "čista", dugme "Sačuvaj" se gasi do sljedeće izmjene
        this.form.markAsPristine();
        this.toaster.success(this.translate.instant("ACCOUNT.PROFILE.SAVED"));
      },
      error: (err) => this.stopLoading(applyServerErrors(this.form, err)),
    });
  }

  // === (b) promjena lozinke ===

  /**
   * formDirective = <form #passwordFormDirective="ngForm"> iz templatea. Poslije uspjeha zovemo
   * formDirective.resetForm(), a ne samo passwordForm.reset(): resetForm() briše i "submitted",
   * pa prazna obavezna polja ne pocrvene odmah nakon uspješne promjene.
   */
  changePassword(formDirective: FormGroupDirective): void {
    this.passwordForm.markAllAsTouched();
    if (this.passwordForm.invalid || this.isChangingPassword) {
      return;
    }

    const value = this.passwordForm.getRawValue();
    this.isChangingPassword = true;
    this.passwordError = null;

    this.auth
      .changePassword({
        currentPassword: value.currentPassword,
        newPassword: value.newPassword,
      })
      .subscribe({
        next: () => {
          this.isChangingPassword = false;
          formDirective.resetForm();
          this.toaster.success(
            this.translate.instant("ACCOUNT.CHANGE_PASSWORD.SUCCESS"),
            5000,
          );
        },
        error: (err) => {
          this.isChangingPassword = false;
          // pogrešna trenutna lozinka → 400 na "currentPassword" → poruka ispod tog polja
          this.passwordError = applyServerErrors(this.passwordForm, err);
        },
      });
  }

  // === (c) patient data ===

  loadPatientProfile(): void {
    this.isLoadingPatient = true;
    this.patientError = null;

    this.patientsApi
      .getMyProfile()
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe({
        next: (profile) => {
          this.patientForm.reset({
            phone: profile.phone ?? "",
            dateOfBirth: profile.dateOfBirth
              ? fromDateOnly(profile.dateOfBirth)
              : null,
          });
          this.patientLoaded = true;
          this.isLoadingPatient = false;
        },
        error: (err) => {
          this.isLoadingPatient = false;
          this.patientError = getErrorMessage(err);
        },
      });
  }

  savePatientProfile(): void {
    this.patientForm.markAllAsTouched();
    if (this.patientForm.invalid || this.isSavingPatient) {
      return;
    }

    const value = this.patientForm.getRawValue();
    const command: UpdateMyPatientProfileCommand = {
      // empty field → null (clears the value on the backend)
      phone: value.phone.trim() || null,
      dateOfBirth: value.dateOfBirth ? toDateOnly(value.dateOfBirth) : null,
    };

    this.isSavingPatient = true;
    this.patientError = null;

    this.patientsApi.updateMyProfile(command).subscribe({
      next: () => {
        this.isSavingPatient = false;
        this.patientForm.markAsPristine();
        this.toaster.success(this.translate.instant("ACCOUNT.PATIENT.SAVED"));
      },
      error: (err) => {
        this.isSavingPatient = false;
        // 400 with an error on "phone" / "dateOfBirth" → message under that field
        this.patientError = applyServerErrors(this.patientForm, err);
      },
    });
  }

  private createProfileForm(): FormGroup<ProfileForm> {
    return new FormGroup<ProfileForm>({
      firstname: new FormControl("", {
        nonNullable: true,
        validators: [
          Validators.required,
          Validators.maxLength(this.limits.firstnameMaxLength),
        ],
      }),
      lastname: new FormControl("", {
        nonNullable: true,
        validators: [
          Validators.required,
          Validators.maxLength(this.limits.lastnameMaxLength),
        ],
      }),
      address: new FormControl("", {
        nonNullable: true,
        validators: [Validators.maxLength(this.limits.addressMaxLength)],
      }),
      city: new FormControl("", {
        nonNullable: true,
        validators: [Validators.maxLength(this.limits.cityMaxLength)],
      }),
    });
  }
}
