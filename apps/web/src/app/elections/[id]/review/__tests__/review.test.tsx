import { describe, it, expect, vi, beforeEach, afterEach } from 'vitest';
import { render, screen, waitFor, fireEvent } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import { QueryClient, QueryClientProvider } from '@tanstack/react-query';
import ReviewPage from '../page';
import { RosakBadge } from '@/components/review/rosak-badge';
import * as api from '@/lib/api';

// ---------------------------------------------------------------------------
// Module mocks
// ---------------------------------------------------------------------------

// next/navigation — review page reads election id via useParams
vi.mock('next/navigation', () => ({
  useParams: () => ({ id: 'election-uuid-1' }),
  useRouter: () => ({ push: vi.fn(), replace: vi.fn() }),
}));

// @/lib/api — GREEN will add getReviewQueue, patchCell, getBallot
vi.mock('@/lib/api', () => ({
  getReviewQueue: vi.fn(),
  patchCell: vi.fn(),
  getBallot: vi.fn(),
  ApiError: class ApiError extends Error {
    constructor(
      public status: number,
      public problemDetails: unknown,
      message: string,
    ) {
      super(message);
      this.name = 'ApiError';
    }
  },
}));

// ---------------------------------------------------------------------------
// Test fixtures
// ---------------------------------------------------------------------------

const CELL_1 = {
  cell_id: 'cell-uuid-1',
  ballot_id: 'ballot-uuid-1',
  category_id: 'cat-uuid-1',
  category_title: 'Presiden',
  raw_ocr_text: 'Ahmd b. Ali',
  suggested_candidate_id: 'cand-uuid-1',
  confidence: 0.82,
  status: 'NeedsReview',
  updated_at: '2026-05-15T00:00:00Z',
  top_candidates: [
    { candidate_id: 'cand-uuid-1', full_name: 'Ahmad bin Ali', score: 0.82 },
    { candidate_id: 'cand-uuid-2', full_name: 'Bakar bin Omar', score: 0.78 },
    { candidate_id: 'cand-uuid-3', full_name: 'Chong Wei Lin', score: 0.71 },
  ],
};

const CELL_2 = {
  cell_id: 'cell-uuid-2',
  ballot_id: 'ballot-uuid-2',
  category_id: 'cat-uuid-2',
  category_title: 'Naib Presiden',
  raw_ocr_text: 'Siti binti Zain',
  suggested_candidate_id: 'cand-uuid-4',
  confidence: 0.75,
  status: 'NeedsReview',
  updated_at: '2026-05-15T00:00:01Z',
  top_candidates: [
    { candidate_id: 'cand-uuid-4', full_name: 'Siti binti Zain', score: 0.75 },
    { candidate_id: 'cand-uuid-5', full_name: 'Rina binti Hassan', score: 0.68 },
    { candidate_id: 'cand-uuid-6', full_name: 'Noraini binti Ahmad', score: 0.61 },
  ],
};

const BALLOT_IMAGE_RESPONSE = {
  ballot_id: 'ballot-uuid-1',
  election_id: 'election-uuid-1',
  status: 'Done' as const,
  image_url: 'http://example.test/ballots/ballot-uuid-1.jpg',
  created_at: '2026-05-15T00:00:00Z',
  updated_at: '2026-05-15T00:00:00Z',
  cells: [],
};

// ---------------------------------------------------------------------------
// renderWithQuery helper — mirrors upload.test.tsx convention exactly
// ---------------------------------------------------------------------------

function renderWithQuery(component: React.ReactElement) {
  const queryClient = new QueryClient({
    defaultOptions: {
      queries: { retry: false },
      mutations: { retry: false },
    },
  });
  return render(
    <QueryClientProvider client={queryClient}>{component}</QueryClientProvider>,
  );
}

// ---------------------------------------------------------------------------
// Tests
// ---------------------------------------------------------------------------

