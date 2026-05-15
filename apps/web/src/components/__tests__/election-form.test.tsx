import { describe, it, expect, vi, beforeEach } from 'vitest';
import { render, screen } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import { QueryClient, QueryClientProvider } from '@tanstack/react-query';
import { ElectionForm } from '../election-form';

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

describe('ElectionForm', () => {
  const templateId = '00000000-0000-0000-0000-000000000001';

  beforeEach(() => {
    vi.clearAllMocks();
    pushMock.mockClear();
    fetchMock.mockClear();
  });

  it('renders name input + group-policy toggle (strict/permissive)', async () => {
    renderWithClient(<ElectionForm templateId={templateId} />);

    // Assert name input renders
    expect(screen.getByLabelText(/name/i)).toBeInTheDocument();

    // Assert both strict and permissive radio buttons render
    expect(screen.getByRole('radio', { name: /strict/i })).toBeInTheDocument();
    expect(screen.getByRole('radio', { name: /permissive/i })).toBeInTheDocument();
  });

  it('group_policy default is strict', async () => {
    renderWithClient(<ElectionForm templateId={templateId} />);

    const strictRadio = screen.getByRole('radio', { name: /strict/i }) as HTMLInputElement;
    expect(strictRadio.checked).toBe(true);
  });

  it('invalid form shows zod errors', async () => {
    renderWithClient(<ElectionForm templateId={templateId} />);

    const submitButton = screen.getByRole('button', { name: /create/i });
    await userEvent.click(submitButton);

    // Assert error message renders
    const alert = await screen.findByRole('alert');
    expect(alert).toBeInTheDocument();
    expect(alert.textContent).toMatch(/name/i);

    // Assert fetch was not called
    expect(fetchMock).not.toHaveBeenCalled();
  });

  it('submit calls POST /api/elections with auth header + snake_case body', async () => {
    const responseData = {
      election_id: 'abc-uuid-123',
      name: 'Test Election',
      status: 'Draft',
      group_policy: 'strict',
      stats: {
        total_ballots: 0,
        queued_ballots: 0,
        processing_ballots: 0,
        done_ballots: 0,
        error_ballots: 0,
        total_cells: 0,
        accepted_cells: 0,
        needs_review_cells: 0,
        rosak_cells: 0,
      },
    };

    fetchMock.mockResolvedValueOnce({
      ok: true,
      status: 201,
      json: async () => responseData,
    } as Response);

    renderWithClient(<ElectionForm templateId={templateId} />);

    const nameInput = screen.getByLabelText(/name/i) as HTMLInputElement;
    await userEvent.type(nameInput, 'Test Election');

    const submitButton = screen.getByRole('button', { name: /create/i });
    await userEvent.click(submitButton);

    // Assert fetch was called with correct URL, method, headers, and body
    expect(fetchMock).toHaveBeenCalledOnce();
    const [url, options] = fetchMock.mock.calls[0];

    expect(url).toMatch(/\/api\/elections$/);
    expect(options?.method).toBe('POST');

    const headers = options?.headers as Record<string, string>;
    expect(headers['Authorization']).toBe('Bearer fake-jwt-token');
    expect(headers['Content-Type']).toBe('application/json');

    const body = JSON.parse(options?.body as string);
    expect(body.template_id).toBe(templateId);
    expect(body.name).toBe('Test Election');
    expect(body.group_policy).toBe('strict');
  });

  it('successful submit redirects to /elections/{id}', async () => {
    const electionId = 'returned-uuid-456';
    const responseData = {
      election_id: electionId,
      name: 'Test Election',
      status: 'Draft',
      group_policy: 'strict',
      stats: {
        total_ballots: 0,
        queued_ballots: 0,
        processing_ballots: 0,
        done_ballots: 0,
        error_ballots: 0,
        total_cells: 0,
        accepted_cells: 0,
        needs_review_cells: 0,
        rosak_cells: 0,
      },
    };

    fetchMock.mockResolvedValueOnce({
      ok: true,
      status: 201,
      json: async () => responseData,
    } as Response);

    renderWithClient(<ElectionForm templateId={templateId} />);

    const nameInput = screen.getByLabelText(/name/i) as HTMLInputElement;
    await userEvent.type(nameInput, 'Test Election');

    const submitButton = screen.getByRole('button', { name: /create/i });
    await userEvent.click(submitButton);

    // Assert router.push was called with the correct path
    expect(pushMock).toHaveBeenCalledWith(`/elections/${electionId}`);
  });

  it('422 with per-field errors maps to setError on the corresponding field', async () => {
    fetchMock.mockResolvedValueOnce({
      ok: false,
      status: 422,
      json: async () => ({
        title: 'Validation Error',
        errors: { name: ['Name is required.'] },
      }),
    } as Response);

    renderWithClient(<ElectionForm templateId={templateId} />);

    const nameInput = screen.getByLabelText(/name/i) as HTMLInputElement;
    // Type something then clear to bypass client-side zod, rely on server 422
    await userEvent.type(nameInput, 'x');

    const submitButton = screen.getByRole('button', { name: /create/i });
    await userEvent.click(submitButton);

    // The field-level error from the server should surface as an alert
    const alert = await screen.findByRole('alert');
    expect(alert.textContent).toMatch(/Name is required\./i);

    // No navigation should have occurred
    expect(pushMock).not.toHaveBeenCalled();
  });

  it('422 with unknown field falls back to root error', async () => {
    fetchMock.mockResolvedValueOnce({
      ok: false,
      status: 422,
      json: async () => ({
        title: 'Validation Error',
        errors: { foo: ['bar'] },
      }),
    } as Response);

    renderWithClient(<ElectionForm templateId={templateId} />);

    const nameInput = screen.getByLabelText(/name/i) as HTMLInputElement;
    await userEvent.type(nameInput, 'x');

    const submitButton = screen.getByRole('button', { name: /create/i });
    await userEvent.click(submitButton);

    // Root alert should contain the unknown-field message
    const alert = await screen.findByRole('alert');
    expect(alert.textContent).toMatch(/bar/i);

    // No navigation should have occurred
    expect(pushMock).not.toHaveBeenCalled();
  });
});
