'use client';

import { useEffect, useRef, useState } from 'react';
import {
  useInfiniteQuery,
  useMutation,
  useQueryClient,
  type InfiniteData,
} from '@tanstack/react-query';
import {
  getReviewQueue,
  patchCell,
  type ReviewQueueResponse,
  type ReviewCellItem,
  type PatchCellAction,
} from '@/lib/api';

const PREFETCH_THRESHOLD = 10;

export interface UseReviewQueueReturn {
  items: ReviewCellItem[];
  currentCell: ReviewCellItem | null;
  focusIndex: number;
  advance: () => void;
  goBack: () => void;
  accept: () => void;
  override: (candidateId: string) => void;
  isLoading: boolean;
  error: Error | null;
  totalRemaining: number;
  cellError: string | null;
}

export function useReviewQueue(electionId: string): UseReviewQueueReturn {
  const queryClient = useQueryClient();
  const [focusIndex, setFocusIndex] = useState(0);
  const [cellError, setCellError] = useState<string | null>(null);

  const {
    data,
    isLoading,
    error,
    fetchNextPage,
    hasNextPage,
  } = useInfiniteQuery({
    queryKey: ['review', electionId],
    queryFn: ({ pageParam }) =>
      getReviewQueue(electionId, pageParam as string | null, 50),
    initialPageParam: null as string | null,
    getNextPageParam: (lastPage: ReviewQueueResponse) => lastPage.next_cursor,
  });

  const items: ReviewCellItem[] = data
    ? (data as InfiniteData<ReviewQueueResponse>).pages.flatMap(
        (p) => p.items,
      )
    : [];

  // focusIndex is clamped to [0, items.length] — when equal to items.length,
  // currentCell is null which signals the empty/done state.
  const currentCell = items[focusIndex] ?? null;
  const totalRemaining = Math.max(0, items.length - focusIndex);

  // Prefetch the next page when remaining items drop below threshold.
  useEffect(() => {
    if (totalRemaining < PREFETCH_THRESHOLD && hasNextPage) {
      fetchNextPage();
    }
  }, [totalRemaining, hasNextPage, fetchNextPage]);

  // Keep a stable ref so mutation callbacks always read the current index
  // without the effect closure going stale.
  const focusIndexRef = useRef(focusIndex);
  focusIndexRef.current = focusIndex;

  const mutation = useMutation({
    mutationFn: ({
      cellId,
      action,
      candidateId,
    }: {
      cellId: string;
      action: PatchCellAction;
      candidateId?: string;
    }) => {
      const body: { action: PatchCellAction; candidate_id?: string } = { action };
      if (candidateId !== undefined) body.candidate_id = candidateId;
      return patchCell(cellId, body);
    },
  });

  const runAction = (action: PatchCellAction, candidateId?: string) => {
    const cell = items[focusIndexRef.current];
    if (!cell) return;

    const priorIndex = focusIndexRef.current;
    // Snapshot the queue cache before the optimistic advance so onError can
    // restore it (architect §4 — cache rollback via setQueryData snapshot).
    const queueSnapshot = queryClient.getQueryData(['review', electionId]);

    // Optimistic advance — happens synchronously before the async PATCH.
    setFocusIndex((i) => i + 1);
    setCellError(null);

    mutation.mutate(
      { cellId: cell.cell_id, action, candidateId },
      {
        onError: (err: Error) => {
          // Restore the queue cache first, then reset focus index.
          queryClient.setQueryData(['review', electionId], queueSnapshot);
          setFocusIndex(priorIndex);
          const apiErr = err as Error & { status?: number };
          const msg = apiErr.message || `Error: PATCH failed (status ${apiErr.status ?? 'unknown'})`;
          setCellError(msg);
        },
      },
    );
  };

  const advance = () => {
    setFocusIndex((i) => Math.min(i + 1, items.length));
    setCellError(null);
  };

  const goBack = () => {
    setFocusIndex((i) => Math.max(i - 1, 0));
    setCellError(null);
  };

  const accept = () => runAction('review_accept');
  const override = (candidateId: string) => runAction('override', candidateId);

  return {
    items,
    currentCell,
    focusIndex,
    advance,
    goBack,
    accept,
    override,
    isLoading,
    error: error as Error | null,
    totalRemaining,
    cellError,
  };
}
