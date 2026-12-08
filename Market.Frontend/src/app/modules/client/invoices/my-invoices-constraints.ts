import { InvoiceStatus } from '../../../api-services/appointments/appointments-api.model';

/**
 * Allowed filter values of "My invoices" – the same as the InvoiceStatus enum that
 * ListMyInvoiceQueryValidator checks on the backend. If a value changes, change it in both places.
 */
export const MY_INVOICES_CONSTRAINTS = {
  statusValues: ['Unpaid', 'Paid', 'Refunded'] as readonly InvoiceStatus[],
} as const;
