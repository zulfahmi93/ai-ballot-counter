import { describe, it, expect, vi, beforeEach } from 'vitest';
import { render, screen } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import { QueryClient, QueryClientProvider } from '@tanstack/react-query';
import TallyPage from '../page';
import * as api from '@/lib/api';

// Mock next/navigation — page reads election id via useParams
vi.mock('next/navigation', () => ({
  useParams: () => ({
    id: 'election-uuid-1',
  }),
}));

// Partial mock of @/lib/api — only mock getTally and exportCsv, keep other exports live
vi.mock('@/lib/api', async () => {
  const actual = await vi.importActual<typeof import('@/lib/api')>('@/lib/api');
  return {
    ...actual,
    getTally: vi.fn(),
    exportCsv: vi.fn(),
  };
});

// Tally fixture: two categories, two candidates each, votes sum to 40.
const TALLY_FIXTURE: api.TallyCategoryItem[] = [
  {
    category_id: 'cat-1',
    category_title: 'Category One',
    required_group: null,
    candidates: [
      { candidate_id: 'cand-1', full_name: 'Alice', votes: 12 },
      { candidate_id: 'cand-2', full_name: 'Bob', votes: 8 },
    ],
  },
  {
    category_id: 'cat-2',
    category_title: 'Category Two',
    required_group: null,
    candidates: [
      { candidate_id: 'cand-3', full_name: 'Charlie', votes: 15 },
      { candidate_id: 'cand-4', full_name: 'Diana', votes: 5 },
    ],
  },
];

// Fixture with required_group values for palette tests.
// cat-A and cat-B share required_group "M" → must share a colour.
// cat-C has required_group null → falls back to category_id colour.
const TALLY_GROUP_FIXTURE: api.TallyCategoryItem[] = [
  {
    category_id: 'cat-A',
    category_title: 'Category A',
    required_group: 'M',
    candidates: [{ candidate_id: 'cand-1', full_name: 'Alice', votes: 10 }],
  },
  {
    category_id: 'cat-B',
    category_title: 'Category B',
    required_group: 'M',
    candidates: [{ candidate_id: 'cand-2', full_name: 'Bob', votes: 5 }],
  },
  {
    category_id: 'cat-C',
    category_title: 'Category C',
    required_group: null,
    candidates: [{ candidate_id: 'cand-3', full_name: 'Charlie', votes: 3 }],
  },
];

// Helper — fresh QueryClient per test, retry disabled so failed queries surface immediately.
function renderWithQuery(component: React.ReactElement) {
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

describe('Tally dashboard page', () => {
  beforeEach(() => {
    vi.clearAllMocks();
  });

  it('BarChart per category with candidate names', async () => {
    const getTally = vi.mocked(api.getTally);
    getTally.mockResolvedValueOnce(TALLY_FIXTURE);

    renderWithQuery(<TallyPage />);

    // Verify category titles render
    expect(await screen.findByText('Category One')).toBeInTheDocument();
    expect(screen.getByText('Category Two')).toBeInTheDocument();

    // Verify candidate names render (Recharts renders text labels via <text> SVG elements)
    expect(screen.getByText('Alice')).toBeInTheDocument();
    expect(screen.getByText('Bob')).toBeInTheDocument();
    expect(screen.getByText('Charlie')).toBeInTheDocument();
    expect(screen.getByText('Diana')).toBeInTheDocument();

    // Verify category wrappers exist per data-testid pattern
    expect(screen.getByTestId('tally-chart-cat-1')).toBeInTheDocument();
    expect(screen.getByTestId('tally-chart-cat-2')).toBeInTheDocument();
  });

  it('CSV export button triggers download', async () => {
    const getTally = vi.mocked(api.getTally);
    const exportCsv = vi.mocked(api.exportCsv);

    getTally.mockResolvedValueOnce(TALLY_FIXTURE);
    // exportCsv is a void async function — resolves when download completes
    exportCsv.mockResolvedValueOnce(undefined);

    renderWithQuery(<TallyPage />);

    // Wait for tally to render
    await screen.findByText('Category One');

    // Click the export button
    const exportButton = screen.getByRole('button', { name: /export.*csv|download|csv/i });
    await userEvent.click(exportButton);

    // Verify api.exportCsv was called with the election id
    expect(exportCsv).toHaveBeenCalledWith('election-uuid-1');
  });

  it('total votes badge correct', async () => {
    const getTally = vi.mocked(api.getTally);
    getTally.mockResolvedValueOnce(TALLY_FIXTURE);

    renderWithQuery(<TallyPage />);

    // Total votes = 12 + 8 + 15 + 5 = 40
    const totalBadge = await screen.findByTestId('tally-total-votes');
    expect(totalBadge).toHaveTextContent('40');
  });

  it('empty tally state when no Accepted cells', async () => {
    const getTally = vi.mocked(api.getTally);
    getTally.mockResolvedValueOnce([]);

    renderWithQuery(<TallyPage />);

    // Verify empty state renders
    const emptyState = await screen.findByTestId('tally-empty-state');
    expect(emptyState).toBeInTheDocument();
    expect(emptyState.textContent).toMatch(/no.*tally|no.*votes|no.*data/i);

    // Chart should NOT render
    expect(screen.queryByTestId('tally-chart-cat-1')).not.toBeInTheDocument();
  });

  it('categories with same required_group share a colour; null falls back to category_id colour', async () => {
    const getTally = vi.mocked(api.getTally);
    getTally.mockResolvedValueOnce(TALLY_GROUP_FIXTURE);

    renderWithQuery(<TallyPage />);

    await screen.findByText('Category A');

    // Retrieve the colour swatch elements for all three charts
    const swatchA = screen.getByTestId('tally-chart-cat-A').querySelector('[data-testid="colour-swatch"]');
    const swatchB = screen.getByTestId('tally-chart-cat-B').querySelector('[data-testid="colour-swatch"]');
    const swatchC = screen.getByTestId('tally-chart-cat-C').querySelector('[data-testid="colour-swatch"]');

    expect(swatchA).not.toBeNull();
    expect(swatchB).not.toBeNull();
    expect(swatchC).not.toBeNull();

    const colourA = (swatchA as HTMLElement).style.backgroundColor;
    const colourB = (swatchB as HTMLElement).style.backgroundColor;
    const colourC = (swatchC as HTMLElement).style.backgroundColor;

    // cat-A and cat-B share required_group "M" → same palette slot
    expect(colourA).toBe(colourB);

    // cat-C has required_group null → colour is derived from category_id, not "M"
    // It may or may not equal colourA depending on hash; we only assert non-empty.
    expect(colourC).toBeTruthy();
  });
});
