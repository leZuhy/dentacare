import { inject, Injectable } from '@angular/core';
import { HttpClient } from '@angular/common/http';
import { Observable } from 'rxjs';
import { environment } from '../../../environments/environment';
import { buildHttpParams } from '../../core/models/build-http-params';
import {
  ListInvoiceRequest,
  ListInvoiceResponse,
  ListMyInvoiceRequest,
  ListMyInvoiceResponse
} from './invoices-api.model';

/**
 * Invoices. One method per endpoint of InvoicesController.
 * list and refund: Admin only; listMy: Patient only.
 */
@Injectable({
  providedIn: 'root'
})
export class InvoicesApiService {
  private readonly baseUrl = `${environment.apiUrl}/api/invoices`;
  private http = inject(HttpClient);

  /** GET api/invoices?status=&search=&paging... -> paid and refunded invoices, newest first */
  list(request: ListInvoiceRequest): Observable<ListInvoiceResponse> {
    return this.http.get<ListInvoiceResponse>(this.baseUrl, { params: buildHttpParams(request) });
  }

  /**
   * GET api/invoices/my?status=&paging... -> invoices of the logged-in patient, newest first.
   * The patient comes from the token, never from the request. 400 for an unknown status.
   */
  listMy(request: ListMyInvoiceRequest): Observable<ListMyInvoiceResponse> {
    return this.http.get<ListMyInvoiceResponse>(`${this.baseUrl}/my`, {
      params: buildHttpParams(request)
    });
  }

  /**
   * POST api/invoices/{id}/refund -> 204 (no body).
   * id is the INVOICE id (not the appointment id).
   * 404 when the invoice does not exist.
   * 409 when the invoice is not Paid (already refunded), Stripe refused the refund,
   * or another refund of the same invoice ran at the same time.
   */
  refund(invoiceId: number): Observable<void> {
    return this.http.post<void>(`${this.baseUrl}/${invoiceId}/refund`, null);
  }
}
