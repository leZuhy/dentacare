import { BasePagedQuery } from '../../core/models/paging/base-paged-query';
import { PageResult } from '../../core/models/paging/page-result';
import { InvoiceStatus } from '../appointments/appointments-api.model';

/** How the invoice was paid, exactly as the server returns it (enum name of PaymentProvider.cs). */
export type PaymentProvider = 'Simulated' | 'Stripe';

/**
 * Statuses the admin list can filter by: only paid and refunded invoices are listed
 * (the backend returns 400 for "Unpaid").
 */
export type ListInvoiceStatus = Extract<InvoiceStatus, 'Paid' | 'Refunded'>;

// === QUERIES (READ, Admin only) ===

/**
 * Query parameters for GET api/invoices (Admin)
 * Corresponds to: ListInvoiceQuery.cs
 */
export class ListInvoiceRequest extends BasePagedQuery {
  /** null = paid and refunded (the parameter is not sent) */
  status?: ListInvoiceStatus | null;
  /** part of the patient's first name or last name */
  search?: string | null;
}

/**
 * Response item for GET api/invoices (newest invoice first)
 * Corresponds to: ListInvoiceQueryDto.cs
 */
export interface ListInvoiceQueryDto {
  /** id of the INVOICE (used for the refund) */
  id: number;
  appointmentId: number;
  patientFullName: string;
  /** start of the visit, UTC, ends with "Z" */
  visitStartUtc: string;
  /** invoice total in KM */
  totalBam: number;
  /** currency of the payment ("BAM" or "EUR"), not of the invoice */
  paymentCurrencyCode: string;
  /** paid amount in paymentCurrencyCode */
  paymentAmount: number;
  provider: PaymentProvider;
  status: ListInvoiceStatus;
}

export type ListInvoiceResponse = PageResult<ListInvoiceQueryDto>;

// === QUERIES (READ, Patient only: invoices of the patient's own appointments) ===

/**
 * Query parameters for GET api/invoices/my (Patient)
 * Corresponds to: ListMyInvoiceQuery.cs
 */
export class ListMyInvoiceRequest extends BasePagedQuery {
  /** null = all statuses (the parameter is not sent) */
  status?: InvoiceStatus | null;
}

/**
 * Response item for GET api/invoices/my (newest invoice first)
 * Corresponds to: ListMyInvoiceQueryDto.cs
 */
export interface ListMyInvoiceQueryDto {
  invoiceId: number;
  /** used for the link to the appointment details */
  appointmentId: number;
  /** start of the visit, UTC, ends with "Z" */
  visitStartUtc: string;
  dentistFullName: string;
  /** invoice total in KM (after the loyalty discount) */
  totalBam: number;
  /** currency of the invoice ("BAM" or "EUR") */
  currencyCode: string;
  /** totalBam converted to currencyCode (the same as totalBam for BAM) */
  amountInCurrency: number;
  status: InvoiceStatus;
}

export type ListMyInvoiceResponse = PageResult<ListMyInvoiceQueryDto>;
