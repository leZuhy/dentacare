import { HttpClient } from '@angular/common/http';
import { inject, Injectable } from '@angular/core';
import { Observable } from 'rxjs';
import { environment } from '../../../environments/environment';
import { GetClinicSettingsQueryDto, UpdateClinicSettingsCommand } from './clinic-settings-api.model';

/**
 * Business settings of the clinic. One method per endpoint of ClinicSettingsController.
 */
@Injectable({
  providedIn: 'root',
})
export class ClinicSettingsApiService {
  private readonly baseUrl = `${environment.apiUrl}/api/clinic-settings`;
  private http = inject(HttpClient);

  /** GET api/clinic-settings (any logged-in user) */
  get(): Observable<GetClinicSettingsQueryDto> {
    return this.http.get<GetClinicSettingsQueryDto>(this.baseUrl);
  }

  /** PUT api/clinic-settings -> 204 (Admin only). 400 when the value is out of range. */
  update(payload: UpdateClinicSettingsCommand): Observable<void> {
    return this.http.put<void>(this.baseUrl, payload);
  }
}
