'use client';

import { useCallback } from 'react';
import Link from 'next/link';
import { useParams } from 'next/navigation';
import {
  useBallotUpload,
  useBallotPoller,
  type BallotUploadItem,
} from '@/hooks/use-ballot-upload';
import type { BallotStatusResponse } from '@/lib/api';

// ---------------------------------------------------------------------------
// BallotRow — one component per accepted item so useQuery is always called.
// ---------------------------------------------------------------------------

function BallotRow({
  item,
  onStatusChange,
}: {
  item: BallotUploadItem;
  onStatusChange: (id: string, status: BallotStatusResponse['status']) => void;
}) {
  // Bind onStatusChange to this row's id so the poller only knows about status.
  const onStatus = useCallback(
    (status: BallotStatusResponse['status']) => onStatusChange(item.id, status),
    [item.id, onStatusChange],
  );

  const pollData = useBallotPoller(item.ballotId, onStatus);

  // Derive display state: server poll wins once available.
  const serverStatus = pollData?.status;
  const inFlight = !serverStatus
    ? item.status === 'uploading' ||
      item.status === 'queued' ||
      item.status === 'processing'
    : serverStatus === 'Queued' || serverStatus === 'Processing';

  const isDone = serverStatus === 'Done' || item.status === 'done';
  const isError = item.status === 'error' || serverStatus === 'Error';

  return (
    <li data-testid="ballot-row" className="flex flex-col gap-1 py-2">
      <span className="font-medium">{item.file.name}</span>

      {inFlight && (
        <progress
          role="progressbar"
          value={undefined}
          max={100}
          aria-label={`Uploading ${item.file.name}`}
          className="w-full"
        />
      )}

      {isDone && <span className="text-green-600 text-sm">done</span>}

      {isError && (
        <span className="text-red-600 text-sm">
          error: {item.error ?? 'Upload failed'}
        </span>
      )}
    </li>
  );
}

// ---------------------------------------------------------------------------
// UploadPage — owns rendering + the "all Done" gate; state lives in the hook.
// ---------------------------------------------------------------------------

export default function UploadPage() {
  const { id } = useParams<{ id: string }>();
  const { items, addFiles, updateResolvedStatus } = useBallotUpload(id);

  const handleChange = useCallback(
    (e: React.ChangeEvent<HTMLInputElement>) => {
      if (e.target.files && e.target.files.length > 0) {
        addFiles(Array.from(e.target.files));
        e.target.value = '';
      }
    },
    [addFiles],
  );

  const rejectedItems = items.filter((it) => it.status === 'rejected');
  const acceptedItems = items.filter((it) => it.status !== 'rejected');

  // "Go to Review" appears only once every accepted file has polled to Done.
  const allDone =
    acceptedItems.length > 0 &&
    acceptedItems.every((it) => it.resolvedStatus === 'Done');

  return (
    <main className="container mx-auto p-6 max-w-2xl">
      <h1 className="text-2xl font-semibold mb-4">Upload Ballots</h1>

      <label className="block border-2 border-dashed border-gray-300 rounded-lg p-8 text-center cursor-pointer hover:border-gray-400 transition-colors">
        <span className="text-gray-500 mb-2 block">
          Drop JPEG / PNG / WEBP files here or click to select
        </span>
        {/* No accept= attribute: JS validates mime-type so all files reach
            onChange and can be rejected with a user-visible error message.
            userEvent.upload filters by accept= before firing onChange, which
            would silently drop PDF files before we can show an error. */}
        <input
          type="file"
          multiple
          data-testid="dropzone-input"
          onChange={handleChange}
          className="sr-only"
        />
      </label>

      {rejectedItems.length > 0 && (
        <ul className="mt-3 space-y-1" aria-label="Rejected files">
          {rejectedItems.map((item) => (
            <li key={item.id} className="text-red-600 text-sm">
              {item.error}
            </li>
          ))}
        </ul>
      )}

      {acceptedItems.length > 0 && (
        <ul className="mt-4 divide-y divide-gray-200">
          {acceptedItems.map((item) => (
            <BallotRow
              key={item.id}
              item={item}
              onStatusChange={updateResolvedStatus}
            />
          ))}
        </ul>
      )}

      {allDone && (
        <Link
          href={`/elections/${id}/review`}
          className="mt-6 inline-block bg-blue-600 text-white px-4 py-2 rounded hover:bg-blue-700"
        >
          Go to Review
        </Link>
      )}
    </main>
  );
}
