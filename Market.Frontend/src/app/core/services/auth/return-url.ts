/**
 * returnUrl: the page the user goes back to after login (/auth/login?returnUrl=/client/profile).
 *
 * returnUrl comes from the address, and anyone can write an address (a link in an email, a message...).
 * So after login we go ONLY to a path inside the app; otherwise a user could be
 * "returned" to a foreign site that looks like ours (open redirect).
 *
 * Allowed:     "/client/profile", "/admin/exchange-rates?currencyId=3"
 * Rejected:    "https://evil.com", "//evil.com", "/\evil.com", "javascript:...", "/auth/..."
 */
export function isSafeReturnUrl(url: string | null | undefined): url is string {
  if (!url) {
    return false;
  }
  return (
    url.startsWith('/') &&
    !url.startsWith('//') &&
    // browser "\" tretira kao "/" → "/\evil.com" je isto što i "//evil.com"
    !url.includes('\\') &&
    // povratak na login/logout nema smisla (i mogao bi napraviti petlju)
    !url.startsWith('/auth')
  );
}
