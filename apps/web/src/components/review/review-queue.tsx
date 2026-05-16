'use client';

import { useState } from 'react';
import Link from 'next/link';
import { useQuery } from '@tanstack/react-query';
import { useReviewQueue } from '@/hooks/use-review-queue';
import { useKeyboardShortcuts } from '@/hooks/use-keyboard-shortcuts';
import { getBallot } from '@/lib/api';
import type { ReviewCellItem } from '@/lib/api';

interface ReviewQueueProps {
  electionId: string;
}

// ---------------------------------------------------------------------------
// BallotImage — fetches + renders ballot image for the current cell's ballot.
// image_url is the Supabase Storage public path returned by the server.
// Handles: loading skeleton, image load error, and missing image_url.
// ---------------------------------------------------------------------------

function BallotImage({ ballotId }: { ballotId: string }) {
  const [imageError, setImageError] = useState(false);

  // Fetch ballot metadata (provides image_url from Supabase Storage).
  // staleTime 5 min — ballot images do not change once processed.
  const { data, isLoading } = useQuery({
    queryKey: ['ballot', ballotId],
    queryFn: () => getBallot(ballotId),
    staleTime: 5 * 60_000,
    enabled: !!ballotId,
  });

  const src = data?.image_url;

  if (isLoading) {
    return (
      <div className="animate-pulse bg-gray-200 rounded border border-gray-200 min-h-48" />
    );
  }

  if (imageError || !src) {
    return (
      <div className="flex items-center justify-center bg-gray-50 rounded border border-gray-200 p-4 min-h-48 text-sm text-gray-500">
        Ballot image unavailable
      </div>
    );
  }

  return (
    <div className="flex items-center justify-center bg-gray-50 rounded border border-gray-200 p-2 min-h-48">
      <img
        src={src}
        alt="ballot"
        className="max-w-full max-h-full object-contain"
        onError={() => setImageError(true)}
      />
    </div>
  );
}

// ---------------------------------------------------------------------------
// CandidateButton — one candidate choice for the keyboard-numbered shortcuts.
// ---------------------------------------------------------------------------

function CandidateButton({
  index,
  candidate,
  onSelect,
}: {
  index: number;
  candidate: ReviewCellItem['top_candidates'][number];
  onSelect: (candidateId: string) => void;
}) {
  return (
    <button
      type="button"
      aria-label={candidate.full_name}
      onClick={() => onSelect(candidate.candidate_id)}
      className="flex w-full items-center gap-2 rounded border border-gray-200 px-3 py-2 text-left text-sm hover:bg-blue-50 focus:outline-none focus:ring-2 focus:ring-blue-400"
      data-candidate-id={candidate.candidate_id}
    >
      <kbd className="flex-shrink-0 rounded bg-gray-100 px-1 py-0.5 text-xs font-mono">
        {index + 1}
      </kbd>
      <span className="flex-1 truncate text-gray-700">{candidate.full_name}</span>
      <span className="text-gray-400 flex-shrink-0 text-xs">
        {candidate.score.toFixed(2)}
      </span>
    </button>
  );
}

// ---------------------------------------------------------------------------
// EmptyState — shown when no cells remain.
// ---------------------------------------------------------------------------

function EmptyState({ electionId }: { electionId: string }) {
  return (
    <div className="flex flex-col items-center justify-center gap-4 rounded-lg border border-green-200 bg-green-50 p-10 text-center">
      <p className="text-lg font-semibold text-green-800">All cells reviewed</p>
      <p className="text-sm text-green-700">
        The review queue is empty. You can now view the tally.
      </p>
      <Link
        href={`/elections/${electionId}/tally`}
        className="inline-block rounded bg-green-600 px-4 py-2 text-white text-sm font-medium hover:bg-green-700"
      >
        View tally results
      </Link>
    </div>
  );
}

// ---------------------------------------------------------------------------
// ReviewQueue — main component.
// ---------------------------------------------------------------------------

