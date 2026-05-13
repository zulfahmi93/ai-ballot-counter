import { describe, it, expect, vi, beforeEach } from 'vitest';
import { NextRequest } from 'next/server';
import { updateSession } from '../middleware';

vi.mock('@supabase/ssr', () => ({
  createServerClient: vi.fn(),
}));

describe('updateSession middleware', () => {
  beforeEach(() => vi.clearAllMocks());

  it('unauthenticated request → 307 redirect to /login with next param', async () => {
    const { createServerClient } = await import('@supabase/ssr');
    (createServerClient as any).mockReturnValue({
      auth: { getUser: vi.fn().mockResolvedValue({ data: { user: null }, error: null }) },
    });
    const req = new NextRequest('https://undi.test/elections');
    const res = await updateSession(req);
    expect(res.status).toBe(307);
    const location = res.headers.get('location');
    expect(location).toContain('/login');
    expect(location).toContain('next=%2Felections');
  });

  it('authenticated request → passes through (no redirect)', async () => {
    const { createServerClient } = await import('@supabase/ssr');
    (createServerClient as any).mockReturnValue({
      auth: { getUser: vi.fn().mockResolvedValue({ data: { user: { id: 'u1' } }, error: null }) },
    });
    const req = new NextRequest('https://undi.test/elections');
    const res = await updateSession(req);
    // NextResponse.next() yields 200 with no location
    expect(res.status).toBe(200);
    expect(res.headers.get('location')).toBeNull();
  });

  it('request to /login is exempted (no redirect even if unauthenticated)', async () => {
    // Defense-in-depth guard per architect verdict §5
    const { createServerClient } = await import('@supabase/ssr');
    (createServerClient as any).mockReturnValue({
      auth: { getUser: vi.fn().mockResolvedValue({ data: { user: null }, error: null }) },
    });
    const req = new NextRequest('https://undi.test/login');
    const res = await updateSession(req);
    expect(res.status).toBe(200);
    expect(res.headers.get('location')).toBeNull();
  });
});
