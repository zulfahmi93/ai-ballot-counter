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

  // 204 No Content — currently used by deleteCandidate (DELETE /api/candidates/{id}).
  // response.json() would throw "Unexpected end of JSON input" on an empty body.
  if (response.status === 204) return undefined as unknown as T;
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

// ---------------------------------------------------------------------------
// Ballot upload types + functions (Cycle 4.4)
// ---------------------------------------------------------------------------

export interface UploadBallotResponse {
  ballot_id: string;
}

export interface BallotStatusResponse {
  ballot_id: string;
  election_id: string;
  status: 'Queued' | 'Processing' | 'Done' | 'Error';
  image_url: string;
  created_at: string;
  updated_at: string;
  cells: Array<{
    id: string;
    ballot_id: string;
    category_id: string;
    raw_ocr_text: string | null;
    suggested_candidate_id: string | null;
    confidence: number | null;
    status: string;
    rosak_reason: string | null;
    override_candidate_id: string | null;
  }>;
}

/**
 * POST /api/elections/{electionId}/ballots — multipart upload.
 * Cannot use apiFetch: that helper sets Content-Type: application/json for any
 * request with a body, which breaks multipart boundary negotiation. This
 * function inlines the same Supabase access-token retrieval and uses raw fetch
 * so the browser sets the correct multipart/form-data boundary automatically.
 *
 * Pass `signal` to abort the in-flight request on unmount (see useBallotUpload).
 */
export async function uploadBallot(
  electionId: string,
  file: File,
  signal?: AbortSignal,
): Promise<UploadBallotResponse> {
  const supabase = createClient();
  const {
    data: { session },
  } = await supabase.auth.getSession();

  const form = new FormData();
  // Server contract: field name must be 'image'.
  form.append('image', file);

  const headers: Record<string, string> = session?.access_token
    ? { Authorization: `Bearer ${session.access_token}` }
    : {};

  const response = await fetch(
    `${API_BASE}/api/elections/${electionId}/ballots`,
    { method: 'POST', body: form, headers, signal },
  );

  if (!response.ok) {
    const problemDetails = await response.json().catch(() => null);
    throw new ApiError(
      response.status,
      problemDetails,
      (problemDetails as { title?: string } | null)?.title ??
        `API error ${response.status}`,
    );
  }

  return response.json() as Promise<UploadBallotResponse>;
}

/** GET /api/ballots/{ballotId} — poll for status. */
export async function getBallotStatus(
  ballotId: string,
): Promise<BallotStatusResponse> {
  return apiFetch<BallotStatusResponse>(`/api/ballots/${ballotId}`);
}

// ---------------------------------------------------------------------------
// Import / smart-onboarding types + functions (Cycle 6.4)
// ---------------------------------------------------------------------------

const IMPORT_BASE = process.env.NEXT_PUBLIC_IMPORT_URL ?? 'http://localhost:8001';

export interface CategoryImportResult {
  categories: { title: string; required_group: string | null }[];
  partial?: boolean;
  errors: string[];
}

export interface BulkCategoryItem {
  title: string;
  required_group: string | null;
  display_order: number;
  required: boolean;
}

export interface BulkCreateCategoriesResponse {
  category_ids: string[];
}

export interface BulkErrorItem {
  index: number;
  field: string;
  message: string;
}

export interface BulkValidationProblemDetails {
  title?: string;
  status?: number;
  errors: BulkErrorItem[];
}

/**
 * Multipart wrapper for the Python import service. Attaches the Supabase JWT
 * as `Authorization: Bearer <token>`. Does NOT set Content-Type — the browser
 * sets the multipart/form-data boundary automatically when the body is FormData.
 */
async function importFetch<T>(path: string, body: FormData): Promise<T> {
  const supabase = createClient();
  const {
    data: { session },
  } = await supabase.auth.getSession();

  const headers: Record<string, string> = session?.access_token
    ? { Authorization: `Bearer ${session.access_token}` }
    : {};

  const response = await fetch(`${IMPORT_BASE}${path}`, {
    method: 'POST',
    body,
    headers,
  });

  if (!response.ok) {
    const problemDetails = await response.json().catch(() => null);
    throw new ApiError(
      response.status,
      problemDetails,
      (problemDetails as { title?: string } | null)?.title ??
        `Import API error ${response.status}`,
    );
  }

  return response.json() as Promise<T>;
}

/** POST /import/image-template — extract categories from a JPEG/PNG ballot image. */
export async function extractCategoriesFromImage(
  file: File,
): Promise<CategoryImportResult> {
  const form = new FormData();
  form.append('file', file);
  return importFetch<CategoryImportResult>('/import/image-template', form);
}

/** POST /import/template — extract categories from a DOCX/PDF template file. */
export async function extractCategoriesFromTemplate(
  file: File,
): Promise<CategoryImportResult> {
  const form = new FormData();
  form.append('file', file);
  return importFetch<CategoryImportResult>('/import/template', form);
}

/**
 * POST /api/elections/{electionId}/categories/bulk
 * All-or-nothing batch create. Returns 201 + category_ids on success.
 * Throws ApiError (status 422) with BulkValidationProblemDetails on failure.
 */
export async function bulkCreateCategories(
  electionId: string,
  categories: BulkCategoryItem[],
): Promise<BulkCreateCategoriesResponse> {
  return apiFetch<BulkCreateCategoriesResponse>(
    `/api/elections/${electionId}/categories/bulk`,
    {
      method: 'POST',
      body: JSON.stringify({ categories }),
    },
  );
}

