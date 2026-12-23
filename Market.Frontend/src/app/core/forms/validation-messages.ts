import { ValidationErrors } from "@angular/forms";

/**
 * Poruka za grešku validacije:
 *  - key/params → ključ prevoda (public/i18n/*.json) i parametri za TranslatePipe
 *  - text       → gotov tekst (poruka sa backenda, vidi core/forms/server-errors.ts)
 */
export interface ValidationMessage {
  key?: string;
  params?: Record<string, unknown>;
  text?: string;
}

type MessageFactory = (error: any) => ValidationMessage;

/**
 * Ključ greške (Angular / AppValidators / Material) → poruka.
 * Novi validator = nova linija ovdje + ključ u bs.json i en.json.
 */
const DEFAULT_MESSAGES: Record<string, MessageFactory> = {
  required: () => ({ key: "VALIDATION.REQUIRED" }),
  email: () => ({ key: "VALIDATION.EMAIL" }),
  minlength: (e) => ({
    key: "VALIDATION.MIN_LENGTH",
    params: { min: e.requiredLength },
  }),
  maxlength: (e) => ({
    key: "VALIDATION.MAX_LENGTH",
    params: { max: e.requiredLength },
  }),
  min: (e) => ({ key: "VALIDATION.MIN_VALUE", params: { min: e.min } }),
  max: (e) => ({ key: "VALIDATION.MAX_VALUE", params: { max: e.max } }),
  pattern: () => ({ key: "VALIDATION.PATTERN" }),
  // AppValidators (core/forms/validators.ts)
  integer: () => ({ key: "VALIDATION.INTEGER" }),
  url: () => ({ key: "VALIDATION.URL" }),
  urlOrPath: () => ({ key: "VALIDATION.URL_OR_PATH" }),
  maxDecimals: (e) => ({
    key: "VALIDATION.MAX_DECIMALS",
    params: { max: e.max },
  }),
  multipleOf: (e) => ({
    key: "VALIDATION.MULTIPLE_OF",
    params: { step: e.step },
  }),
  dateRange: () => ({ key: "VALIDATION.DATE_RANGE" }),
  timeRange: () => ({ key: "VALIDATION.TIME_RANGE" }),
  password: (e) => ({
    key: "VALIDATION.PASSWORD",
    params: { min: e.minLength },
  }),
  phone: (e) => ({
    key: "VALIDATION.PHONE_DIGITS",
    params: { min: e.minDigits, max: e.maxDigits },
  }),
  passwordMismatch: () => ({ key: "VALIDATION.PASSWORD_MATCH" }),
  // mat-datepicker: tekst u polju nije datum
  matDatepickerParse: () => ({ key: "VALIDATION.DATE" }),
  // mat-datepicker: date before [min] / after [max]
  matDatepickerMin: () => ({ key: "VALIDATION.DATE_MIN" }),
  matDatepickerMax: () => ({ key: "VALIDATION.DATE_MAX" }),
  utcIsoString: () => ({ key: "VALIDATION.UTC_TIME" }),
  notBlank: () => ({ key: "VALIDATION.NOT_BLANK" }),
};

/**
 * Returns the message for the FIRST error of the control (or null when there are no errors).
 *
 * @param errors   control.errors
 * @param custom   messages for one form: error key → translation key,
 *                 e.g. { nameTaken: 'MODULE.FORM.NAME_TAKEN' } (they win over the defaults)
 *
 * Not called directly in a template: use <app-fit-field-error [control]="...">.
 */
export function getValidationMessage(
  errors: ValidationErrors | null | undefined,
  custom: Record<string, string> = {},
): ValidationMessage | null {
  if (!errors) {
    return null;
  }

  // greška sa backenda ima prednost: to je ono što je server odbio
  if (typeof errors["server"] === "string") {
    return { text: errors["server"] };
  }

  const errorKey = Object.keys(errors)[0];
  if (!errorKey) {
    return null;
  }

  if (custom[errorKey]) {
    return { key: custom[errorKey] };
  }

  const factory = DEFAULT_MESSAGES[errorKey];
  return factory ? factory(errors[errorKey]) : { key: "VALIDATION.CUSTOM" };
}
