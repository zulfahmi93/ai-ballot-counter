import { describe, it, expect, vi } from 'vitest';
import { render, screen } from '@testing-library/react';
import { QueryClient, QueryClientProvider } from '@tanstack/react-query';
import { Suspense } from 'react';

// Mock next/navigation — useSearchParams returns a URLSearchParams-like object
const searchParamsGet = vi.fn();
vi.mock('next/navigation', () => ({
  useRouter: () => ({
    push: vi.fn(),
    replace: vi.fn(),
    refresh: vi.fn(),
    back: vi.fn(),
    forward: vi.fn(),
    prefetch: vi.fn(),
  }),
  useSearchParams: () => ({
    get: searchParamsGet,
  }),
}));

// Mock supabase client used inside ElectionForm → api.ts
vi.mock('@/lib/supabase/client', () => ({
  createClient: () => ({
    auth: {
      getSession: vi.fn().mockResolvedValue({
        data: { session: { access_token: 'fake-jwt' } },
      }),
    },
  }),
}));

import NewElectionPage from '../page';

function renderPage() {
  const queryClient = new QueryClient({
    defaultOptions: {
      queries: { retry: false },
      mutations: { retry: false },
    },
  });
  return render(
    <QueryClientProvider client={queryClient}>
      {/* Page wraps its content in Suspense internally; adding one here
          handles any nested suspense from React 18 concurrent features. */}
      <Suspense fallback={<p>outer-loading</p>}>
        <NewElectionPage />
      </Suspense>
    </QueryClientProvider>,
  );
}

describe('NewElectionPage', () => {
  it('renders "No template selected" when no template_id is provided', async () => {
    searchParamsGet.mockReturnValue(null);
    renderPage();

    // The no-template message should be visible
    expect(await screen.findByText(/no template selected/i)).toBeInTheDocument();
  });

  it('renders ElectionForm when template_id is present', async () => {
    searchParamsGet.mockReturnValue('00000000-0000-0000-0000-000000000099');
    renderPage();

    // The form's name input should be visible once Suspense resolves
    expect(await screen.findByLabelText(/name/i)).toBeInTheDocument();
  });
});
