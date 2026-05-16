import { describe, test, expect, beforeEach, vi } from 'vitest';
import { render, screen } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import { QueryClient, QueryClientProvider } from '@tanstack/react-query';
import { CandidateTable } from '../candidate-table';

// Mock @/lib/api
vi.mock('@/lib/api', () => ({
  listCandidates: vi.fn(),
  createCandidate: vi.fn(),
  deleteCandidate: vi.fn(),
  ApiError: class ApiError extends Error {
    constructor(public status: number, public problemDetails: unknown, msg: string) {
      super(msg);
    }
  },
}));

// Mock next/navigation
const pushMock = vi.fn();
vi.mock('next/navigation', () => ({
  useRouter: () => ({
    push: pushMock,
    replace: vi.fn(),
    refresh: vi.fn(),
    back: vi.fn(),
    forward: vi.fn(),
    prefetch: vi.fn(),
  }),
}));

// Mock @/lib/supabase/client
vi.mock('@/lib/supabase/client', () => ({
  createClient: () => ({
    auth: {
      getSession: vi.fn().mockResolvedValue({
        data: {
          session: {
            access_token: 'fake-jwt-token',
          },
        },
      }),
    },
  }),
}));

// Global fetch mock
const fetchMock = vi.spyOn(globalThis, 'fetch');

// Helper to render with QueryClientProvider
function renderWithClient(component: React.ReactElement) {
  const queryClient = new QueryClient({
    defaultOptions: {
      queries: { retry: false },
      mutations: { retry: false },
    },
  });
  return render(
    <QueryClientProvider client={queryClient}>
      {component}
    </QueryClientProvider>
  );
}

describe('CandidateTable', () => {
  const electionId = '00000000-0000-0000-0000-000000000002';

  beforeEach(() => {
    vi.clearAllMocks();
    fetchMock.mockClear();
  });

  test('CandidateTable shows full_name + group tags + aliases', async () => {
    const candidates = [
      {
        candidate_id: 'cand-1',
        full_name: 'Alice Johnson',
        groups: ['M', 'Engineer'],
        aliases: ['A.J.', 'Alice J'],
      },
      {
        candidate_id: 'cand-2',
        full_name: 'Bob Smith',
        groups: ['F'],
        aliases: [],
      },
    ];

    // Stub listCandidates to return candidates
    const apiModule = await import('@/lib/api');
    vi.mocked(apiModule.listCandidates).mockResolvedValue(candidates);

    renderWithClient(<CandidateTable electionId={electionId} />);

    // Assert full names render
    expect(await screen.findByText('Alice Johnson')).toBeInTheDocument();
    expect(screen.getByText('Bob Smith')).toBeInTheDocument();

    // Assert all group tags render for Alice
    expect(screen.getByText('M')).toBeInTheDocument();
    expect(screen.getByText('Engineer')).toBeInTheDocument();

    // Assert all aliases render for Alice
    expect(screen.getByText('A.J.')).toBeInTheDocument();
    expect(screen.getByText('Alice J')).toBeInTheDocument();

    // Assert Bob's single group tag renders
    expect(screen.getByText('F')).toBeInTheDocument();
  });

  test('alias chips visually distinct from group chips', async () => {
    const candidates = [
      {
        candidate_id: 'cand-1',
        full_name: 'Charlie Davis',
        groups: ['M'],
        aliases: ['CD', 'C.D.'],
      },
    ];

    const apiModule = await import('@/lib/api');
    vi.mocked(apiModule.listCandidates).mockResolvedValue(candidates);

    renderWithClient(<CandidateTable electionId={electionId} />);

    // Wait for the table to load
    await screen.findByText('Charlie Davis');

    // Get the group chip and alias chips
    const groupChips = screen.getAllByTestId('group-chip');
    const aliasChips = screen.getAllByTestId('alias-chip');

    // Assert that group and alias chips exist and have different class names
    expect(groupChips.length).toBeGreaterThan(0);
    expect(aliasChips.length).toBeGreaterThan(0);

    const groupChip = groupChips[0];
    const aliasChip = aliasChips[0];

    // The component DELIBERATELY applies different className strings to the two chip types
    expect(groupChip.className).not.toBe(aliasChip.className);
  });

  test('DeleteCandidate removes optimistically', async () => {
    const candidates = [
      {
        candidate_id: 'cand-1',
        full_name: 'Eve Martinez',
        groups: [],
        aliases: [],
      },
    ];

    const apiModule = await import('@/lib/api');
    vi.mocked(apiModule.listCandidates).mockResolvedValue(candidates);

    // Mock deleteCandidate to return a never-resolving Promise
    // This allows us to observe the optimistic state before the mutation resolves
    let resolveDelete: (() => void) | null = null;
    const deletePromise = new Promise<void>((resolve) => {
      resolveDelete = resolve;
    });
    vi.mocked(apiModule.deleteCandidate).mockReturnValue(deletePromise);

    renderWithClient(<CandidateTable electionId={electionId} />);

    // Wait for the candidate to render
    await screen.findByText('Eve Martinez');

    // Find the delete button (assume it's in the candidate's row)
    const deleteButton = screen.getByRole('button', { name: /delete/i });

    // Click the delete button; may trigger a confirmation dialog
    await userEvent.click(deleteButton);

    // If a confirmation dialog exists, confirm it
    const confirmButton = screen.queryByRole('button', { name: /confirm|yes|delete|ok/i });
    if (confirmButton && confirmButton !== deleteButton) {
      await userEvent.click(confirmButton);
    }

    // The row should disappear from the DOM optimistically (before the Promise resolves)
    // Poll to ensure the row is gone even though the mutation is still pending
    let rowRemoved = false;
    let attempts = 0;
    while (attempts < 10) {
      try {
        screen.getByText('Eve Martinez');
        // Row still exists, wait a bit
        attempts++;
        await new Promise((resolve) => setTimeout(resolve, 50));
      } catch {
        // Row is gone
        rowRemoved = true;
        break;
      }
    }

    expect(rowRemoved).toBe(true);

    // Resolve the Promise; the row should remain gone
    if (resolveDelete) {
      resolveDelete();
    }

    // Assert row is still absent
    expect(() => screen.getByText('Eve Martinez')).toThrow();
  });

  test('DeleteCandidate failure renders role=alert banner with API title', async () => {
    const candidates = [
      {
        candidate_id: 'cand-1',
        full_name: 'Frank Miller',
        groups: [],
        aliases: [],
      },
    ];

    const apiModule = await import('@/lib/api');
    vi.mocked(apiModule.listCandidates).mockResolvedValue(candidates);

    const ApiError = apiModule.ApiError;
    vi.mocked(apiModule.deleteCandidate).mockRejectedValue(
      new ApiError(
        409,
        { title: 'Candidate is referenced by ballots' },
        'Candidate is referenced by ballots',
      ),
    );

    renderWithClient(<CandidateTable electionId={electionId} />);

    await screen.findByText('Frank Miller');

    await userEvent.click(screen.getByRole('button', { name: /delete/i }));
    const confirmButton = screen.queryByRole('button', { name: /confirm/i });
    if (confirmButton) {
      await userEvent.click(confirmButton);
    }

    // Banner with role=alert must surface the failure to the user.
    const alert = await screen.findByRole('alert');
    expect(alert.textContent).toMatch(/Candidate is referenced by ballots/i);

    // Row reappears on rollback (existing behaviour).
    expect(screen.getByText('Frank Miller')).toBeInTheDocument();
  });
});
