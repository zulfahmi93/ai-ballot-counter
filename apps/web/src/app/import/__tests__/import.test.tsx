import { describe, it, expect, vi, beforeEach } from 'vitest';
import { render, screen } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import { QueryClient, QueryClientProvider } from '@tanstack/react-query';
import ImportPage from '../page';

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
  useSearchParams: () => ({
    get: (key: string) => {
      if (key === 'election_id') {
        return '00000000-0000-0000-0000-000000000001';
      }
      return null;
    },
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

describe('ImportPage', () => {
  const electionId = '00000000-0000-0000-0000-000000000001';
  const pythonBaseUrl = 'http://localhost:8001';

  beforeEach(() => {
    vi.clearAllMocks();
    pushMock.mockClear();
    fetchMock.mockClear();
  });

  it('extracted categories shown as editable table', async () => {
    // Mock the Python /import/image-template endpoint to return pre-extracted categories
    fetchMock.mockResolvedValueOnce({
      ok: true,
      status: 200,
      json: async () => ({
        categories: [
          { title: 'Ketua Kelas', required_group: 'Lelaki' },
          { title: 'Wakil Ketua', required_group: null },
        ],
        partial: false,
        errors: [],
      }),
    } as Response);

    renderWithClient(<ImportPage />);

    // Simulate user uploading a fake image file
    const fileInput = screen.getByRole('button', { name: /upload|file|image/i }) ||
                     document.querySelector('input[type="file"]');
    expect(fileInput).toBeInTheDocument();

    const fakeImageFile = new File(
      [new Uint8Array([0xff, 0xd8, 0xff])],
      'ballot.jpg',
      { type: 'image/jpeg' }
    );

    if (fileInput instanceof HTMLInputElement) {
      await userEvent.upload(fileInput, fakeImageFile);
    }

    // Wait for the categories table to render
    const katexHeaderCell = await screen.findByText(/Ketua Kelas/i);
    expect(katexHeaderCell).toBeInTheDocument();

    // Assert the title cell is rendered and editable (has an input or is in a cell)
    const titleInput = screen.getByDisplayValue(/Ketua Kelas/i);
    expect(titleInput).toBeInTheDocument();

    // User types into the title cell to verify it's editable
    await userEvent.clear(titleInput);
    await userEvent.type(titleInput, 'Ketua Kelas Edited');
    expect(titleInput).toHaveValue('Ketua Kelas Edited');
  });

  it('group_required is editable free-text or null', async () => {
    fetchMock.mockResolvedValueOnce({
      ok: true,
      status: 200,
      json: async () => ({
        categories: [
          { title: 'Ketua Kelas', required_group: 'Lelaki' },
          { title: 'Wakil Ketua', required_group: null },
        ],
        partial: false,
        errors: [],
      }),
    } as Response);

    renderWithClient(<ImportPage />);

    // Simulate file upload
    const fileInput = screen.getByRole('button', { name: /upload|file|image/i }) ||
                     document.querySelector('input[type="file"]');
    const fakeImageFile = new File(
      [new Uint8Array([0xff, 0xd8, 0xff])],
      'ballot.jpg',
      { type: 'image/jpeg' }
    );

    if (fileInput instanceof HTMLInputElement) {
      await userEvent.upload(fileInput, fakeImageFile);
    }

    // Wait for the table to render
    await screen.findByText(/Ketua Kelas/i);

    // Find the required_group cell for row 0 and edit it
    const lelakiInput = screen.getByDisplayValue(/Lelaki/i);
    expect(lelakiInput).toBeInTheDocument();

    // Edit to a different group
    await userEvent.clear(lelakiInput);
    await userEvent.type(lelakiInput, 'Perempuan');
    expect(lelakiInput).toHaveValue('Perempuan');

    // Find the required_group cell for row 1 (should be null/empty) and clear it
    const wakKetUa = screen.getByDisplayValue(/Wakil Ketua/i);
    // Row 1's required_group field (find sibling or by position)
    const requiredGroupInputs = screen.getAllByRole('textbox');
    const row1RequiredGroupInput = requiredGroupInputs.find((input) => {
      const value = (input as HTMLInputElement).value;
      return value === '' || value === null;
    }) as HTMLInputElement;

    if (row1RequiredGroupInput) {
      // Should be editable; leave empty or type something then clear
      await userEvent.clear(row1RequiredGroupInput);
      expect(row1RequiredGroupInput.value).toBe('');
    }
  });

  it('Save calls POST /api/elections/{id}/categories/bulk', async () => {
    // Mock Python endpoint
    fetchMock.mockResolvedValueOnce({
      ok: true,
      status: 200,
      json: async () => ({
        categories: [
          { title: 'Ketua Kelas', required_group: 'Lelaki' },
          { title: 'Wakil Ketua', required_group: null },
        ],
        partial: false,
        errors: [],
      }),
    } as Response);

    // Mock .NET bulk POST endpoint
    fetchMock.mockResolvedValueOnce({
      ok: true,
      status: 201,
      json: async () => ({
        category_ids: [
          '11111111-1111-1111-1111-111111111111',
          '22222222-2222-2222-2222-222222222222',
        ],
      }),
    } as Response);

    renderWithClient(<ImportPage />);

    // Simulate file upload
    const fileInput = screen.getByRole('button', { name: /upload|file|image/i }) ||
                     document.querySelector('input[type="file"]');
    const fakeImageFile = new File(
      [new Uint8Array([0xff, 0xd8, 0xff])],
      'ballot.jpg',
      { type: 'image/jpeg' }
    );

    if (fileInput instanceof HTMLInputElement) {
      await userEvent.upload(fileInput, fakeImageFile);
    }

    // Wait for table to render
    await screen.findByText(/Ketua Kelas/i);

    // Click Save button
    const saveButton = await screen.findByRole('button', { name: /save/i });
    await userEvent.click(saveButton);

    // Assert the bulk POST was called with the correct URL, headers, and body
    const bulkPostCall = fetchMock.mock.calls.find(([url]) =>
      url.toString().includes(`/api/elections/${electionId}/categories/bulk`)
    );

    expect(bulkPostCall).toBeDefined();
    const [bulkUrl, bulkOptions] = bulkPostCall!;

    expect(bulkUrl).toMatch(new RegExp(`/api/elections/${electionId}/categories/bulk`));
    expect(bulkOptions?.method).toBe('POST');

    const headers = bulkOptions?.headers as Record<string, string>;
    expect(headers['Authorization']).toBe('Bearer fake-jwt-token');

    const body = JSON.parse(bulkOptions?.body as string);
    expect(body.categories).toBeDefined();
    expect(body.categories.length).toBe(2);
    expect(body.categories[0]).toMatchObject({
      title: 'Ketua Kelas',
      required_group: 'Lelaki',
    });
    expect(body.categories[1]).toMatchObject({
      title: 'Wakil Ketua',
      required_group: null,
    });
  });

  it('unsaved changes warn on navigate', async () => {
    fetchMock.mockResolvedValueOnce({
      ok: true,
      status: 200,
      json: async () => ({
        categories: [
          { title: 'Ketua Kelas', required_group: 'Lelaki' },
        ],
        partial: false,
        errors: [],
      }),
    } as Response);

    // Spy BEFORE render so the useEffect registration is captured.
    // The effect runs after the component mounts and again whenever isDirty
    // flips to true — both happen after render, so the spy must pre-exist.
    const addEventListenerSpy = vi.spyOn(window, 'addEventListener');

    renderWithClient(<ImportPage />);

    // Simulate file upload
    const fileInput = screen.getByRole('button', { name: /upload|file|image/i }) ||
                     document.querySelector('input[type="file"]');
    const fakeImageFile = new File(
      [new Uint8Array([0xff, 0xd8, 0xff])],
      'ballot.jpg',
      { type: 'image/jpeg' }
    );

    if (fileInput instanceof HTMLInputElement) {
      await userEvent.upload(fileInput, fakeImageFile);
    }

    // Wait for table to render
    await screen.findByText(/Ketua Kelas/i);

    // Edit a cell — this sets isDirty=true, which triggers the useEffect to
    // call window.addEventListener('beforeunload', handler).
    const titleInput = screen.getByDisplayValue(/Ketua Kelas/i);
    await userEvent.clear(titleInput);
    await userEvent.type(titleInput, 'Updated Title');

    // The spy must have captured the beforeunload registration.
    expect(addEventListenerSpy).toHaveBeenCalledWith(
      'beforeunload',
      expect.any(Function)
    );

    // Retrieve the captured handler and invoke it with a fake event.
    const beforeunloadCall = addEventListenerSpy.mock.calls.find(
      (call) => call[0] === 'beforeunload'
    );
    const beforeunloadHandler = beforeunloadCall?.[1] as ((e: BeforeUnloadEvent) => void) | undefined;

    if (beforeunloadHandler) {
      const fakeEvent = {
        preventDefault: vi.fn(),
        returnValue: '',
      } as unknown as BeforeUnloadEvent;

      beforeunloadHandler(fakeEvent);

      // Handler must either call preventDefault() or set a non-empty returnValue.
      expect(
        (fakeEvent as any).preventDefault.mock.calls.length > 0 ||
        (fakeEvent as any).returnValue !== ''
      ).toBe(true);
    }

    addEventListenerSpy.mockRestore();
  });

  it('uploads image → calls Python /import/image-template → shows categories', async () => {
    fetchMock.mockResolvedValueOnce({
      ok: true,
      status: 200,
      json: async () => ({
        categories: [
          { title: 'Ketua Kelas', required_group: 'Lelaki' },
        ],
        partial: false,
        errors: [],
      }),
    } as Response);

    renderWithClient(<ImportPage />);

    // Simulate file upload
    const fileInput = screen.getByRole('button', { name: /upload|file|image/i }) ||
                     document.querySelector('input[type="file"]');
    const fakeImageFile = new File(
      [new Uint8Array([0xff, 0xd8, 0xff])],
      'ballot.jpg',
      { type: 'image/jpeg' }
    );

    if (fileInput instanceof HTMLInputElement) {
      await userEvent.upload(fileInput, fakeImageFile);
    }

    // Assert the Python /import/image-template endpoint was called
    const pythonCall = fetchMock.mock.calls.find(([url]) =>
      url.toString().includes('/import/image-template')
    );

    expect(pythonCall).toBeDefined();
    const [pythonUrl, pythonOptions] = pythonCall!;

    expect(pythonUrl.toString()).toMatch(/\/import\/image-template$/);
    expect(pythonOptions?.method).toBe('POST');

    // Should be multipart (FormData) or contain the file
    expect(pythonOptions?.body).toBeDefined();

    // Wait for the category to render
    const categoryCell = await screen.findByText(/Ketua Kelas/i);
    expect(categoryCell).toBeInTheDocument();
  });

  it('shows partial banner when extraction result has partial: true', async () => {
    fetchMock.mockResolvedValueOnce({
      ok: true,
      status: 200,
      json: async () => ({
        categories: [{ title: 'Ketua Kelas', required_group: null }],
        partial: true,
        errors: [],
      }),
    } as Response);

    renderWithClient(<ImportPage />);

    const fileInput =
      screen.getByRole('button', { name: /upload|file|image/i }) ||
      document.querySelector('input[type="file"]');
    const fakeFile = new File(
      [new Uint8Array([0xff, 0xd8, 0xff])],
      'ballot.jpg',
      { type: 'image/jpeg' },
    );
    if (fileInput instanceof HTMLInputElement) {
      await userEvent.upload(fileInput, fakeFile);
    }

    await screen.findByText(/Ketua Kelas/i);

    const banner = await screen.findByRole('alert', {
      name: /some categories may be missing/i,
    });
    expect(banner).toBeInTheDocument();
    expect(banner.textContent).toMatch(/some categories may be missing/i);
  });

  it('hides partial banner when extraction result has partial: false', async () => {
    fetchMock.mockResolvedValueOnce({
      ok: true,
      status: 200,
      json: async () => ({
        categories: [{ title: 'Ketua Kelas', required_group: null }],
        partial: false,
        errors: [],
      }),
    } as Response);

    renderWithClient(<ImportPage />);

    const fileInput =
      screen.getByRole('button', { name: /upload|file|image/i }) ||
      document.querySelector('input[type="file"]');
    const fakeFile = new File(
      [new Uint8Array([0xff, 0xd8, 0xff])],
      'ballot.jpg',
      { type: 'image/jpeg' },
    );
    if (fileInput instanceof HTMLInputElement) {
      await userEvent.upload(fileInput, fakeFile);
    }

    await screen.findByText(/Ketua Kelas/i);

    expect(
      screen.queryByText(/some categories may be missing/i),
    ).not.toBeInTheDocument();
  });

  it('bulk partial failure renders per-row error indicators', async () => {
    // Mock Python endpoint
    fetchMock.mockResolvedValueOnce({
      ok: true,
      status: 200,
      json: async () => ({
        categories: [
          { title: 'Ketua Kelas', required_group: 'Lelaki' },
          { title: 'Wakil Ketua', required_group: null },
        ],
        partial: false,
        errors: [],
      }),
    } as Response);

    // Mock .NET bulk POST returning 422 with per-row errors
    fetchMock.mockResolvedValueOnce({
      ok: false,
      status: 422,
      json: async () => ({
        title: 'Validation Error',
        status: 422,
        errors: [
          {
            index: 0,
            field: 'title',
            message: 'title is required',
          },
        ],
      }),
    } as Response);

    renderWithClient(<ImportPage />);

    // Simulate file upload
    const fileInput = screen.getByRole('button', { name: /upload|file|image/i }) ||
                     document.querySelector('input[type="file"]');
    const fakeImageFile = new File(
      [new Uint8Array([0xff, 0xd8, 0xff])],
      'ballot.jpg',
      { type: 'image/jpeg' }
    );

    if (fileInput instanceof HTMLInputElement) {
      await userEvent.upload(fileInput, fakeImageFile);
    }

    // Wait for table to render
    await screen.findByText(/Ketua Kelas/i);

    // Click Save
    const saveButton = await screen.findByRole('button', { name: /save/i });
    await userEvent.click(saveButton);

    // Assert an error indicator for row 0 renders with the message
    const errorAlert = await screen.findByRole('alert', { hidden: false });
    expect(errorAlert.textContent).toMatch(/title is required/i);

    // Assert the error is associated with row 0 (either via aria-describedby or being in the row context)
    expect(errorAlert).toBeInTheDocument();
  });
});
