/** Same values as ThemePreference on the backend (sent as text). */
export type ThemePreference = 'Light' | 'Dark' | 'System';

export const THEME_PREFERENCES: readonly ThemePreference[] = ['Light', 'Dark', 'System'];

/** GET api/settings/me */
export interface GetMyUserSettingsQueryDto {
  theme: ThemePreference;
  /** one of environment.app.supportedLanguages, e.g. "bs" */
  language: string;
}

/** PUT api/settings/me */
export interface UpdateMyUserSettingsCommand {
  theme: ThemePreference;
  language: string;
}
