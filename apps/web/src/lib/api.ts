import { createClient } from '@/lib/supabase/client';

const API_BASE = process.env.NEXT_PUBLIC_API_URL ?? 'http://localhost:5050';

// Snake-case shape as received on the wire from POST /api/elections (3.10 DTO).
export interface ElectionResponse {
  election_id: string;
  name: string;
  status: string;
  group_policy: string;
  stats: {
    total_ballots: number;
    queued_ballots: number;
    processing_ballots: number;
    done_ballots: number;
    error_ballots: number;
    total_cells: number;
    accepted_cells: number;
    needs_review_cells: number;
    rosak_cells: number;
  };
}

/**
 * RFC 9457 ValidationProblemDetails shape returned by .NET
 * `Results.ValidationProblem(new Dictionary<string, string[]> { ... })`.
 * The `errors` field is a field-name → messages dictionary.
 */
export interface ValidationProblemDetails {
  title?: string;
  status?: number;
  errors?: Record<string, string[]>;
}

export class ApiError extends Error {
  constructor(
    public readonly status: number,
    public readonly problemDetails: unknown,
    message: string,
  ) {
    super(message);
    this.name = 'ApiError';
  }
}

/**
 * Base fetcher. Attaches `Authorization: Bearer <access_token>` from the
 * Supabase browser session; throws `ApiError` on non-2xx responses.
 */
export async function apiFetch<T>(path: string, init?: RequestInit): Promise<T> {
  const supabase = createClient();
  const {
    data: { session },
  } = await supabase.auth.getSession();

  const headers: Record<string, string> = {
    ...(init?.body ? { 'Content-Type': 'application/json' } : {}),
    ...(session?.access_token
      ? { Authorization: `Bearer ${session.access_token}` }
      : {}),
  };

  const response = await fetch(`${API_BASE}${path}`, {
    ...init,
    headers,
  });

  if (!response.ok) {
    const problemDetails = await response.json().catch(() => null);
    throw new ApiError(
      response.status,
      problemDetails,
      (problemDetails as { title?: string } | null)?.title ??
        `API error ${response.status}`,
    );
  }

  return response.json() as Promise<T>;
}

/**
 * POST /api/elections
 * Body is sent snake_case per the system-wide wire format (3.10 spec §2).
 */
export async function createElection(input: {
  templateId: string;
  name: string;
  groupPolicy: 'strict' | 'permissive';
}): Promise<ElectionResponse> {
  return apiFetch<ElectionResponse>('/api/elections', {
    method: 'POST',
    body: JSON.stringify({
      template_id: input.templateId,
      name: input.name,
      group_policy: input.groupPolicy,
    }),
  });
}
