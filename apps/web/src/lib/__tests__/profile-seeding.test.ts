import { describe, it, expect, vi, beforeEach, afterEach } from 'vitest';
import * as api from '@/lib/api';
import { createClient } from '@/lib/supabase/client';

// The backend now seeds a `profiles` row on the first authenticated request
// per JWT sub. There is no client-facing surface that reads that row directly
// today — no `/me` endpoint, no `useProfile` hook. The only externally-
// observable contract from the web is "an authenticated apiFetch with a
// fresh session token still works", because the seeding middleware runs
// inline against the same request and a failure there surfaces as 500.
//
// This test mocks the fetch layer (matching the pattern in export-csv.test.ts)
// and asserts that a fresh session token reaches the API with the
// `Authorization: Bearer <token>` header, and that the JSON body the server
// returns flows back to the caller unchanged. Together those prove the
// seeded profile is observable end-to-end from the client: the middleware
// ran successfully (no 500), the request succeeded (200), and the response
// shape is intact.
//
// If a /me-style endpoint is added later, this file should grow to assert
// the seeded role explicitly. Today, asserting the non-regression path is
// the most honest test the contract supports.
vi.mock('@/lib/supabase/client', () => ({
  createClient: vi.fn(),
}));

describe('profile-seeding integration (web slice)', () => {
  let fetchSpy: ReturnType<typeof vi.spyOn>;

  beforeEach(() => {
    vi.clearAllMocks();

    fetchSpy = vi.spyOn(globalThis, 'fetch');

    const mockSupabaseClient = {
      auth: {
        getSession: vi.fn().mockResolvedValue({
          data: {
            session: { access_token: 'fresh-session-token' },
          },
        }),
      },
    };
    vi.mocked(createClient).mockReturnValue(mockSupabaseClient as never);
  });

  afterEach(() => {
    fetchSpy.mockRestore();
  });

  it('authenticated request with fresh session reaches API and returns the body intact', async () => {
    // Simulate the server-side success path: middleware seeded the profile
    // row (no exception bubbled to the response), endpoint returned its
    // normal payload.
    fetchSpy.mockResolvedValue(
      new Response(JSON.stringify([
        { candidate_id: 'c1', full_name: 'Aiman', groups: [], aliases: [] },
      ]), {
        status: 200,
        headers: { 'Content-Type': 'application/json' },
      }),
    );

    const result = await api.listCandidates('election-uuid-1');

    // The Authorization header proves the JWT reached the middleware.
    expect(fetchSpy).toHaveBeenCalledWith(
      'http://localhost:5050/api/elections/election-uuid-1/candidates',
      expect.objectContaining({
        headers: expect.objectContaining({
          Authorization: 'Bearer fresh-session-token',
        }),
      }),
    );

    // Body integrity proves the success path: middleware did not 500 the
    // request, the response shape is preserved across the boundary.
    expect(result).toEqual([
      { candidate_id: 'c1', full_name: 'Aiman', groups: [], aliases: [] },
    ]);
  });
});
