/**
 * Sanitize a `next` redirect parameter to prevent open-redirect attacks.
 *
 * Accepts only paths that start with a single '/' and are not
 * protocol-relative (e.g. "//evil.com"). Anything else is replaced
 * with the safe default "/elections".
 */
export function safeNext(raw: string | null | undefined): string {
  if (!raw) return '/elections';
  // Must start with '/' but NOT '//' (protocol-relative)
  if (!raw.startsWith('/') || raw.startsWith('//')) return '/elections';
  return raw;
}
