import { ParamMap } from '@angular/router';
import { ListInvoiceStatus } from '../../../api-services/invoices/invoices-api.model';
import { ADMIN_INVOICES_CONSTRAINTS as LIMITS } from './admin-invoices-constraints';

/**
 * Reading the admin invoice filters from the URL (?status=Refunded&search=amra).
 *
 * Same idea as public-catalog-query-params.ts: the URL can be edited by anyone, so an unknown
 * value is replaced with the default and never sent to the server (which would return 400).
 * page/pageSize are read with readPaging from that file.
 */

/** Status: "Paid" or "Refunded" (exact letter case, as the server returns it), otherwise null = all. */
export function readInvoiceStatus(params: ParamMap, key = 'status'): ListInvoiceStatus | null {
  const raw = params.get(key) as ListInvoiceStatus | null;
  return raw !== null && LIMITS.statusValues.includes(raw) ? raw : null;
}

/** Search text: trimmed, at most searchMaxLength characters, otherwise null. */
export function readInvoiceSearch(params: ParamMap, key = 'search'): string | null {
  const value = params.get(key)?.trim() ?? '';
  if (value === '' || value.length > LIMITS.searchMaxLength) return null;
  return value;
}
