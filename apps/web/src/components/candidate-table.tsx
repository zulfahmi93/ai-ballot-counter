'use client';

import { useState } from 'react';
import { useQuery, useMutation, useQueryClient } from '@tanstack/react-query';
import { ApiError, listCandidates, deleteCandidate, type CandidateResponse } from '@/lib/api';

interface CandidateTableProps {
  electionId: string;
}

export function CandidateTable({ electionId }: CandidateTableProps) {
  const queryClient = useQueryClient();

  const { data: candidates, isPending } = useQuery({
    queryKey: ['candidates', electionId],
    queryFn: () => listCandidates(electionId),
  });

  // Track which candidate has a pending delete confirmation open.
  const [confirmingId, setConfirmingId] = useState<string | null>(null);
  // Surface the last delete failure to the user via a dismissible banner.
  const [deleteError, setDeleteError] = useState<string | null>(null);

  const deleteMutation = useMutation({
    mutationFn: (candidateId: string) => deleteCandidate(candidateId),
    onMutate: async (candidateId: string) => {
      // Snapshot current cache for rollback.
      const snapshot = queryClient.getQueryData<CandidateResponse[]>(['candidates', electionId]);
      // Optimistic remove — row disappears immediately, before the network call resolves.
      queryClient.setQueryData<CandidateResponse[]>(
        ['candidates', electionId],
        (old) => old?.filter((c) => c.candidate_id !== candidateId) ?? [],
      );
      setConfirmingId(null);
      // Clear any prior error before this attempt resolves.
      setDeleteError(null);
      return { snapshot };
    },
    onError: (err, candidateId, context) => {
      // Re-insert only the row that THIS mutation tried to delete. Using the
      // current cache as the base means concurrent successful deletes are not
      // accidentally resurrected if this mutation fails after them.
      if (context?.snapshot) {
        const lostRow = context.snapshot.find((c) => c.candidate_id === candidateId);
        if (lostRow) {
          queryClient.setQueryData<CandidateResponse[]>(['candidates', electionId], (current) => {
            if (!current) return [lostRow];
            if (current.some((c) => c.candidate_id === candidateId)) return current; // already present
            return [...current, lostRow].sort((a, b) => a.full_name.localeCompare(b.full_name));
          });
        }
      }
      const message = err instanceof ApiError
        ? ((err.problemDetails as { title?: string } | null)?.title ?? err.message)
        : 'Failed to delete candidate. Please try again.';
      setDeleteError(message);
    },
    // onSettled: intentionally omitted — we trust the optimistic update and do
    // not invalidate (avoids a flicker refetch for a well-understood delete).
  });

  const handleDeleteClick = (candidateId: string) => {
    setConfirmingId(candidateId);
  };

  const handleConfirmDelete = (candidateId: string) => {
    deleteMutation.mutate(candidateId);
  };

  const handleCancelDelete = () => {
    setConfirmingId(null);
  };

  if (isPending) {
    return (
      <div aria-label="Loading candidates" className="space-y-2">
        {[1, 2, 3].map((n) => (
          <div key={n} className="h-8 bg-gray-100 rounded animate-pulse" />
        ))}
      </div>
    );
  }

  if (!candidates || candidates.length === 0) {
    return <p className="text-gray-500 text-sm">No candidates yet…</p>;
  }

  return (
    <>
      {deleteError !== null && (
        <div
          role="alert"
          className="mb-3 flex items-start gap-3 rounded border border-red-300 bg-red-50 p-3 text-sm text-red-800"
        >
          <span className="flex-1">{deleteError}</span>
          <button
            type="button"
            onClick={() => setDeleteError(null)}
            className="text-red-700 hover:text-red-900"
            aria-label="Dismiss error"
          >
            ×
          </button>
        </div>
      )}
      <table className="w-full text-sm border-collapse">
        <thead>
          <tr className="border-b">
            <th className="text-left py-2 pr-4">Name</th>
            <th className="text-left py-2 pr-4">Groups</th>
            <th className="text-left py-2 pr-4">Aliases</th>
            <th className="text-left py-2">Actions</th>
          </tr>
        </thead>
        <tbody>
          {candidates.map((candidate) => (
            <tr key={candidate.candidate_id} className="border-b">
              <td className="py-2 pr-4">{candidate.full_name}</td>
              <td className="py-2 pr-4">
                <div className="flex flex-wrap gap-1">
                  {candidate.groups.map((group) => (
                    <span
                      key={group}
                      data-testid="group-chip"
                      className="inline-flex items-center px-2 py-0.5 rounded-full bg-blue-100 text-blue-800 text-xs"
                    >
                      {group}
                    </span>
                  ))}
                </div>
              </td>
              <td className="py-2 pr-4">
                <div className="flex flex-wrap gap-1">
                  {candidate.aliases.map((alias) => (
                    <span
                      key={alias}
                      data-testid="alias-chip"
                      className="inline-flex items-center px-2 py-0.5 rounded-full bg-purple-100 text-purple-800 text-xs"
                    >
                      {alias}
                    </span>
                  ))}
                </div>
              </td>
              <td className="py-2">
                {/* Hide the row-level Delete button while the confirm dialog is open: the
                    row is already optimistically gone once the user confirms, and a stale
                    Delete button on a doomed row is a confusing affordance. */}
                {confirmingId !== candidate.candidate_id && (
                  <button
                    type="button"
                    onClick={() => handleDeleteClick(candidate.candidate_id)}
                    className="text-red-600 hover:text-red-800 text-sm"
                  >
                    Delete
                  </button>
                )}
              </td>
            </tr>
          ))}
        </tbody>
      </table>

      {/* Confirmation dialog — rendered outside the table so it is not nested
          inside a <tr>/<td>, which is invalid HTML. Native <dialog> gives us
          role="dialog" semantics for free; the confirm button is a distinct DOM
          node from the row-level Delete button. */}
      {confirmingId !== null && (
        <dialog
          open
          aria-modal="true"
          aria-label="Confirm deletion"
          className="fixed inset-0 z-50 flex items-center justify-center bg-black/40 m-0 p-0 w-full h-full max-w-none max-h-none border-none bg-transparent"
        >
          <div className="bg-white rounded-lg p-6 shadow-xl max-w-sm w-full mx-4">
            <p className="mb-4 text-sm">
              Are you sure you want to delete this candidate? This action cannot be undone.
            </p>
            <div className="flex gap-3 justify-end">
              <button
                type="button"
                onClick={handleCancelDelete}
                className="px-3 py-1.5 text-sm border border-gray-300 rounded hover:bg-gray-50"
              >
                Cancel
              </button>
              <button
                type="button"
                onClick={() => handleConfirmDelete(confirmingId)}
                className="px-3 py-1.5 text-sm bg-red-600 text-white rounded hover:bg-red-700"
              >
                Confirm
              </button>
            </div>
          </div>
        </dialog>
      )}
    </>
  );
}
