import { describe, it, expect } from 'vitest';
import { safeNext } from '../safe-redirect';

describe('safeNext', () => {
  // Safe inputs — should pass through unchanged
  it('returns /elections for null', () => {
    expect(safeNext(null)).toBe('/elections');
  });

  it('returns /elections for undefined', () => {
    expect(safeNext(undefined)).toBe('/elections');
  });

  it('returns /elections for empty string', () => {
    expect(safeNext('')).toBe('/elections');
  });

  it('returns a valid path unchanged', () => {
    expect(safeNext('/elections')).toBe('/elections');
  });

  it('returns a nested path unchanged', () => {
    expect(safeNext('/elections/123/review')).toBe('/elections/123/review');
  });

  // Unsafe inputs — should be replaced with /elections
  it('rejects absolute URL (https://evil.com)', () => {
    expect(safeNext('https://evil.com/phish')).toBe('/elections');
  });

  it('rejects protocol-relative URL (//evil.com)', () => {
    expect(safeNext('//evil.com')).toBe('/elections');
  });

  it('rejects bare domain without slash', () => {
    expect(safeNext('evil.com')).toBe('/elections');
  });

  it('rejects http absolute URL', () => {
    expect(safeNext('http://evil.com')).toBe('/elections');
  });
});
