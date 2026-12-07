import { HttpClient } from '@angular/common/http';
import { inject, Injectable } from '@angular/core';
import { Observable } from 'rxjs';
import { environment } from '../../../environments/environment';
import { buildHttpParams } from '../../core/models/build-http-params';
import {
  GetDentistRatingByAppointmentQueryDto,
  ListMyDentistRatingsQueryDto,
  ListMyDentistRatingsRequest,
  UpsertDentistRatingCommand
} from './dentist-ratings-api.model';

/**
 * Dentist ratings (#28). The public list of a dentist's reviews is in PublicCatalogApiService.
 */
@Injectable({
  providedIn: 'root',
})
export class DentistRatingsApiService {
  private readonly appointmentsUrl = `${environment.apiUrl}/api/appointments`;
  private readonly ratingsUrl = `${environment.apiUrl}/api/ratings`;
  private http = inject(HttpClient);

  /**
   * PUT api/appointments/{id}/rating (Patient only, own Completed appointment).
   * 201 { id } = first rating, 204 = the existing rating was changed; the page treats both the same.
   * 400 invalid score/comment (field errors), 404 missing or someone else's appointment,
   * 409 the appointment is not Completed.
   */
  upsert(appointmentId: number, payload: UpsertDentistRatingCommand): Observable<void> {
    return this.http.put<void>(`${this.appointmentsUrl}/${appointmentId}/rating`, payload);
  }

  /**
   * GET api/appointments/{id}/rating -> the rating of an appointment.
   * 404 when there is no rating yet (or the appointment is missing / someone else's).
   */
  getByAppointment(appointmentId: number): Observable<GetDentistRatingByAppointmentQueryDto> {
    return this.http.get<GetDentistRatingByAppointmentQueryDto>(
      `${this.appointmentsUrl}/${appointmentId}/rating`
    );
  }

  /** GET api/ratings/my?paging... -> ratings of the logged-in dentist, newest first (Dentist only). */
  listMy(request: ListMyDentistRatingsRequest): Observable<ListMyDentistRatingsQueryDto> {
    return this.http.get<ListMyDentistRatingsQueryDto>(`${this.ratingsUrl}/my`, {
      params: buildHttpParams(request),
    });
  }
}
