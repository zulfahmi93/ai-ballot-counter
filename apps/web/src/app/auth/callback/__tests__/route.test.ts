import { describe, it, expect, vi, beforeEach } from 'vitest';
import { GET } from '../route';

const exchangeCodeForSession = vi.fn().mockResolvedValue({ data: { session: { user: { id: 'u1' } } }, error: null });
vi.mock('@/lib/supabase/server', () => ({
  createClient: vi.fn().mockResolvedValue({ auth: { exchangeCodeForSession } }),
}));

describe('GET /auth/callback', () => {
  beforeEach(() => {
    exchangeCodeForSession.mockResolvedValue({ data: { session: { user: { id: 'u1' } } }, error: null });
  });

  it('exchanges code → redirects to next param (defaults /elections)', async () => {
    const req = new Request('https://undi.test/auth/callback?code=abc123&next=/elections');
    const res = await GET(req);
    expect(exchangeCodeForSession).toHaveBeenCalledWith('abc123');
    expect(res.status).toBe(307);
    expect(res.headers.get('location')).toContain('/elections');
  });

  // Open-redirect protection tests (BLOCKER #1 / NIT #1)

  it('rejects ?next=https://evil.com → redirects to /elections, not evil.com', async () => {
    const req = new Request('https://undi.test/auth/callback?code=abc123&next=https%3A%2F%2Fevil.com%2Fphish');
    const res = await GET(req);
    expect(res.status).toBe(307);
    const location = res.headers.get('location') ?? '';
    expect(location).not.toContain('evil.com');
    expect(location).toContain('/elections');
  });

  it('rejects ?next=//evil.com → redirects to /elections, not evil.com', async () => {
    const req = new Request('https://undi.test/auth/callback?code=abc123&next=%2F%2Fevil.com');
    const res = await GET(req);
    expect(res.status).toBe(307);
    const location = res.headers.get('location') ?? '';
    expect(location).not.toContain('evil.com');
    expect(location).toContain('/elections');
  });

  it('exchangeCodeForSession error → redirects to /login?error=auth_failed', async () => {
    exchangeCodeForSession.mockResolvedValue({ data: {}, error: { message: 'expired' } });
    const req = new Request('https://undi.test/auth/callback?code=abc123&next=/elections');
    const res = await GET(req);
    expect(res.status).toBe(307);
    const location = res.headers.get('location') ?? '';
    expect(location).toContain('/login');
    expect(location).toContain('error=auth_failed');
  });
});
