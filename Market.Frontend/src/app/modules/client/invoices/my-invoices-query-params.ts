import { ParamMap } from '@angular/router';
import { InvoiceStatus } from '../../../api-services/appointments/appointments-api.model';
import { MY_INVOICES_CONSTRAINTS as LIMITS } from './my-invoices-constraints';

/**
 * Reading the "My invoices" filter from the URL (?status=Unpaid).
 *
 * Same idea as public-catalog-query-params.ts: the URL can be edited by anyone, so an unknown
 * value (status=abc) is replaced with the default and never sent to the server (which would
 * return 400). page/pageSize are read with readPaging from that file.
 */

/** Status: one of the allowed values (exact letter case, as the server returns it), otherwise null = all. */
export function readMyInvoiceStatus(params: ParamMap, key = 'status'): InvoiceStatus | null {
  const raw = params.get(key) as InvoiceStatus | null;
  return raw !== null && LIMITS.statusValues.includes(raw) ? raw : null;
}