describe('Review queue page', () => {
  beforeEach(() => {
    vi.clearAllMocks();
    // Default patchCell resolves immediately (no-op success)
    vi.mocked(api.patchCell).mockResolvedValue(undefined);
  });

  afterEach(() => {
    vi.useRealTimers();
  });

  // Test 1 — Layout: ballot image on the left, cell info panel on the right
  it('renders ballot image left + cell info right', async () => {
    vi.mocked(api.getReviewQueue).mockResolvedValue({
      items: [CELL_1, CELL_2],
      next_cursor: null,
      limit: 50,
    });
    vi.mocked(api.getBallot).mockResolvedValue(BALLOT_IMAGE_RESPONSE);

    renderWithQuery(<ReviewPage />);

    // Image panel: <img> element with the ballot image_url
    const img = await screen.findByRole('img');
    expect(img).toHaveAttribute('src', expect.stringContaining('ballot-uuid-1'));

    // Right panel: category title, raw OCR text, and 3 candidate buttons
    expect(screen.getByText('Presiden')).toBeInTheDocument();
    expect(screen.getByText(/Ahmd b\. Ali/)).toBeInTheDocument();
    expect(
      screen.getByRole('button', { name: /Ahmad bin Ali/i }),
    ).toBeInTheDocument();
    expect(
      screen.getByRole('button', { name: /Bakar bin Omar/i }),
    ).toBeInTheDocument();
    expect(
      screen.getByRole('button', { name: /Chong Wei Lin/i }),
    ).toBeInTheDocument();
  });

  // Test 2 — Keyboard: pressing 1/2/3 fires PATCH override + advances focus
  it('keys 1/2/3 select candidate + PATCH + advance', async () => {
    vi.mocked(api.getReviewQueue).mockResolvedValue({
      items: [CELL_1, CELL_2],
      next_cursor: null,
      limit: 50,
    });
    vi.mocked(api.getBallot).mockResolvedValue(BALLOT_IMAGE_RESPONSE);

    renderWithQuery(<ReviewPage />);

    // Wait for queue to load and first cell to be focused
    await screen.findByText('Presiden');

    // Press '2' → should PATCH with top_candidates[1].candidate_id
    await userEvent.keyboard('2');

    await waitFor(() => {
      expect(api.patchCell).toHaveBeenCalledWith('cell-uuid-1', {
        action: 'override',
        candidate_id: 'cand-uuid-2',
      });
    });

    // Focus should advance to cell 2
    await waitFor(() => {
      expect(screen.getByText('Naib Presiden')).toBeInTheDocument();
    });

    vi.clearAllMocks();
    vi.mocked(api.patchCell).mockResolvedValue(undefined);

    // Modifier guard: Cmd+1 must NOT trigger PATCH
    fireEvent.keyDown(window, { key: '1', metaKey: true });
    await new Promise((r) => setTimeout(r, 50));
    expect(api.patchCell).not.toHaveBeenCalled();

    // Plain '1' on the now-focused cell-2 SHOULD PATCH
    await userEvent.keyboard('1');
    await waitFor(() => {
      expect(api.patchCell).toHaveBeenCalledWith('cell-uuid-2', {
        action: 'override',
        candidate_id: 'cand-uuid-4',
      });
    });
  });

  // Test 3 — Key A triggers review_accept (no candidate_id) + advances
  it('key A → PATCH review_accept top-1 + advance', async () => {
    vi.mocked(api.getReviewQueue).mockResolvedValue({
      items: [CELL_1, CELL_2],
      next_cursor: null,
      limit: 50,
    });
    vi.mocked(api.getBallot).mockResolvedValue(BALLOT_IMAGE_RESPONSE);

    renderWithQuery(<ReviewPage />);

    await screen.findByText('Presiden');

    await userEvent.keyboard('a');

    await waitFor(() => {
      expect(api.patchCell).toHaveBeenCalledWith('cell-uuid-1', {
        action: 'review_accept',
      });
    });

    // Focus advances to next cell
    await waitFor(() => {
      expect(screen.getByText('Naib Presiden')).toBeInTheDocument();
    });
  });

  // Test 4 — Key R is disabled: R hotkey card shows disabled state + pressing R
  //           does NOT call patchCell at all
  it('key R is disabled — pressing R does not PATCH', async () => {
    vi.mocked(api.getReviewQueue).mockResolvedValue({
      items: [CELL_1],
      next_cursor: null,
      limit: 50,
    });
    vi.mocked(api.getBallot).mockResolvedValue(BALLOT_IMAGE_RESPONSE);

    renderWithQuery(<ReviewPage />);

    await screen.findByText('Presiden');

    // R hotkey card must be present with disabled indicator
    const rCard = screen.getByTestId('hotkey-r');
    expect(
      rCard.hasAttribute('disabled') ||
        rCard.getAttribute('aria-disabled') === 'true',
    ).toBe(true);

    // Tooltip text must be present (future cycle)
    expect(
      screen.getByText(/rosak available once a reason is assigned/i),
    ).toBeInTheDocument();

    // Pressing R must NOT call patchCell
    await userEvent.keyboard('r');
    await new Promise((r) => setTimeout(r, 50));
    expect(api.patchCell).not.toHaveBeenCalled();
  });

  // Test 5 — Empty queue renders a celebration / Done state + tally link
  it('empty queue → Done state', async () => {
    vi.mocked(api.getReviewQueue).mockResolvedValue({
      items: [],
      next_cursor: null,
      limit: 50,
    });

    renderWithQuery(<ReviewPage />);

    // Celebration / empty-state card with a link to tally
    const tallyLink = await screen.findByRole('link', {
      name: /tally|results|done|review complete/i,
    });
    expect(tallyLink).toHaveAttribute(
      'href',
      expect.stringContaining('/elections/election-uuid-1/tally'),
    );
  });

  // Test 6 — RosakBadge component renders correct colour per reason variant
  it('group_violation badge renders amber for RosakBadge variant', () => {
    const cases: Array<{
      reason: string;
      colorPattern: RegExp;
      label: RegExp;
    }> = [
      {
        reason: 'group_violation',
        colorPattern: /amber/,
        label: /group.violation|group violation/i,
      },
      {
        reason: 'no_match',
        colorPattern: /red/,
        label: /no.match|no match/i,
      },
      {
        reason: 'illegible',
        colorPattern: /slate/,
        label: /illegible/i,
      },
      {
        reason: 'empty_required',
        colorPattern: /orange/,
        label: /empty.required|empty required/i,
      },
      {
        reason: 'multi_name',
        colorPattern: /violet/,
        label: /multi.name|multi name/i,
      },
    ];

    cases.forEach(({ reason, colorPattern, label }) => {
      const { unmount, container } = render(
        <RosakBadge reason={reason as Parameters<typeof RosakBadge>[0]['reason']} />,
      );

      // Badge element must carry the expected colour class
      const badge = container.firstChild as HTMLElement;
      expect(badge.className).toMatch(colorPattern);

      // Badge must render a human-readable label
      expect(badge.textContent?.toLowerCase()).toMatch(label);

      unmount();
    });
  });

  // Test 7 — Keyboard shortcuts are cleaned up on unmount (no stale listeners)
  it('keyboard shortcuts cleanup on unmount', async () => {
    vi.mocked(api.getReviewQueue).mockResolvedValue({
      items: [CELL_1],
      next_cursor: null,
      limit: 50,
    });
    vi.mocked(api.getBallot).mockResolvedValue(BALLOT_IMAGE_RESPONSE);

    const { unmount } = renderWithQuery(<ReviewPage />);

    await screen.findByText('Presiden');

    // Unmount removes the keydown listener
    unmount();

    // Firing a key after unmount must NOT invoke patchCell
    fireEvent.keyDown(window, { key: '1' });
    await new Promise((r) => setTimeout(r, 50));
    expect(api.patchCell).not.toHaveBeenCalled();
  });

  // Test 8 — Optimistic advance rolls back + shows error when PATCH returns 4xx/5xx
  it('optimistic advance rolls back on PATCH 4xx', async () => {
    vi.mocked(api.getReviewQueue).mockResolvedValue({
      items: [CELL_1, CELL_2],
      next_cursor: null,
      limit: 50,
    });
    vi.mocked(api.getBallot).mockResolvedValue(BALLOT_IMAGE_RESPONSE);

    // patchCell will reject with a 422
    const ApiErrorClass = vi.mocked(api.patchCell).getMockImplementation
      ? null
      : null;
    vi.mocked(api.patchCell).mockRejectedValue(
      Object.assign(new Error('Unprocessable Entity'), {
        name: 'ApiError',
        status: 422,
        problemDetails: { title: 'Unprocessable Entity' },
      }),
    );

    renderWithQuery(<ReviewPage />);

    await screen.findByText('Presiden');

    // Press 1 — optimistic advance fires, then PATCH rejects
    await userEvent.keyboard('1');

    // After rejection, the view must roll back to cell-1 (Presiden still visible)
    await waitFor(() => {
      expect(screen.getByText('Presiden')).toBeInTheDocument();
    });

    // An error message must be rendered
    await waitFor(() => {
      expect(
        screen.getByText(/error|failed|unprocessable/i),
      ).toBeInTheDocument();
    });
  });

  // Test 9 — Fetches next page when remaining items drop below threshold (< 10)
  it('prefetch next page when queue drops below threshold', async () => {
    // First page: 12 items + cursor
    const firstPageItems = Array.from({ length: 12 }, (_, i) => ({
      ...CELL_1,
      cell_id: `cell-page1-${i}`,
      ballot_id: `ballot-page1-${i}`,
    }));

    // Second page: 5 items, no further cursor
    const secondPageItems = Array.from({ length: 5 }, (_, i) => ({
      ...CELL_1,
      cell_id: `cell-page2-${i}`,
      ballot_id: `ballot-page2-${i}`,
    }));

    vi.mocked(api.getReviewQueue)
      .mockResolvedValueOnce({
        items: firstPageItems,
        next_cursor: 'cursor-page-2',
        limit: 50,
      })
      .mockResolvedValueOnce({
        items: secondPageItems,
        next_cursor: null,
        limit: 50,
      });

    vi.mocked(api.getBallot).mockResolvedValue(BALLOT_IMAGE_RESPONSE);
    vi.mocked(api.patchCell).mockResolvedValue(undefined);

    renderWithQuery(<ReviewPage />);

    // Wait for first page to load
    await waitFor(() => {
      expect(api.getReviewQueue).toHaveBeenCalledTimes(1);
    });

    // Consume cells until remaining drops below 10 (need to accept ≥ 3 cells:
    // 12 items, threshold < 10 means after accepting 3 items, 9 remain → prefetch)
    for (let i = 0; i < 4; i++) {
      await userEvent.keyboard('1');
      // Small delay to let optimistic state settle between keystrokes
      await new Promise((r) => setTimeout(r, 10));
    }

    // The second page should have been requested with cursor
    await waitFor(() => {
      expect(api.getReviewQueue).toHaveBeenCalledWith(
        'election-uuid-1',
        'cursor-page-2',
        50,
      );
    });
  });

  // Test 11 — ArrowLeft / ArrowRight navigate prev/next without PATCH
  it('ArrowRight advances focus; ArrowLeft retreats focus — no PATCH fired', async () => {
    vi.mocked(api.getReviewQueue).mockResolvedValue({
      items: [CELL_1, CELL_2],
      next_cursor: null,
      limit: 50,
    });
    vi.mocked(api.getBallot).mockResolvedValue(BALLOT_IMAGE_RESPONSE);

    renderWithQuery(<ReviewPage />);

    // Wait for first cell to render
    await screen.findByText('Presiden');

    // ArrowRight — should advance to cell 2 without PATCH
    fireEvent.keyDown(window, { key: 'ArrowRight' });

    await waitFor(() => {
      expect(screen.getByText('Naib Presiden')).toBeInTheDocument();
    });
    expect(api.patchCell).not.toHaveBeenCalled();

    // ArrowLeft — should retreat back to cell 1
    fireEvent.keyDown(window, { key: 'ArrowLeft' });

    await waitFor(() => {
      expect(screen.getByText('Presiden')).toBeInTheDocument();
    });
    expect(api.patchCell).not.toHaveBeenCalled();

    // Hint card must list ← and → keys
    const hintCard = screen.getByText(/keyboard shortcuts/i).closest('div')!;
    expect(hintCard).toHaveTextContent('←');
    expect(hintCard).toHaveTextContent('→');
  });

  // Test 10 — Modifier guard: Cmd+1 must NOT trigger patchCell
  it('Cmd+1 does NOT trigger PATCH override (modifier guard)', async () => {
    vi.mocked(api.getReviewQueue).mockResolvedValue({
      items: [CELL_1],
      next_cursor: null,
      limit: 50,
    });
    vi.mocked(api.getBallot).mockResolvedValue(BALLOT_IMAGE_RESPONSE);

    renderWithQuery(<ReviewPage />);

    await screen.findByText('Presiden');

    // Cmd+1 — modifier key present, must NOT PATCH
    fireEvent.keyDown(window, { key: '1', metaKey: true });
    // Ctrl+1 — also guarded
    fireEvent.keyDown(window, { key: '1', ctrlKey: true });
    // Alt+1 — also guarded
    fireEvent.keyDown(window, { key: '1', altKey: true });

    await new Promise((r) => setTimeout(r, 50));
    expect(api.patchCell).not.toHaveBeenCalled();

    // Bare '1' (no modifier) DOES PATCH — confirms the guard is targeted
    await userEvent.keyboard('1');
    await waitFor(() => {
      expect(api.patchCell).toHaveBeenCalledTimes(1);
      expect(api.patchCell).toHaveBeenCalledWith('cell-uuid-1', {
        action: 'override',
        candidate_id: 'cand-uuid-1',
      });
    });
  });
});
