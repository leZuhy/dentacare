import { HttpClient } from '@angular/common/http';
import { inject, Injectable } from '@angular/core';
import { Observable } from 'rxjs';
import { environment } from '../../../environments/environment';
import { buildHttpParams } from '../../core/models/build-http-params';
import {
  CompleteAppointmentCommand,
  CreateAppointmentCommand,
  CreateAppointmentCommandDto,
  CreateStripeCheckoutCommandDto,
  ChangeInvoiceCurrencyCommand,
  StripePaymentStateDto,
  GetAppointmentInvoiceQueryDto,
  GetDentistScheduleQueryDto,
  GetDentistScheduleRequest,
  GetMyAppointmentByIdQueryDto,
  ListMyAppointmentsRequest,
  ListMyAppointmentsResponse,
  ListRescheduleFreeSlotsQueryDto,
  ListRescheduleFreeSlotsRequest,
  PayInvoiceCommand,
  RescheduleAppointmentCommand
} from './appointments-api.model';
import { CreatedResponse } from '../../core/models/created-response';

/**
 * Appointments. One method per endpoint of AppointmentsController.
 */
@Injectable({
  providedIn: 'root',
})
export class AppointmentsApiService {
  private readonly baseUrl = `${environment.apiUrl}/api/appointments`;
  private http = inject(HttpClient);

  /**
   * POST api/appointments -> 201 + confirmation (Patient only).
   * 409 when the slot was taken in the meantime or the patient is busy at that time.
   */
  create(payload: CreateAppointmentCommand): Observable<CreateAppointmentCommandDto> {
    return this.http.post<CreateAppointmentCommandDto>(this.baseUrl, payload);
  }

  /**
   * GET api/appointments/my?period=&status=&paging... -> the logged-in patient's appointments.
   * 400 for an unknown period or status.
   */
  listMy(request: ListMyAppointmentsRequest): Observable<ListMyAppointmentsResponse> {
    return this.http.get<ListMyAppointmentsResponse>(`${this.baseUrl}/my`, {
      params: buildHttpParams(request),
    });
  }

  /**
   * GET api/appointments/my/{id} -> details of one appointment of the logged-in patient.
   * 404 when it does not exist OR belongs to someone else (the same answer, so nothing is revealed).
   */
  getMyById(id: number): Observable<GetMyAppointmentByIdQueryDto> {
    return this.http.get<GetMyAppointmentByIdQueryDto>(`${this.baseUrl}/my/${id}`);
  }

  /**
   * GET api/appointments/{id}/invoice -> invoice of the logged-in user's appointment.
   * 404 when the appointment does not exist, belongs to someone else, or has no invoice
   * (older completed appointments have none).
   */
  getInvoice(appointmentId: number): Observable<GetAppointmentInvoiceQueryDto> {
    return this.http.get<GetAppointmentInvoiceQueryDto>(`${this.baseUrl}/${appointmentId}/invoice`);
  }

  /**
   * POST api/appointments/{id}/invoice/payment -> 201 + { id } of the payment (Patient only).
   * id is the APPOINTMENT id. The currency only confirms the invoice's currency;
   * the server copies the amount and rate from the invoice.
   * 400 when the currency is empty or not allowed (Clinic:PaymentCurrencies).
   * 404 when the appointment does not exist, belongs to someone else, or has no invoice.
   * 409 when the invoice is already paid (also on a double click)
   * or when the currency is not the invoice's currency (changed in the meantime).
   */
  payInvoice(appointmentId: number, currencyCode: string): Observable<CreatedResponse> {
    const payload: PayInvoiceCommand = { currencyCode };
    return this.http.post<CreatedResponse>(`${this.baseUrl}/${appointmentId}/invoice/payment`, payload);
  }

  /**
   * PUT api/appointments/{id}/invoice/currency -> 204 (Patient only).
   * id is the APPOINTMENT id. The server converts totalBam at today's rate
   * and locks the amount and the rate on the invoice.
   * 400 when the currency is empty or not allowed (Clinic:PaymentCurrencies).
   * 404 when the appointment does not exist, belongs to someone else, or has no invoice.
   * 409 when the invoice is not Unpaid or a card payment is open.
   */
  changeInvoiceCurrency(appointmentId: number, currencyCode: string): Observable<void> {
    const payload: ChangeInvoiceCurrencyCommand = { currencyCode };
    return this.http.put<void>(`${this.baseUrl}/${appointmentId}/invoice/currency`, payload);
  }