// ---------------------------------------------------------------------------
// Candidate types + functions (Cycle 4.3)
// ---------------------------------------------------------------------------

/**
 * Single-candidate row shape. Returned by GET list endpoint and POST create
 * (3.10 architect-locked snake_case wire format; 4.3 backend extension).
 */
export interface CandidateResponse {
  candidate_id: string;
  full_name: string;
  groups: string[];
  aliases: string[];
}

/** GET /api/elections/{id}/candidates → CandidateResponse[] (sorted by full_name). */
export async function listCandidates(electionId: string): Promise<CandidateResponse[]> {
  return apiFetch<CandidateResponse[]>(`/api/elections/${electionId}/candidates`);
}

/** POST /api/elections/{id}/candidates → CandidateResponse (full row, for cache seeding). */
export async function createCandidate(
  electionId: string,
  input: { fullName: string; groups: string[]; aliases: string[] },
): Promise<CandidateResponse> {
  return apiFetch<CandidateResponse>(`/api/elections/${electionId}/candidates`, {
    method: 'POST',
    body: JSON.stringify({
      full_name: input.fullName,
      groups: input.groups,
      aliases: input.aliases,
    }),
  });
}

/** DELETE /api/candidates/{id} → 204. */
export async function deleteCandidate(candidateId: string): Promise<void> {
  await apiFetch<void>(`/api/candidates/${candidateId}`, { method: 'DELETE' });
}

// ---------------------------------------------------------------------------
// Tally types + functions (Cycle 4.6)
// ---------------------------------------------------------------------------

export interface TallyCategoryItem {
  category_id: string;
  category_title: string;
  required_group: string | null;
  candidates: { candidate_id: string; full_name: string; votes: number }[];
}

/** GET /api/elections/{electionId}/tally → TallyCategoryItem[] */
export async function getTally(electionId: string): Promise<TallyCategoryItem[]> {
  return apiFetch<TallyCategoryItem[]>(`/api/elections/${electionId}/tally`);
}

/**
 * GET /api/elections/{electionId}/export — downloads the CSV tally.
 *
 * Cannot use apiFetch: the helper calls response.json(), which consumes and
 * discards the CSV body. The blob-URL anchor-download flow requires the raw
 * Response object, so we inline the same Supabase access-token retrieval and
 * call response.blob() directly — matching the pattern used by uploadBallot.
 */
export async function exportCsv(electionId: string): Promise<void> {
  const supabase = createClient();
  const {
    data: { session },
  } = await supabase.auth.getSession();

  const headers: Record<string, string> = session?.access_token
    ? { Authorization: `Bearer ${session.access_token}` }
    : {};

  const response = await fetch(
    `${API_BASE}/api/elections/${electionId}/export`,
    { headers },
  );

  if (!response.ok) {
    const problemDetails = await response.json().catch(() => null);
    throw new ApiError(
      response.status,
      problemDetails,
      (problemDetails as { title?: string } | null)?.title ??
        `API error ${response.status}`,
    );
  }

  const blob = await response.blob();
  const url = URL.createObjectURL(blob);
  const a = document.createElement('a');
  a.href = url;
  a.download = `tally-${electionId}.csv`;
  document.body.appendChild(a);
  a.click();
  document.body.removeChild(a);
  URL.revokeObjectURL(url);
}

// ---------------------------------------------------------------------------
// Review queue types + functions (Cycle 4.5)
// ---------------------------------------------------------------------------

/** One suggestion shown to the reviewer. Snake-case per 3.10 wire format. */
export interface ReviewCandidateSuggestion {
  candidate_id: string;
  full_name: string;
  score: number;
}

/** One NeedsReview cell row from GET /api/elections/{id}/review. */
export interface ReviewCellItem {
  cell_id: string;
  ballot_id: string;
  category_id: string;
  category_title: string;
  raw_ocr_text: string | null;
  suggested_candidate_id: string | null;
  confidence: number | null;
  status: string;
  updated_at: string;
  top_candidates: ReviewCandidateSuggestion[];
}

/** Paginated response from GET /api/elections/{id}/review. */
export interface ReviewQueueResponse {
  items: ReviewCellItem[];
  next_cursor: string | null;
  limit: number;
}

/** Action values accepted by PATCH /api/cells/{id}. */
export type PatchCellAction = 'review_accept' | 'override' | 'accept';

/**
 * GET /api/elections/{electionId}/review — paginated NeedsReview cells.
 * Pass cursor for subsequent pages; limit defaults to 50.
 */
export async function getReviewQueue(
  electionId: string,
  cursor?: string | null,
  limit = 50,
): Promise<ReviewQueueResponse> {
  const params = new URLSearchParams({ limit: String(limit) });
  if (cursor) params.set('cursor', cursor);
  return apiFetch<ReviewQueueResponse>(
    `/api/elections/${electionId}/review?${params}`,
  );
}

/**
 * PATCH /api/cells/{cellId} — accept or override a cell.
 * Returns void (204 No Content).
 */
export async function patchCell(
  cellId: string,
  body: { action: PatchCellAction; candidate_id?: string },
): Promise<void> {
  const wire: Record<string, unknown> = { action: body.action };
  if (body.candidate_id !== undefined) wire.candidate_id = body.candidate_id;
  await apiFetch<void>(`/api/cells/${cellId}`, {
    method: 'PATCH',
    body: JSON.stringify(wire),
  });
}

/**
 * GET /api/ballots/{ballotId} — alias of getBallotStatus.
 * Surfaced as `getBallot` so the review queue hook can import it
 * by a domain-aligned name while re-using the 4.4 implementation.
 */
export const getBallot = getBallotStatus;
