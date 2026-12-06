import { ListInvoiceStatus } from '../../../api-services/invoices/invoices-api.model';

/**
 * Allowed filter values of the admin invoice list – the same as ListInvoiceQueryValidator
 * on the backend. If a value changes, change it in both places.
 */
export const ADMIN_INVOICES_CONSTRAINTS = {
  /** MarketUserEntity.Constraints.FirstnameMaxLength */
  searchMaxLength: 100,
  statusValues: ['Paid', 'Refunded'] as readonly ListInvoiceStatus[],
} as const;
