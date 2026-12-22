import { Component, computed, inject } from '@angular/core';
import { AuthFacadeService } from '../../../core/services/auth/auth-facade.service';
import { UserSettingsService } from '../../../core/services/user-settings.service';

@Component({
  selector: 'app-admin-layout',
  standalone: false,
  templateUrl: './admin-layout.component.html',
  styleUrl: './admin-layout.component.scss'
})
export class AdminLayoutComponent {
  private settings = inject(UserSettingsService);
  auth = inject(AuthFacadeService);

  // names come from translations (COMMON.LANGUAGES.*); the codes must be in environment.app.supportedLanguages
  languages = [
    { code: 'bs', flag: '🇧🇦' },
    { code: 'en', flag: '🇬🇧' }
  ];

  /** follows the signal, so the flag also changes when the language is changed on the Settings page */
  currentLang = this.settings.language;
  currentLanguage = computed(() => this.languages.find((lang) => lang.code === this.currentLang()));

  /** Applied at once and saved on the server (with the current theme). */
  switchLanguage(langCode: string): void {
    this.settings.changeLanguage(langCode);
  }
}