export function ReviewQueue({ electionId }: ReviewQueueProps) {
  const {
    items,
    currentCell,
    focusIndex,
    advance,
    goBack,
    accept,
    override,
    isLoading,
    error,
    totalRemaining,
    cellError,
  } = useReviewQueue(electionId);

  // Build keyboard handler map.
  // R is intentionally absent — pressing R is a no-op (key not registered).
  const candidates = currentCell?.top_candidates ?? [];
  const handlers: Record<string, () => void> = {
    a: () => accept(),
    ArrowRight: () => advance(),
    ArrowLeft: () => goBack(),
  };

  // Wire number keys 1–9 to candidate positions.
  candidates.forEach((cand, i) => {
    handlers[String(i + 1)] = () => override(cand.candidate_id);
  });

  useKeyboardShortcuts(handlers, { enabled: currentCell !== null });

  if (isLoading) {
    return (
      <div className="p-8 text-center text-gray-500">Loading review queue…</div>
    );
  }

  if (error) {
    return (
      <div className="p-8 text-center text-red-600">
        Failed to load review queue: {(error as Error).message}
      </div>
    );
  }

  // Empty queue — show celebration / done state.
  if (items.length === 0 || (focusIndex >= items.length && items.length > 0 && totalRemaining === 0)) {
    // Show empty state when initially empty OR when we've consumed all items.
    if (items.length === 0) {
      return <EmptyState electionId={electionId} />;
    }
  }

  if (!currentCell) {
    return <EmptyState electionId={electionId} />;
  }

  return (
    <div className="flex gap-6">
      {/* Left column — ballot image */}
      <div className="w-1/2 flex-shrink-0">
        <BallotImage ballotId={currentCell.ballot_id} />
      </div>

      {/* Right column — cell info + actions */}
      <div className="flex flex-1 flex-col gap-4">
        {/* Cell header */}
        <div>
          <h2 className="text-lg font-semibold">{currentCell.category_title}</h2>
          {currentCell.raw_ocr_text && (
            <p className="text-sm text-gray-600 mt-1">
              Written: &ldquo;{currentCell.raw_ocr_text}&rdquo;
            </p>
          )}
        </div>

        <hr className="border-gray-200" />

        {/* Candidate options */}
        <div className="flex flex-col gap-2">
          {candidates.map((cand, i) => (
            <CandidateButton
              key={cand.candidate_id}
              index={i}
              candidate={cand}
              onSelect={override}
            />
          ))}
        </div>

        {/* R — disabled hotkey card */}
        <button
          type="button"
          data-testid="hotkey-r"
          disabled
          aria-disabled="true"
          className="flex w-full cursor-not-allowed items-center rounded border border-gray-200 bg-gray-50 px-3 py-2 text-left text-sm text-gray-400"
        >
          <kbd className="mr-2 rounded bg-gray-100 px-1 py-0.5 text-xs font-mono">
            R
          </kbd>
          Mark as Rosak
          <span className="ml-auto text-xs text-gray-400">
            Rosak available once a reason is assigned (future cycle)
          </span>
        </button>

        <hr className="border-gray-200" />

        {/* Keyboard shortcuts hint card */}
        <div className="mt-auto rounded-lg border border-gray-200 bg-gray-50 p-3 text-xs text-gray-600 shadow-sm">
          <p className="font-semibold mb-1">Keyboard shortcuts</p>
          <ul className="space-y-1">
            <li>
              <kbd className="rounded bg-gray-100 px-1 py-0.5 font-mono">1–{candidates.length || 3}</kbd>
              {' '}select candidate
            </li>
            <li>
              <kbd className="rounded bg-gray-100 px-1 py-0.5 font-mono">A</kbd>
              {' '}accept top suggestion
            </li>
            <li>
              <kbd className="rounded bg-gray-100 px-1 py-0.5 font-mono">←</kbd>
              {' '}previous cell
              {' '}
              <kbd className="rounded bg-gray-100 px-1 py-0.5 font-mono">→</kbd>
              {' '}next cell
            </li>
            <li>
              <kbd className="rounded bg-gray-100 px-1 py-0.5 font-mono">R</kbd>
              {' '}mark rosak (unavailable)
            </li>
          </ul>
        </div>

        {/* Progress counter */}
        <div className="text-sm text-gray-600">
          {focusIndex + 1} / {items.length} &mdash; {totalRemaining} remaining
        </div>

        {/* Inline error display (optimistic rollback) */}
        {cellError && (
          <p
            data-testid="review-error"
            className="rounded bg-red-50 px-3 py-2 text-sm text-red-700"
          >
            {cellError}
          </p>
        )}
      </div>
    </div>
  );
}