  /**
   * POST api/appointments/{id}/invoice/stripe-checkout -> 200 + { url } (Patient only, no body).
   * id is the APPOINTMENT id. The Stripe session is made for the amount and currency
   * locked on the invoice. An open session is continued (the same url comes back).
   * 404 when the appointment does not exist, belongs to someone else, or has no invoice.
   * 409 when the invoice is not Unpaid or Stripe is not available at the moment.
   */
  createStripeCheckout(appointmentId: number): Observable<CreateStripeCheckoutCommandDto> {
    return this.http.post<CreateStripeCheckoutCommandDto>(
      `${this.baseUrl}/${appointmentId}/invoice/stripe-checkout`,
      {}
    );
  }

  /**
   * POST api/appointments/{id}/invoice/stripe-confirm -> 200 + { state } (Patient only, no body).
   * id is the APPOINTMENT id. The server asks Stripe about the session saved on the invoice
   * and saves the payment if it is paid. Safe to call many times.
   * 404 when the appointment does not exist, belongs to someone else, or has no invoice.
   * 409 when the invoice was paid in another way or Stripe is not available at the moment.
   */
  confirmStripePayment(appointmentId: number): Observable<StripePaymentStateDto> {
    return this.http.post<StripePaymentStateDto>(
      `${this.baseUrl}/${appointmentId}/invoice/stripe-confirm`,
      null
    );
  }

  /**
   * POST api/appointments/{id}/invoice/stripe-cancel -> 200 + { state } (Patient only, no body).
   * Gives up the started card payment: the server closes the session on Stripe.
   * state is Paid when the patient had already paid. 404 and 409 as in stripe-confirm.
   */
  cancelStripePayment(appointmentId: number): Observable<StripePaymentStateDto> {
    return this.http.post<StripePaymentStateDto>(
      `${this.baseUrl}/${appointmentId}/invoice/stripe-cancel`,
      null
    );
  }

  /**
   * GET api/appointments/schedule?date=yyyy-MM-dd -> one day of the logged-in dentist
   * (working hours + appointments, cancelled ones included). Dentist only (others get 403).
   * 400 when date is missing or invalid.
   */
  getDentistSchedule(date: string): Observable<GetDentistScheduleQueryDto> {
    const request: GetDentistScheduleRequest = { date };
    return this.http.get<GetDentistScheduleQueryDto>(`${this.baseUrl}/schedule`, {
      params: buildHttpParams(request),
    });
  }

  /**
   * POST api/appointments/{id}/cancel (no body) -> 204 (Patient or Dentist, own appointment only).
   * 404 when it does not exist OR belongs to someone else.
   * 409 when it is not Scheduled or starts sooner than the cancellation deadline (clinic settings).
   */
  cancel(id: number): Observable<void> {
    return this.http.post<void>(`${this.baseUrl}/${id}/cancel`, null);
  }

  /**
   * GET api/appointments/{id}/free-slots?fromDate=&toDate= -> free slots for moving
   * the logged-in patient's appointment (the appointment does not block itself).
   * 400 for invalid dates, 404 for a missing or someone else's appointment,
   * 409 when it is not Scheduled or starts sooner than the cancellation deadline (clinic settings).
   */
  getRescheduleFreeSlots(
    id: number,
    request: ListRescheduleFreeSlotsRequest
  ): Observable<ListRescheduleFreeSlotsQueryDto[]> {
    return this.http.get<ListRescheduleFreeSlotsQueryDto[]>(`${this.baseUrl}/${id}/free-slots`, {
      params: buildHttpParams(request),
    });
  }

  /**
   * POST api/appointments/{id}/reschedule -> 204 (Patient only, own appointment only).
   * 404 when it does not exist OR belongs to someone else.
   * 409 when the slot is no longer free, the patient is busy at that time, it is too late
   * (the cancellation deadline counts from the OLD start), etc. The message is in Bosnian.
   */
  reschedule(id: number, payload: RescheduleAppointmentCommand): Observable<void> {
    return this.http.post<void>(`${this.baseUrl}/${id}/reschedule`, payload);
  }

  /**
   * POST api/appointments/{id}/complete -> 204 (Dentist only, own appointment only).
   * 400 for invalid findings/therapy/service ids (field errors, see applyServerErrors).
   * 404 when it does not exist OR belongs to another dentist.
   * 409 when it is not Scheduled, has not started yet, or a chosen service is no longer active.
   */
  complete(id: number, payload: CompleteAppointmentCommand): Observable<void> {
    return this.http.post<void>(`${this.baseUrl}/${id}/complete`, payload);
  }
}
