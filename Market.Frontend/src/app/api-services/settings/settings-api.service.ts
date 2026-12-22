import { HttpClient } from '@angular/common/http';
import { inject, Injectable } from '@angular/core';
import { Observable } from 'rxjs';
import { environment } from '../../../environments/environment';
import { GetMyUserSettingsQueryDto, UpdateMyUserSettingsCommand } from './settings-api.model';

/**
 * Settings of the logged-in user (all roles). One method per endpoint of SettingsController.
 * Use UserSettingsService instead of calling this directly: it also applies the theme and language.
 */
@Injectable({
  providedIn: 'root',
})
export class SettingsApiService {
  private readonly baseUrl = `${environment.apiUrl}/api/settings`;
  private http = inject(HttpClient);

  /** GET /api/settings/me - a user without saved settings gets the default (System, bs). */
  getMy(): Observable<GetMyUserSettingsQueryDto> {
    return this.http.get<GetMyUserSettingsQueryDto>(`${this.baseUrl}/me`);
  }

  /** PUT /api/settings/me -> 204. */
  updateMy(payload: UpdateMyUserSettingsCommand): Observable<void> {
    return this.http.put<void>(`${this.baseUrl}/me`, payload);
  }
}
