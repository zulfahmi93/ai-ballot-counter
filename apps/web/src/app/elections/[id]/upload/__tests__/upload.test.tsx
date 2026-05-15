import { describe, it, expect, vi, beforeEach, afterEach } from 'vitest';
import { render, screen, waitFor } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import { QueryClient, QueryClientProvider } from '@tanstack/react-query';
import UploadPage from '../page';
import * as api from '@/lib/api';

// Mock next/navigation — page reads election id via useParams
vi.mock('next/navigation', () => ({
  useParams: () => ({
    id: 'election-uuid-1',
  }),
}));

// Mock @/lib/api — GREEN will add uploadBallot + getBallotStatus + re-export ApiError
vi.mock('@/lib/api', () => ({
  uploadBallot: vi.fn(),
  getBallotStatus: vi.fn(),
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

// Helper — fresh QueryClient per test, retry disabled so failed mutations surface immediately.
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

describe('Ballot upload page', () => {
  beforeEach(() => {
    vi.clearAllMocks();
  });

  afterEach(() => {
    vi.useRealTimers();
  });

  it('dropzone accepts JPEG/PNG/WEBP; rejects PDF', async () => {
    const uploadBallot = vi.mocked(api.uploadBallot);
    // Don't resolve — keep uploads in-flight so file rows stay visible without
    // polling racing into the assertions.
    uploadBallot.mockImplementation(() => new Promise(() => {}));

    renderWithQuery(<UploadPage />);

    const dropzone = screen.getByTestId('dropzone-input') as HTMLInputElement;
    const files = [
      new File([new Uint8Array([0xff, 0xd8, 0xff])], 'a.jpg', { type: 'image/jpeg' }),
      new File([new Uint8Array([0x89, 0x50, 0x4e, 0x47])], 'b.png', { type: 'image/png' }),
      new File([new Uint8Array([0x52, 0x49, 0x46, 0x46])], 'c.webp', { type: 'image/webp' }),
      new File([new Uint8Array([0x25, 0x50, 0x44, 0x46])], 'd.pdf', { type: 'application/pdf' }),
    ];

    await userEvent.upload(dropzone, files);

    expect(await screen.findByText('a.jpg')).toBeInTheDocument();
    expect(screen.getByText('b.png')).toBeInTheDocument();
    expect(screen.getByText('c.webp')).toBeInTheDocument();
    expect(screen.queryByText('d.pdf')).not.toBeInTheDocument();
    expect(
      screen.getByText(/invalid file type|not supported|only.*jpeg|pdf/i),
    ).toBeInTheDocument();
  });

  it('each file shows progress bar', async () => {
    const uploadBallot = vi.mocked(api.uploadBallot);
    // Upload kicks off but never resolves — progress bar should render in-flight.
    uploadBallot.mockImplementation(() => new Promise(() => {}));

    renderWithQuery(<UploadPage />);

    const dropzone = screen.getByTestId('dropzone-input') as HTMLInputElement;
    const files = [
      new File([new Uint8Array([0xff, 0xd8, 0xff])], 'a.jpg', { type: 'image/jpeg' }),
      new File([new Uint8Array([0x89, 0x50, 0x4e, 0x47])], 'b.png', { type: 'image/png' }),
    ];

    await userEvent.upload(dropzone, files);

    const progressBars = await screen.findAllByRole('progressbar');
    expect(progressBars.length).toBeGreaterThanOrEqual(2);
  });

  it('all Done → "Go to Review" button', async () => {
    const uploadBallot = vi.mocked(api.uploadBallot);
    const getBallotStatus = vi.mocked(api.getBallotStatus);

    uploadBallot.mockResolvedValueOnce({ ballot_id: 'b1' });
    uploadBallot.mockResolvedValueOnce({ ballot_id: 'b2' });

    // Every status poll returns Done.
    getBallotStatus.mockResolvedValue({
      ballot_id: 'b1',
      election_id: 'election-uuid-1',
      status: 'Done',
      image_url: 'http://example.test/b1.jpg',
      created_at: '2026-05-15T00:00:00Z',
      updated_at: '2026-05-15T00:00:01Z',
      cells: [],
    });

    renderWithQuery(<UploadPage />);

    const dropzone = screen.getByTestId('dropzone-input') as HTMLInputElement;
    const files = [
      new File([new Uint8Array([0xff, 0xd8, 0xff])], 'a.jpg', { type: 'image/jpeg' }),
      new File([new Uint8Array([0xff, 0xd8, 0xff])], 'b.jpg', { type: 'image/jpeg' }),
    ];

    await userEvent.upload(dropzone, files);

    // "Go to Review" surfaces once every file's terminal status is Done.
    const goToReview = await screen.findByRole('link', { name: /go to review/i });
    expect(goToReview).toBeInTheDocument();
  });

  it('file > 20MB rejected with toast', async () => {
    const uploadBallot = vi.mocked(api.uploadBallot);

    renderWithQuery(<UploadPage />);

    const dropzone = screen.getByTestId('dropzone-input') as HTMLInputElement;

    // Use Object.defineProperty to shim `size` rather than allocate 21MB in
    // happy-dom — faster + lower memory, behaviourally equivalent for the
    // page's `file.size` gating check (no buffer is read).
    const oversized = new File([new Uint8Array([0xff, 0xd8, 0xff])], 'huge.jpg', {
      type: 'image/jpeg',
    });
    Object.defineProperty(oversized, 'size', { value: 21 * 1024 * 1024 });

    await userEvent.upload(dropzone, [oversized]);

    // Page must NOT POST oversized files.
    expect(uploadBallot).not.toHaveBeenCalled();

    expect(
      screen.getByText(/too large|exceeds|20\s*mb|size limit/i),
    ).toBeInTheDocument();
  });

  it('polling stops when status === Done or Error', async () => {
    vi.useFakeTimers({ shouldAdvanceTime: true });

    const uploadBallot = vi.mocked(api.uploadBallot);
    const getBallotStatus = vi.mocked(api.getBallotStatus);

    uploadBallot.mockResolvedValueOnce({ ballot_id: 'b1' });

    // Counter mock: first call → Done (terminal), every subsequent call → Queued.
    // If polling correctly stops on Done, count stays at 1. If it keeps polling
    // (buggy), Queued responses bump the counter and the assertion fails.
    let callCount = 0;
    getBallotStatus.mockImplementation(async () => {
      callCount++;
      if (callCount === 1) {
        return {
          ballot_id: 'b1',
          election_id: 'election-uuid-1',
          status: 'Done' as const,
          image_url: 'http://example.test/b1.jpg',
          created_at: '2026-05-15T00:00:00Z',
          updated_at: '2026-05-15T00:00:01Z',
          cells: [],
        };
      }
      return {
        ballot_id: 'b1',
        election_id: 'election-uuid-1',
        status: 'Queued' as const,
        image_url: 'http://example.test/b1.jpg',
        created_at: '2026-05-15T00:00:00Z',
        updated_at: '2026-05-15T00:00:01Z',
        cells: [],
      };
    });

    renderWithQuery(<UploadPage />);

    const dropzone = screen.getByTestId('dropzone-input') as HTMLInputElement;
    const file = new File([new Uint8Array([0xff, 0xd8, 0xff])], 'a.jpg', {
      type: 'image/jpeg',
    });
    await userEvent.upload(dropzone, [file]);

    // Wait for first poll to resolve.
    await waitFor(() => expect(callCount).toBeGreaterThanOrEqual(1));

    // Advance well beyond any reasonable poll interval (10s).
    await vi.advanceTimersByTimeAsync(10_000);

    // Polling must have stopped after Done — exactly one call.
    expect(callCount).toBe(1);
  });

  it('per-file error state on failed upload', async () => {
    const uploadBallot = vi.mocked(api.uploadBallot);
    const getBallotStatus = vi.mocked(api.getBallotStatus);

    // File 1 succeeds and polls to Done; file 2's upload rejects.
    uploadBallot.mockImplementation(async (_electionId: string, file: File) => {
      if (file.name === 'good.jpg') {
        return { ballot_id: 'b-good' };
      }
      throw new api.ApiError(500, {}, 'boom');
    });

    getBallotStatus.mockResolvedValue({
      ballot_id: 'b-good',
      election_id: 'election-uuid-1',
      status: 'Done',
      image_url: 'http://example.test/b-good.jpg',
      created_at: '2026-05-15T00:00:00Z',
      updated_at: '2026-05-15T00:00:01Z',
      cells: [],
    });

    renderWithQuery(<UploadPage />);

    const dropzone = screen.getByTestId('dropzone-input') as HTMLInputElement;
    const files = [
      new File([new Uint8Array([0xff, 0xd8, 0xff])], 'good.jpg', { type: 'image/jpeg' }),
      new File([new Uint8Array([0xff, 0xd8, 0xff])], 'bad.jpg', { type: 'image/jpeg' }),
    ];

    await userEvent.upload(dropzone, files);

    // Bad file shows an error state in its row.
    expect(await screen.findByText(/bad\.jpg/)).toBeInTheDocument();
    await waitFor(() => {
      const badRow = screen.getByText('bad.jpg').closest('[data-testid="ballot-row"]');
      expect(badRow).toBeTruthy();
      expect(badRow?.textContent).toMatch(/error|failed|boom/i);
    });

    // Good file continues independently and reaches Done.
    expect(screen.getByText('good.jpg')).toBeInTheDocument();
    await waitFor(() => {
      const goodRow = screen.getByText('good.jpg').closest('[data-testid="ballot-row"]');
      expect(goodRow?.textContent).toMatch(/done/i);
    });
  });
});
