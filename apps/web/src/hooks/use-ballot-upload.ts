'use client';

// Local UI status uses lowercase; server status uses PascalCase (Queued|Processing|Done|Error per server contract).

import { useCallback, useEffect, useRef, useState } from 'react';
import { useMutation, useQuery } from '@tanstack/react-query';
import {
  uploadBallot,
  getBallotStatus,
  ApiError,
  type BallotStatusResponse,
} from '@/lib/api';

export interface BallotUploadItem {
  id: string;
  file: File;
  status:
    | 'uploading'
    | 'queued'
    | 'processing'
    | 'done'
    | 'error'
    | 'rejected';
  ballotId?: string;
  error?: string;
  /** Latest server-side status (PascalCase) — set when polling resolves. */
  resolvedStatus?: BallotStatusResponse['status'];
}

const ACCEPTED_MIME = new Set(['image/jpeg', 'image/png', 'image/webp']);
const MAX_SIZE_BYTES = 20 * 1024 * 1024;
const TERMINAL: Set<BallotStatusResponse['status']> = new Set(['Done', 'Error']);

/** Stop polling once the server reports a terminal status; else poll every 1.5 s. */
function pollInterval(query: {
  state: { data?: BallotStatusResponse };
}): number | false {
  const s = query.state.data?.status;
  if (s !== undefined && TERMINAL.has(s)) return false;
  return 1500;
}

/**
 * Retry once on network errors / 5xx; never retry on 4xx (client errors are
 * deterministic — retrying just doubles the failure rate).
 */
function shouldRetry(failureCount: number, error: Error): boolean {
  if (error instanceof ApiError && error.status >= 400 && error.status < 500) {
    return false;
  }
  return failureCount < 1;
}

/**
 * Owns ballot upload state, mutation, abort-on-unmount cleanup, and the
 * status-update callback used by `useBallotPoller` (called from the per-item
 * row component). Returns a stable contract reusable by Cycle 6.4.
 *
 * Polling itself is intentionally NOT done here: a hook cannot call `useQuery`
 * once per array item without violating the rules of hooks. Instead, the page
 * renders one row component per accepted item and that component calls
 * `useBallotPoller` — which feeds status changes back into this hook via
 * `updateResolvedStatus`.
 */
export function useBallotUpload(electionId: string): {
  items: BallotUploadItem[];
  addFiles: (files: File[]) => void;
  updateResolvedStatus: (
    itemId: string,
    status: BallotStatusResponse['status'],
  ) => void;
} {
  const [items, setItems] = useState<BallotUploadItem[]>([]);

  // electionId captured by mount; route remount = fresh hook instance.
  const electionIdRef = useRef(electionId);
  electionIdRef.current = electionId;

  // Abort-on-unmount: one AbortController per in-flight upload.
  const abortControllersRef = useRef<Map<string, AbortController>>(new Map());

  useEffect(() => {
    const controllers = abortControllersRef.current;
    return () => {
      for (const ctrl of controllers.values()) ctrl.abort();
      controllers.clear();
    };
  }, []);

  const updateItem = useCallback(
    (itemId: string, patch: Partial<BallotUploadItem>) =>
      setItems((prev) =>
        prev.map((it) => (it.id === itemId ? { ...it, ...patch } : it)),
      ),
    [],
  );

  const mutation = useMutation({
    mutationFn: ({
      itemId,
      file,
    }: {
      itemId: string;
      file: File;
    }) => {
      const ctrl = new AbortController();
      abortControllersRef.current.set(itemId, ctrl);
      return uploadBallot(electionIdRef.current, file, ctrl.signal);
    },
    onSuccess: (data, { itemId }) => {
      updateItem(itemId, { status: 'queued', ballotId: data.ballot_id });
    },
    onError: (error: Error, { itemId }) => {
      updateItem(itemId, { status: 'error', error: error.message });
    },
    onSettled: (_data, _err, { itemId }) => {
      abortControllersRef.current.delete(itemId);
    },
    retry: shouldRetry,
    retryDelay: 500,
  });

  // Stable ref so addFiles can always reach the latest mutation without
  // re-creating the callback (which would invalidate consumer memoization).
  const mutationRef = useRef(mutation);
  mutationRef.current = mutation;

  // electionId captured by mount; route remount = fresh hook instance.
  const addFiles = useCallback((files: File[]) => {
    const newItems: BallotUploadItem[] = files.map((file) => {
      const id = `${Date.now()}-${Math.random().toString(36).slice(2)}`;

      if (!ACCEPTED_MIME.has(file.type)) {
        return {
          id,
          file,
          status: 'rejected' as const,
          error: 'Invalid file type — only JPEG/PNG/WEBP accepted',
        };
      }
      if (file.size > MAX_SIZE_BYTES) {
        return {
          id,
          file,
          status: 'rejected' as const,
          error: 'File too large — 20MB limit',
        };
      }
      return { id, file, status: 'uploading' as const };
    });

    setItems((prev) => [...prev, ...newItems]);

    for (const item of newItems) {
      if (item.status === 'uploading') {
        mutationRef.current
          .mutateAsync({ itemId: item.id, file: item.file })
          .catch(() => {
            // Handled in onError; suppress unhandled-rejection warning.
          });
      }
    }
  }, []);

  const updateResolvedStatus = useCallback(
    (itemId: string, status: BallotStatusResponse['status']) =>
      setItems((prev) =>
        prev.map((it) =>
          it.id === itemId ? { ...it, resolvedStatus: status } : it,
        ),
      ),
    [],
  );

  return { items, addFiles, updateResolvedStatus };
}

/**
 * Polls a single ballot until it reaches a terminal status. Calls `onStatus`
 * exactly once per status transition.
 *
 * Designed to be called from a per-item component so `useQuery` is invoked
 * unconditionally — never from a loop.
 */
export function useBallotPoller(
  ballotId: string | undefined,
  onStatus: (status: BallotStatusResponse['status']) => void,
): BallotStatusResponse | undefined {
  const { data } = useQuery({
    queryKey: ['ballot', ballotId],
    queryFn: () => getBallotStatus(ballotId!),
    enabled: !!ballotId,
    refetchInterval: pollInterval,
    staleTime: 0,
  });

  // Fire onStatus only when the status actually changes. Effect (not render)
  // so we don't set state in a parent while rendering this component.
  const lastReported = useRef<BallotStatusResponse['status'] | undefined>(
    undefined,
  );
  const onStatusRef = useRef(onStatus);
  onStatusRef.current = onStatus;

  useEffect(() => {
    if (data?.status && data.status !== lastReported.current) {
      lastReported.current = data.status;
      onStatusRef.current(data.status);
    }
  }, [data?.status]);

  return data;
}
