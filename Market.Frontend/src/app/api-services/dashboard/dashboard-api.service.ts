import { inject, Injectable } from '@angular/core';
import { HttpClient } from '@angular/common/http';
import { Observable } from 'rxjs';
import { environment } from '../../../environments/environment';
import { GetAdminDashboardQueryDto, GetPatientDashboardQueryDto } from './dashboard-api.model';

/**
 * Dashboards. One method per endpoint of DashboardController.
 * getPatient: Patient only (the patient comes from the token); getAdmin: Admin only.
 */
@Injectable({
  providedIn: 'root'
})
export class DashboardApiService {
  private readonly baseUrl = `${environment.apiUrl}/api/dashboard`;
  private http = inject(HttpClient);

  /** GET api/dashboard/patient */
  getPatient(): Observable<GetPatientDashboardQueryDto> {
    return this.http.get<GetPatientDashboardQueryDto>(`${this.baseUrl}/patient`);
  }

  /** GET api/dashboard/admin */
  getAdmin(): Observable<GetAdminDashboardQueryDto> {
    return this.http.get<GetAdminDashboardQueryDto>(`${this.baseUrl}/admin`);
  }
}
