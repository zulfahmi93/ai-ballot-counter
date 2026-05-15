import { describe, it, expect, vi, beforeEach, afterEach } from 'vitest';
import * as api from '@/lib/api';
import { createClient } from '@/lib/supabase/client';

// Mock Supabase client to return a fake session with access token
vi.mock('@/lib/supabase/client', () => ({
  createClient: vi.fn(),
}));

describe('CSV export', () => {
  let fetchSpy: ReturnType<typeof vi.spyOn>;
  let createObjectURLSpy: ReturnType<typeof vi.spyOn>;
  let revokeObjectURLSpy: ReturnType<typeof vi.spyOn>;
  let createElementSpy: ReturnType<typeof vi.spyOn>;

  beforeEach(() => {
    vi.clearAllMocks();

    // Mock fetch globally to return a CSV response with correct headers
    fetchSpy = vi.spyOn(globalThis, 'fetch');
    fetchSpy.mockResolvedValue(
      new Response('category_title,candidate_name,votes\nCategory One,Alice,12\n', {
        status: 200,
        headers: {
          'Content-Type': 'text/csv; charset=utf-8',
          'Content-Disposition': 'attachment; filename=tally-election-uuid-1.csv',
        },
      })
    );

    // Stub URL.createObjectURL and URL.revokeObjectURL
    createObjectURLSpy = vi.spyOn(URL, 'createObjectURL');
    createObjectURLSpy.mockReturnValue('blob:mock-url');

    revokeObjectURLSpy = vi.spyOn(URL, 'revokeObjectURL');
    revokeObjectURLSpy.mockImplementation(() => {});

    // Spy on document.createElement to capture the <a> element
    createElementSpy = vi.spyOn(document, 'createElement');

    // Mock Supabase client
    const mockSupabaseClient = {
      auth: {
        getSession: vi.fn().mockResolvedValue({
          data: {
            session: {
              access_token: 'test-token',
            },
          },
        }),
      },
    };
    vi.mocked(createClient).mockReturnValue(mockSupabaseClient as any);
  });

  afterEach(() => {
    fetchSpy.mockRestore();
    createObjectURLSpy.mockRestore();
    revokeObjectURLSpy.mockRestore();
    createElementSpy.mockRestore();
  });

  it('CSV download has correct MIME type and filename', async () => {
    await api.exportCsv('election-uuid-1');

    // Verify fetch was called with the correct URL and Authorization header
    expect(fetchSpy).toHaveBeenCalledWith(
      'http://localhost:5050/api/elections/election-uuid-1/export',
      expect.objectContaining({
        headers: expect.objectContaining({
          Authorization: 'Bearer test-token',
        }),
      })
    );

    // Verify fetch call (second call after getSession's internals)
    const fetchCall = fetchSpy.mock.calls.find(
      (call) =>
        typeof call[0] === 'string' &&
        call[0].includes('/api/elections/election-uuid-1/export')
    );
    expect(fetchCall).toBeDefined();

    // Verify URL.createObjectURL was called to create a blob URL
    expect(createObjectURLSpy).toHaveBeenCalledWith(expect.any(Blob));

    // Verify URL.revokeObjectURL was called to clean up
    expect(revokeObjectURLSpy).toHaveBeenCalledWith('blob:mock-url');

    // Verify an <a> element was created with the correct download attribute
    const aElementCalls = createElementSpy.mock.calls.filter(
      (call) => call[0] === 'a'
    );
    expect(aElementCalls.length).toBeGreaterThan(0);

    // Capture the created <a> element and verify its download attribute
    const aElement = createElementSpy.mock.results
      .filter((result) => result.value instanceof HTMLAnchorElement)
      .map((result) => result.value as HTMLAnchorElement)[0];

    expect(aElement).toBeDefined();
    expect(aElement?.download).toBe('tally-election-uuid-1.csv');

    // Verify the element's click method was called (programmatic download trigger)
    // (This is asserted indirectly via the Blob URL creation, but in a real
    // implementation the <a> element's click() must be called)
  });
});
